using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 数码战术背心的槽位容器。挂在小人身上的隐形 Hediff 上，背心穿脱时挂载和移除。
    /// </summary>
    public class HediffComp_GearSlots : HediffComp
    {
        public List<GearSlot> slots = new List<GearSlot>();

        /// <summary>由背心 ThingComp 写入的槽位数量，优先于 Def 默认值。</summary>
        public int slotCount;

        /// <summary>由背心 ThingComp 写入的可装分类白名单，留空表示不限制。</summary>
        public List<string> allowedCategories = new List<string>();

        private int checkAccum;
        private int autoEquipAccum;

        public HediffCompProperties_GearSlots Props => (HediffCompProperties_GearSlots)props;

        public Pawn GearPawn => parent != null ? parent.pawn : null;

        public int SlotCount
        {
            get
            {
                if (slotCount > 0) return slotCount;
                if (Props != null && Props.slotCount > 0) return Props.slotCount;
                return 4;
            }
        }

        /// <summary>是否存在空槽位（需先 EnsureSlots）。</summary>
        public bool HasFreeSlot
        {
            get
            {
                if (slots == null) return false;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] != null && slots[i].IsEmpty) return true;
                }
                return false;
            }
        }

        public void EnsureSlots()
        {
            if (slots == null) slots = new List<GearSlot>();
            int want = SlotCount;
            while (slots.Count < want) slots.Add(new GearSlot());
            while (slots.Count > want)
            {
                GearSlot last = slots[slots.Count - 1];
                if (last != null && !last.IsEmpty) GearEquipUtility.Unequip(GearPawn, last, true);
                slots.RemoveAt(slots.Count - 1);
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Collections.Look(ref slots, "TV_gearSlots", LookMode.Deep);
            Scribe_Values.Look(ref slotCount, "TV_gearSlotCount", 0);
            Scribe_Collections.Look(ref allowedCategories, "TV_gearAllowedCategories", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (allowedCategories == null) allowedCategories = new List<string>();
                if (allowedCategories.Count == 0 && Props != null && Props.allowedCategories != null)
                {
                    allowedCategories.AddRange(Props.allowedCategories);
                }
                EnsureSlots();
                RebindHediffs();
                CleanupDangling();
                ExpireRemovedGear();
            }
        }

        /// <summary>读档清理已移除装备：旧存档的娱乐悬浮套件自动归还挂载掌机并移除套件。</summary>
        private void ExpireRemovedGear()
        {
            if (slots == null) return;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && equipped.def == TVDefOf.TV_Hediff_GameSuite)
                {
                    ConsumeEquip(equipped);
                }
            }
        }

        private void RebindHediffs()
        {
            Pawn pawn = GearPawn;
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null || slots == null) return;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.EquipHediff != null) continue;
                if (slot.equipHediffLoadId < 0) continue;
                for (int j = 0; j < hediffs.Count; j++)
                {
                    if (hediffs[j].loadID == slot.equipHediffLoadId)
                    {
                        slot.SetEquip(hediffs[j]);
                        break;
                    }
                }
            }
        }

        private void CleanupDangling()
        {
            Pawn pawn = GearPawn;
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null || slots == null) return;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;

            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot != null && slot.EquipHediff != null && !hediffs.Contains(slot.EquipHediff))
                {
                    slot.ClearEquip();
                }
            }

            // 清理不属于任何槽位的孤儿装备 Hediff，避免读档残影
            List<Hediff> orphans = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (!TVGearRegistry.IsGearHediff(hediff.def)) continue;
                bool referenced = false;
                for (int j = 0; j < slots.Count; j++)
                {
                    if (slots[j] != null && slots[j].EquipHediff == hediff)
                    {
                        referenced = true;
                        break;
                    }
                }
                if (referenced) continue;
                if (orphans == null) orphans = new List<Hediff>();
                orphans.Add(hediff);
            }
            if (orphans == null) return;
            for (int i = 0; i < orphans.Count; i++) pawn.health.RemoveHediff(orphans[i]);
        }

        public void RecoverAllEquips(bool preferInventory)
        {
            if (slots == null) return;
            Pawn pawn = GearPawn;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot != null && !slot.IsEmpty) GearEquipUtility.Unequip(pawn, slot, preferInventory);
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (slots == null) return;
            Pawn pawn = GearPawn;
            if (pawn == null) return;

            checkAccum++;
            if (checkAccum < 30) return;
            checkAccum = 0;

            // 倒地或卧床时不再自动卸下装备，病人穿背心装套件会一直保留；死亡由 Kill 补丁处理
            if (pawn.Dead)
            {
                RecoverAllEquips(true);
                return;
            }

            // 殖民地有可用的护理或康复套件时，自动帮穿包被的婴儿装上
            autoEquipAccum += 30;
            if (autoEquipAccum < 250) return;
            autoEquipAccum = 0;
            TryAutoInstallSwaddleGear(pawn);
            CheckDurabilityWarnings(pawn);
        }

        private void CheckDurabilityWarnings(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || slots == null) return;
            if (pawn.Faction != Faction.OfPlayer) return;
            bool warningOn = TacticalVestSettings.DurabilityWarningEnabled;
            bool autoOn = TacticalVestSettings.AutoRepairEnabled;
            if (!warningOn && !autoOn) return;
            float threshold = TacticalVestSettings.DurabilityWarningThreshold;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null) continue;
                Hediff hediff = slot.EquipHediff;
                if (hediff == null)
                {
                    slot.lowDurabilityWarned = false;
                    continue;
                }
                HediffComp_TVGearQuality quality = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
                if (quality == null || hediff.def.CompProps<HediffCompProperties_TVGearDeviceSync>() != null)
                {
                    slot.lowDurabilityWarned = false;
                    continue;
                }
                float ceiling = quality.Ceiling;
                if (ceiling <= 0f || hediff.Severity <= 0f) continue;
                float ratio = hediff.Severity / ceiling;
                if (ratio >= threshold)
                {
                    slot.lowDurabilityWarned = false;
                    continue;
                }

                string label = GearRepairUtility.GearLabel(hediff);
                bool consumedAny = false;
                if (autoOn && GearRepairUtility.ConsumeKitFromPawn(pawn))
                {
                    GearRepairUtility.Repair(hediff, 1f);
                    consumedAny = true;
                    ratio = ceiling > 0f ? hediff.Severity / ceiling : 1f;
                }
                if (consumedAny)
                {
                    Messages.Message("TV_DurabilityAutoRepaired".Translate(pawn.LabelShort, label), MessageTypeDefOf.PositiveEvent, false);
                }
                if (ratio >= threshold)
                {
                    slot.lowDurabilityWarned = false;
                    continue;
                }
                if (slot.lowDurabilityWarned) continue;
                if (warningOn)
                {
                    Messages.Message("TV_DurabilityLowWarning".Translate(pawn.LabelShort, label, Mathf.RoundToInt(ratio * 100f), Mathf.RoundToInt(threshold * 100f)), MessageTypeDefOf.CautionInput, false);
                }
                if (autoOn && GearRepairUtility.CountKitsInPawn(pawn) <= 0)
                {
                    Messages.Message("TV_DurabilityNoKit".Translate(pawn.LabelShort, label), MessageTypeDefOf.NeutralEvent, false);
                }
                slot.lowDurabilityWarned = true;
            }
        }

        private void TryAutoInstallSwaddleGear(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            if (pawn.Faction != Faction.OfPlayer) return;
            if (!TVPawnUtility.IsBabyStage(pawn)) return;
            if (!HasSwaddle(pawn)) return;
            EnsureSlots();
            if (!HasFreeSlot) return;
            GearEquipUtility.AutoEquipSwaddleCare(pawn, this);
        }

        private static bool HasSwaddle(Pawn pawn)
        {
            if (pawn == null || pawn.apparel == null) return false;
            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return false;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel == null || apparel.def == null || apparel.def.defName == null) continue;
                if (!apparel.def.defName.StartsWith("TV_Swaddle")) continue;
                if (apparel.TryGetComp<ThingComp_GearVest>() != null) return true;
            }
            return false;
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = GearPawn;
            if (pawn == null || pawn.Dead || slots == null) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;

            yield return new Command_Action
            {
                defaultLabel = "TV_Command_GearSlots".Translate(),
                defaultDesc = "TV_Command_GearSlotsDesc".Translate(),
                icon = TVIcons.IconFor(pawn),
                action = delegate { Find.WindowStack.Add(new Window_TVGearSlots(pawn, this)); }
            };

            EnsureSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null || !IsDeployable(equipped.def)) continue;
                int index = i;
                yield return new Command_Action
                {
                    defaultLabel = "TV_Command_ThrowSlot".Translate(equipped.LabelCap.ToString()),
                    defaultDesc = "TV_Command_ThrowSlotDesc".Translate(),
                    icon = TVIcons.Deploy,
                    action = delegate { GearEquipUtility.BeginThrow(pawn, slots[index]); }
                };
            }
        }

        /// <summary>打开槽位装备选择菜单（管理窗口复用），按具体物品实例列出品质、材质与耐久。</summary>
        public void OpenEquipMenu(int index)
        {
            Pawn pawn = GearPawn;
            if (pawn == null) return;
            if (slots == null || index < 0 || index >= slots.Count) return;

            GearSlot target = slots[index];
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                ThingOwner<Thing> container = pawn.inventory.innerContainer;
                for (int i = 0; i < container.Count; i++)
                {
                    Thing thing = container[i];
                    if (!CanOfferEquip(pawn, thing)) continue;
                    AddEquipOption(options, pawn, target, thing, false);
                }
            }

            if (pawn.Spawned && pawn.Map != null)
            {
                List<Thing> nearby = new List<Thing>();
                Map map = pawn.Map;
                foreach (ThingDef itemDef in TVGearRegistry.ItemToHediff.Keys)
                {
                    List<Thing> things = map.listerThings.ThingsOfDef(itemDef);
                    if (things == null) continue;
                    for (int i = 0; i < things.Count; i++)
                    {
                        Thing thing = things[i];
                        if (!IsNearbyCandidate(pawn, map, thing)) continue;
                        if (!CanOfferEquip(pawn, thing)) continue;
                        nearby.Add(thing);
                    }
                }
                nearby.Sort(delegate (Thing a, Thing b)
                {
                    return pawn.Position.DistanceTo(a.Position).CompareTo(pawn.Position.DistanceTo(b.Position));
                });
                for (int i = 0; i < nearby.Count; i++)
                {
                    AddEquipOption(options, pawn, target, nearby[i], true);
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("TV_NoEquipInInventory".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private bool CanOfferEquip(Pawn pawn, Thing thing)
        {
            if (thing == null || thing.def == null || thing.def.IsApparel) return false;
            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(thing.def, out hediffDef)) return false;
            if (!CategoryAllowed(hediffDef)) return false;
            if (PawnHasGear(pawn, hediffDef)) return false;
            if (IsFlightGear(hediffDef) && HasFlightGear()) return false;
            return true;
        }

        private static bool IsNearbyCandidate(Pawn pawn, Map map, Thing thing)
        {
            if (thing == null || !thing.Spawned || thing.Map != map) return false;
            if (thing.IsForbidden(pawn) || thing.IsBurning()) return false;
            if (thing.Position.Fogged(map)) return false;
            return pawn.Position.DistanceTo(thing.Position) <= GearEquipUtility.NearbyEquipRadius;
        }

        private void AddEquipOption(List<FloatMenuOption> options, Pawn pawn, GearSlot slot, Thing thing, bool nearby)
        {
            QualityCategory quality = QualityCategory.Normal;
            QualityUtility.TryGetQuality(thing, out quality);
            string qualityLabel = QualityUtility.GetLabel(quality);
            string material = thing.Stuff != null ? thing.Stuff.LabelCap.ToString() : "TV_EquipMaterialNone".Translate().ToString();
            int percent = Mathf.RoundToInt(100f * thing.HitPoints / Mathf.Max(1, thing.MaxHitPoints));
            string location = (nearby ? "TV_EquipLocationNearby" : "TV_EquipLocationInventory").Translate().ToString();
            string label = "TV_EquipMenuLabel".Translate(thing.def.LabelCap, qualityLabel, material, percent, location).ToString();
            Thing captured = thing;
            if (nearby)
            {
                options.Add(new FloatMenuOption(label, delegate { GearEquipUtility.EquipNearbyThing(pawn, slot, captured); }));
            }
            else
            {
                options.Add(new FloatMenuOption(label, delegate { GearEquipUtility.EquipInventoryThing(pawn, slot, captured); }));
            }
        }

        /// <summary>查找持有该装备 Hediff 的槽位，找不到返回 null。</summary>
        public GearSlot SlotContaining(Hediff hediff)
        {
            if (hediff == null || slots == null) return null;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot != null && slot.EquipHediff == hediff) return slot;
            }
            return null;
        }

        /// <summary>消耗掉槽内装备：清空槽位并移除 Hediff，不返还物品。</summary>
        public void ConsumeEquip(Hediff hediff)
        {
            if (hediff == null) return;
            GearSlot slot = SlotContaining(hediff);
            if (slot != null) slot.ClearEquip();
            Pawn p = GearPawn;
            HediffComp_GameSuite gameSuite = HediffUtility.TryGetComp<HediffComp_GameSuite>(hediff);
            if (gameSuite != null) gameSuite.EjectConsole(p, true, false);
            if (p != null && p.health != null) p.health.RemoveHediff(hediff);
        }

        /// <summary>直接塞入一件装备（用于回收落地件）：找到第一个空槽并重建 Hediff，无空槽返回 false。</summary>
        public bool TryAddGear(HediffDef hediffDef, QualityCategory quality, ThingDef stuff, float severity)
        {
            if (hediffDef == null) return false;
            Pawn pawn = GearPawn;
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            if (!CategoryAllowed(hediffDef)) return false;
            if (PawnHasGear(pawn, hediffDef)) return false;
            if (IsFlightGear(hediffDef) && HasFlightGear()) return false;

            EnsureSlots();
            GearSlot free = null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].IsEmpty)
                {
                    free = slots[i];
                    break;
                }
            }
            if (free == null) return false;

            Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, null);
            HediffComp_TVGearQuality qualityComp = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (qualityComp != null)
            {
                qualityComp.quality = quality;
                qualityComp.stuff = stuff;
            }
            hediff.Severity = severity;
            pawn.health.AddHediff(hediff, null, null, null);
            free.SetEquip(hediff);
            return true;
        }

        /// <summary>该装备分类是否允许装进本容器，白名单为空表示全放行。</summary>
        public bool CategoryAllowed(HediffDef hediffDef)
        {
            if (allowedCategories == null || allowedCategories.Count == 0) return true;
            string category = TVGearRegistry.CategoryOf(hediffDef);
            return category != null && allowedCategories.Contains(category);
        }

        /// <summary>当前背心是否已装载指定类型的悬浮装备。</summary>
        public bool HasGear(HediffDef hediffDef)
        {
            if (hediffDef == null || slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && equipped.def == hediffDef) return true;
            }
            return false;
        }

        /// <summary>小人身上的背心是否已装载指定类型的悬浮装备。</summary>
        public static bool PawnHasGear(Pawn pawn, HediffDef hediffDef)
        {
            if (pawn == null || hediffDef == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                if (comp != null && comp.HasGear(hediffDef)) return true;
            }
            return false;
        }

        /// <summary>当前是否已装备一件飞行机动核心（悬浮推进单元、飞翼零式EW、强袭自由光之翼互斥）。</summary>
        public bool HasFlightGear()
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && IsFlightGear(equipped.def)) return true;
            }
            return false;
        }

        /// <summary>当前是否已装备一件脚下位装备。</summary>
        public bool HasFootOnlyGear()
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && IsFootOnly(equipped.def)) return true;
            }
            return false;
        }

        /// <summary>当前是否已装备一件手臂位武装（斩击臂与电磁打击臂互斥）。</summary>
        public bool HasArmGear()
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && IsArmGear(equipped.def)) return true;
            }
            return false;
        }

        public static bool IsFootOnly(HediffDef hediffDef)
        {
            TVGearItemExtension ext = hediffDef != null ? hediffDef.GetModExtension<TVGearItemExtension>() : null;
            return ext != null && ext.footOnly;
        }

        public static bool IsWingGear(HediffDef hediffDef)
        {
            TVGearItemExtension ext = hediffDef != null ? hediffDef.GetModExtension<TVGearItemExtension>() : null;
            return ext != null && ext.wingGear;
        }

        public static bool IsFlightGear(HediffDef hediffDef)
        {
            return IsFootOnly(hediffDef) || IsWingGear(hediffDef);
        }

        public static bool IsArmGear(HediffDef hediffDef)
        {
            if (hediffDef == null) return false;
            return hediffDef == TVDefOf.TV_Hediff_BladeArm || hediffDef == TVDefOf.TV_Hediff_EMPArm;
        }

        public static bool IsFunnelGear(HediffDef hediffDef)
        {
            return hediffDef == TVDefOf.TV_Hediff_RailPistol;
        }

        public static bool IsDeployable(HediffDef hediffDef)
        {
            TVGearItemExtension ext = hediffDef != null ? hediffDef.GetModExtension<TVGearItemExtension>() : null;
            return ext != null && ext.deployable;
        }
    }
}
