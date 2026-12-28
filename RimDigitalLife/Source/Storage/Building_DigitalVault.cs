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
        /// <summary>当前档位（0=未初始化，运行时由升级 comp 写入 1..6）</summary>
        public int Tier => VaultComp?.Tier ?? 1;
        public int MaxItems => VaultComp != null ? VaultComp.CurCapacity : 30;
        public Comp_XDriveUpgrade VaultComp => GetComp<Comp_XDriveUpgrade>();

        /// <summary>当前已存组数（全局共享记账：全部格子的堆叠组数总和）</summary>
        public int CurrentStoredCount
        {
            get
            {
                int count = 0;
                if (Spawned)
                {
                    List<IntVec3> cells = AllSlotCellsList();
                    for (int i = 0; i < cells.Count; i++)
                    {
                        List<Thing> things = Map.thingGrid.ThingsListAtFast(cells[i]);
                        for (int j = 0; j < things.Count; j++)
                        {
                            Thing t = things[j];
                            if (t != this && t.def.EverStorable(willMinifyIfPossible: false))
                            {
                                count++;
                            }
                        }
                    }
                }
                return count;
            }
        }

        public override int MaxItemsInCell
        {
            get
            {
                // 全局共享：剩余额度摊给格子，避免 4 格各自 300 组导致 4 倍膨胀。
                int remaining = MaxItems - CurrentStoredCount;
                return Mathf.Max(1, remaining);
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

        public override Color DrawColor
        {
            get
            {
                Comp_XDriveUpgrade comp = VaultComp;
                if (comp != null)
                {
                    return comp.TierColor;
                }
                return base.DrawColor;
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
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            Comp_XDriveUpgrade comp = VaultComp;
            string productName = comp != null ? comp.ProductName : "";
            yield return new Command_Action
            {
                defaultLabel = "RDL_XDrive_ManagerGizmo".Translate(productName),
                defaultDesc = "RDL_XDrive_ManagerGizmoDesc".Translate(productName),
                icon = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive", false),
                action = () => Find.WindowStack.Add(new Window_XDriveManager(this))
            };
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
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
        }

        public override void Notify_ReceivedThing(Thing newItem)
        {
            base.Notify_ReceivedThing(newItem);
            if (newItem == null || newItem == this || newItem.def == null || newItem.def.category != ThingCategory.Item)
            {
                return;
            }
            if (newItem.Spawned && newItem.Map == Map)
            {
                SetItemDrawing(newItem, false);
            }
        }

        public override void Notify_LostThing(Thing newItem)
        {
            base.Notify_LostThing(newItem);
            if (newItem == null || newItem.def == null || newItem.def.category != ThingCategory.Item)
            {
                return;
            }
            if (newItem.Spawned && newItem.Map == Map)
            {
                SetItemDrawing(newItem, true);
            }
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
