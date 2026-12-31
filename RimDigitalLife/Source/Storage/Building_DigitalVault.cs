using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 微硬云窖/微窖（XDrive）：数据地砖形态的数码仓储建筑（2x2 云窖 / 1x1 微窖）。
    /// 容量为全局共享记账（档位容量由各建筑 XML 配置），单格内多格并行取放。
    /// </summary>
    public class Building_DigitalVault : Building_Storage
    {
        private const int ReconcileIntervalTicks = 3000;
        private const int MaintenanceIntervalTicks = 60;
        private const int OverlapCheckIntervalTicks = 250;
        private const int ConflictMemoryTicks = 300;
        private const int MaxSplitStacksPerDef = 4;

        private readonly Dictionary<ThingDef, List<Thing>> defIndex = new Dictionary<ThingDef, List<Thing>>();
        private readonly HashSet<Thing> indexed = new HashSet<Thing>();
        private readonly Dictionary<ThingDef, Dictionary<Pawn, int>> recentConflicts = new Dictionary<ThingDef, Dictionary<Pawn, int>>();
        private readonly Dictionary<IntVec3, int> haulScanCursors = new Dictionary<IntVec3, int>();
        private readonly List<ThingDef> tmpDefs = new List<ThingDef>();
        private readonly List<Pawn> tmpPawns = new List<Pawn>();
        private bool indexInitialized;
        private int reconcileTicks;
        private int maintenanceTicks;
        private int overlapCheckTicks;

        /// <summary>当前档位（0=未初始化，运行时由升级 comp 写入 1..6）</summary>
        public int Tier => VaultComp?.Tier ?? 1;
        public int MaxItems => VaultComp != null ? VaultComp.CurCapacity : 30;
        public Comp_XDriveUpgrade VaultComp => GetComp<Comp_XDriveUpgrade>();

        /// <summary>当前已存组数（基于按物品 Def 的索引，收放时增量维护，每3000Tick全量对账）</summary>
        public int CurrentStoredCount
        {
            get
            {
                if (!Spawned)
                {
                    return 0;
                }
                EnsureIndex();
                return indexed.Count;
            }
        }

        public int FreeCapacity => Mathf.Max(0, MaxItems - CurrentStoredCount);

        /// <summary>每个格子的并行预约槽数（整座建筑合计8槽：1x1微窖每格8，2x2云窖每格2）</summary>
        public int ReservationSlotsPerCell
        {
            get
            {
                int cellCount = Mathf.Max(1, def.size.x * def.size.z);
                return Mathf.Max(1, 8 / cellCount);
            }
        }

        public override int MaxItemsInCell
        {
            get
            {
                // 全局容量由自定义存入校验控制；单格物理上限放宽到总容量，避免格内已存堆数误挡合并。
                return Mathf.Max(1, MaxItems);
            }
        }

        public override string LabelNoCount
        {
            get
            {
                Comp_XDriveUpgrade comp = VaultComp;
                if (comp == null)
                {
                    return base.LabelNoCount;
                }
                return comp.TierLabel;
            }
        }

        /// <summary>按总剩余空间判定（==0 表示满，供地图生成器等调用）。1.6 为 virtual 可覆写；1.7 非 virtual 用 new 隐藏。</summary>
        public new int SpaceRemainingFor(ThingDef _)
        {
            return MaxItems - CurrentStoredCount;
        }

        public override void ExposeData()
        {
            base.ExposeData();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            Comp_XDriveUpgrade comp = VaultComp;
            string productName = comp != null ? comp.ProductName : "";
            yield return new Command_Action
            {
                defaultLabel = "RDL_XDrive_ManagerGizmo".Translate(productName),
                defaultDesc = "RDL_XDrive_ManagerGizmoDesc".Translate(productName),
                icon = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive", false),
                action = () => Find.WindowStack.Add(new Window_XDriveManager(this))
            };
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            indexInitialized = false;
            reconcileTicks = 0;
            maintenanceTicks = 0;
            overlapCheckTicks = 0;
            recentConflicts.Clear();
            haulScanCursors.Clear();
            base.SpawnSetup(map, respawningAfterLoad);
            InjectModFilter();
            if (settings?.filter is XDriveThingFilter xfilter)
            {
                xfilter.owner = settings;
                if (xfilter.ModFilterActive)
                {
                    xfilter.ApplyModFilter();
                }
            }
            if (!Spawned || Map == null) return;
            List<IntVec3> cells = AllSlotCellsList();
            for (int i = 0; i < cells.Count; i++)
            {
                List<Thing> things = Map.thingGrid.ThingsListAtFast(cells[i]);
                for (int j = 0; j < things.Count; j++)
                {
                    Thing t = things[j];
                    if (t != this && t.def != null && t.def.category == ThingCategory.Item)
                    {
                        SetItemDrawing(t, false);
                    }
                }
            }
            RebuildIndex();
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned)
            {
                return;
            }
            reconcileTicks++;
            maintenanceTicks++;
            overlapCheckTicks++;
            if (overlapCheckTicks >= OverlapCheckIntervalTicks)
            {
                overlapCheckTicks = 0;
                ResolveOverlap();
                if (!Spawned || Destroyed)
                {
                    return;
                }
            }
            if (reconcileTicks >= ReconcileIntervalTicks)
            {
                reconcileTicks = 0;
                RebuildIndex();
            }
            if (maintenanceTicks >= MaintenanceIntervalTicks)
            {
                maintenanceTicks = 0;
                RunMaintenance();
            }
        }

        public override void Notify_ReceivedThing(Thing newItem)
        {
            base.Notify_ReceivedThing(newItem);
            if (newItem == null || newItem == this || newItem.def == null)
            {
                return;
            }
            if (newItem.def.category == ThingCategory.Item && newItem.Spawned && newItem.Map == Map)
            {
                SetItemDrawing(newItem, false);
            }
            if (indexInitialized && newItem.def.EverStorable(willMinifyIfPossible: false))
            {
                IndexThing(newItem);
            }
        }

        public override void Notify_LostThing(Thing newItem)
        {
            base.Notify_LostThing(newItem);
            if (newItem == null || newItem.def == null)
            {
                return;
            }
            UnindexThing(newItem);
            if (newItem.def.category == ThingCategory.Item && newItem.Spawned && newItem.Map == Map)
            {
                SetItemDrawing(newItem, true);
            }
        }

        private void EnsureIndex()
        {
            if (!indexInitialized)
            {
                RebuildIndex();
            }
        }

        /// <summary>全量重建 Def 索引（用于首次生成、读档、定期对账与异常修正）</summary>
        public void RebuildIndex()
        {
            defIndex.Clear();
            indexed.Clear();
            if (Spawned && Map != null)
            {
                List<IntVec3> cells = AllSlotCellsList();
                for (int i = 0; i < cells.Count; i++)
                {
                    List<Thing> things = Map.thingGrid.ThingsListAtFast(cells[i]);
                    for (int j = 0; j < things.Count; j++)
                    {
                        IndexThing(things[j]);
                    }
                }
            }
            indexInitialized = true;
        }

        private void IndexThing(Thing t)
        {
            if (t == null || t == this || t.def == null || !t.def.EverStorable(willMinifyIfPossible: false))
            {
                return;
            }
            if (!indexed.Add(t))
            {
                return;
            }
            List<Thing> list;
            if (!defIndex.TryGetValue(t.def, out list))
            {
                list = new List<Thing>();
                defIndex[t.def] = list;
            }
            list.Add(t);
        }

        private void UnindexThing(Thing t)
        {
            if (t == null || !indexed.Remove(t))
            {
                return;
            }
            List<Thing> list;
            if (t.def != null && defIndex.TryGetValue(t.def, out list))
            {
                list.Remove(t);
                if (list.Count == 0)
                {
                    defIndex.Remove(t.def);
                }
            }
        }

        /// <summary>检查索引与格内实际堆数是否一致（存入前的轻量校验）</summary>
        public bool IndexMatchesGrid()
        {
            if (!Spawned || Map == null)
            {
                return true;
            }
            int actual = 0;
            List<IntVec3> cells = AllSlotCellsList();
            for (int i = 0; i < cells.Count; i++)
            {
                List<Thing> things = Map.thingGrid.ThingsListAtFast(cells[i]);
                for (int j = 0; j < things.Count; j++)
                {
                    Thing t = things[j];
                    if (t != this && t.def != null && t.def.EverStorable(willMinifyIfPossible: false))
                    {
                        actual++;
                    }
                }
            }
            return actual == indexed.Count;
        }

        public bool IsStoredThing(Thing t)
        {
            if (t == null)
            {
                return false;
            }
            EnsureIndex();
            return indexed.Contains(t);
        }

        /// <summary>取出/搬运前判断当前格或整座云窖是否还能接收该物品</summary>
        public bool CanStoreAt(Thing thing)
        {
            if (thing == null || thing.def == null || thing.def.category != ThingCategory.Item)
            {
                return false;
            }
            if (!Spawned || Map == null || !Accepts(thing))
            {
                return false;
            }
            return FreeCapacity > 0 || HasMergeCandidate(thing);
        }

        /// <summary>获取可与 incoming 合并的现有堆（按当前堆数从大到小，优先填满大堆）</summary>
        public List<Thing> GetMergeCandidates(Thing incoming)
        {
            List<Thing> result = new List<Thing>();
            if (incoming == null || incoming.def == null || incoming.def.stackLimit <= 1)
            {
                return result;
            }
            EnsureIndex();
            List<Thing> list;
            if (!defIndex.TryGetValue(incoming.def, out list))
            {
                return result;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Thing t = list[i];
                if (t == null || t == incoming || t.Destroyed || !t.Spawned || t.Map != Map)
                {
                    continue;
                }
                if (t.stackCount >= t.def.stackLimit || !t.CanStackWith(incoming))
                {
                    continue;
                }
                result.Add(t);
            }
            result.Sort((a, b) => b.stackCount.CompareTo(a.stackCount));
            return result;
        }

        public bool HasMergeCandidate(Thing incoming)
        {
            if (incoming == null || incoming.def == null || incoming.def.stackLimit <= 1)
            {
                return false;
            }
            EnsureIndex();
            List<Thing> list;
            if (!defIndex.TryGetValue(incoming.def, out list))
            {
                return false;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Thing t = list[i];
                if (t == null || t.Destroyed || !t.Spawned || t.Map != Map)
                {
                    continue;
                }
                if (t.stackCount < t.def.stackLimit && t.CanStackWith(incoming))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>登记一次针对仓内物品堆的真实预约冲突（用于受控动态拆堆）</summary>
        public void NotifyReservationConflict(ThingDef def, Pawn claimant)
        {
            if (!Spawned || def == null || def.stackLimit <= 1 || claimant == null)
            {
                return;
            }
            EnsureIndex();
            List<Thing> stacks;
            if (!defIndex.TryGetValue(def, out stacks) || stacks.Count == 0)
            {
                return;
            }
            Dictionary<Pawn, int> map;
            if (!recentConflicts.TryGetValue(def, out map))
            {
                map = new Dictionary<Pawn, int>();
                recentConflicts[def] = map;
            }
            map[claimant] = Find.TickManager.TicksGame;
        }

        public int GetHaulScanCursor(IntVec3 cell)
        {
            int cursor;
            return haulScanCursors.TryGetValue(cell, out cursor) ? cursor : 0;
        }

        public void SetHaulScanCursor(IntVec3 cell, int cursor)
        {
            haulScanCursors[cell] = cursor;
        }

        /// <summary>
        /// 运行时检测占地区域重叠：与另一座云窖/微窖共享格子时，保留先放置的那座，移除多余的一座。
        /// </summary>
        private void ResolveOverlap()
        {
            if (!Spawned || Map == null)
            {
                return;
            }
            List<IntVec3> cells = AllSlotCellsList();
            for (int i = 0; i < cells.Count; i++)
            {
                List<Thing> things = Map.thingGrid.ThingsListAtFast(cells[i]);
                for (int j = 0; j < things.Count; j++)
                {
                    Building_DigitalVault other = things[j] as Building_DigitalVault;
                    if (other == null || other == this || other.Destroyed || !other.Spawned || other.Map != Map)
                    {
                        continue;
                    }
                    if (other.thingIDNumber < thingIDNumber)
                    {
                        string label = LabelCap;
                        Messages.Message("RDL_XDrive_OverlapRemoved".Translate(label), MessageTypeDefOf.NegativeEvent, false);
                        Destroy(DestroyMode.Vanish);
                        return;
                    }
                    string otherLabel = other.LabelCap;
                    other.Destroy(DestroyMode.Vanish);
                    Messages.Message("RDL_XDrive_OverlapRemoved".Translate(otherLabel), MessageTypeDefOf.NegativeEvent, false);
                    return;
                }
            }
        }

        private void RunMaintenance()
        {
            if (!Spawned || Map == null)
            {
                return;
            }
            EnsureIndex();
            int now = Find.TickManager.TicksGame;
            PruneConflicts(now);
            ProcessSplits(now);
            ProcessMerges();
        }

        private void PruneConflicts(int now)
        {
            tmpDefs.Clear();
            tmpDefs.AddRange(recentConflicts.Keys);
            for (int i = 0; i < tmpDefs.Count; i++)
            {
                ThingDef def = tmpDefs[i];
                Dictionary<Pawn, int> map;
                if (!recentConflicts.TryGetValue(def, out map))
                {
                    continue;
                }
                tmpPawns.Clear();
                tmpPawns.AddRange(map.Keys);
                for (int j = 0; j < tmpPawns.Count; j++)
                {
                    if (now - map[tmpPawns[j]] > ConflictMemoryTicks)
                    {
                        map.Remove(tmpPawns[j]);
                    }
                }
                if (map.Count == 0)
                {
                    recentConflicts.Remove(def);
                }
            }
        }

        private void ProcessSplits(int now)
        {
            if (recentConflicts.Count == 0)
            {
                return;
            }
            tmpDefs.Clear();
            tmpDefs.AddRange(recentConflicts.Keys);
            for (int i = 0; i < tmpDefs.Count; i++)
            {
                ThingDef def = tmpDefs[i];
                Dictionary<Pawn, int> conflicts;
                if (!recentConflicts.TryGetValue(def, out conflicts) || conflicts.Count == 0)
                {
                    continue;
                }
                if (def.stackLimit <= 1)
                {
                    continue;
                }
                List<Thing> stacks;
                if (!defIndex.TryGetValue(def, out stacks) || stacks.Count == 0)
                {
                    continue;
                }
                int desired = Mathf.Clamp(conflicts.Count + 1, 2, MaxSplitStacksPerDef);
                if (stacks.Count >= desired || FreeCapacity < 2)
                {
                    continue;
                }
                Thing largest = null;
                for (int j = 0; j < stacks.Count; j++)
                {
                    Thing t = stacks[j];
                    if (t == null || t.Destroyed || !t.Spawned || t.Map != Map || t.stackCount < 2)
                    {
                        continue;
                    }
                    if (largest == null || t.stackCount > largest.stackCount)
                    {
                        largest = t;
                    }
                }
                if (largest == null)
                {
                    continue;
                }
                int splitCount = largest.stackCount / 2;
                if (splitCount <= 0)
                {
                    continue;
                }
                Thing split = largest.SplitOff(splitCount);
                if (split == null)
                {
                    continue;
                }
                IntVec3 cell = largest.Position;
                Rot4 rot = largest.Rotation;
                Thing spawned = GenSpawn.Spawn(split, cell, Map, rot, WipeMode.Vanish, false, false);
                if (spawned == null)
                {
                    if (!split.Destroyed)
                    {
                        largest.TryAbsorbStack(split, true);
                    }
                    continue;
                }
                if (!indexed.Contains(spawned))
                {
                    IndexThing(spawned);
                    SetItemDrawing(spawned, false);
                }
            }
        }

        private void ProcessMerges()
        {
            tmpDefs.Clear();
            tmpDefs.AddRange(defIndex.Keys);
            for (int i = 0; i < tmpDefs.Count; i++)
            {
                ThingDef def = tmpDefs[i];
                if (def == null || def.stackLimit <= 1)
                {
                    continue;
                }
                if (recentConflicts.ContainsKey(def))
                {
                    continue;
                }
                List<Thing> stacks;
                if (!defIndex.TryGetValue(def, out stacks) || stacks.Count < 2)
                {
                    continue;
                }
                List<Thing> snapshot = new List<Thing>(stacks);
                for (int j = 0; j < snapshot.Count; j++)
                {
                    Thing a = snapshot[j];
                    if (!IsValidStored(a) || a.stackCount >= def.stackLimit || IsThingReserved(a))
                    {
                        continue;
                    }
                    for (int k = j + 1; k < snapshot.Count; k++)
                    {
                        Thing b = snapshot[k];
                        if (b == null || b == a || !IsValidStored(b) || IsThingReserved(b))
                        {
                            continue;
                        }
                        if (!a.CanStackWith(b))
                        {
                            continue;
                        }
                        if (a.IsForbidden(Faction.OfPlayer) != b.IsForbidden(Faction.OfPlayer))
                        {
                            continue;
                        }
                        a.TryAbsorbStack(b, true);
                        if (a.stackCount >= def.stackLimit)
                        {
                            break;
                        }
                    }
                }
            }
        }

        private bool IsValidStored(Thing t)
        {
            return t != null && !t.Destroyed && t.Spawned && t.Map == Map && indexed.Contains(t);
        }

        private bool IsThingReserved(Thing t)
        {
            return Map != null && t != null && Map.reservationManager.IsReserved(new LocalTargetInfo(t));
        }

        private void SetItemDrawing(Thing t, bool show)
        {
            if (t == null || t.def == null || t.def.drawerType == DrawerType.MapMeshOnly || Map == null)
            {
                return;
            }
            if (show)
            {
                Map.dynamicDrawManager.RegisterDrawable(t);
            }
            else
            {
                Map.dynamicDrawManager.DeRegisterDrawable(t);
            }
        }

        /// <summary>
        /// 把 settings.filter 包装成 XDriveThingFilter（保留原版过滤设定），仅在尚未包装时替换。
        /// </summary>
        public void InjectModFilter()
        {
            if (settings == null || settings.filter is XDriveThingFilter)
            {
                return;
            }
            StorageSettings localSettings = settings;
            ThingFilter old = localSettings.filter;
            XDriveThingFilter wrapped = new XDriveThingFilter(delegate
            {
                localSettings?.owner?.Notify_SettingsChanged();
            });
            wrapped.CopyAllowancesFrom(old);
            wrapped.owner = localSettings;
            wrapped.InitBaseFromCurrent(old);
            localSettings.filter = wrapped;
            if (wrapped.ModFilterActive)
            {
                wrapped.ApplyModFilter();
            }
        }
    }
}
