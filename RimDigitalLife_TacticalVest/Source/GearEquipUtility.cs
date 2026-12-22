using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>背包物品与悬浮装备 Hediff 之间的装备与卸下流转。</summary>
    public static class GearEquipUtility
    {
        public static bool EquipFromInventory(Pawn pawn, GearSlot slot, ThingDef itemDef)
        {
            if (pawn == null || slot == null || itemDef == null) return false;
            if (itemDef.IsApparel) return false;
            if (!slot.IsEmpty) return false;
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            if (pawn.health == null || pawn.health.hediffSet == null) return false;

            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(itemDef, out hediffDef)) return false;

            if (HediffComp_GearSlots.IsFootOnly(hediffDef))
            {
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    HediffComp_GearSlots gearComp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                    if (gearComp != null && gearComp.HasFootOnlyGear())
                    {
                        Messages.Message("TV_FootGearAlreadyEquipped".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                }
            }

            if (HediffComp_GearSlots.IsArmGear(hediffDef))
            {
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    HediffComp_GearSlots gearComp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                    if (gearComp != null && gearComp.HasArmGear())
                    {
                        Messages.Message("TV_ArmGearAlreadyEquipped".Translate(), MessageTypeDefOf.RejectInput, false);
                        return false;
                    }
                }
            }

            ThingOwner<Thing> container = pawn.inventory.innerContainer;
            Thing thing = null;
            for (int i = 0; i < container.Count; i++)
            {
                if (container[i] != null && container[i].def == itemDef)
                {
                    thing = container[i];
                    break;
                }
            }
            if (thing == null) return false;

            int itemHp = thing.HitPoints;
            QualityCategory quality = QualityCategory.Normal;
            QualityUtility.TryGetQuality(thing, out quality);
            ThingDef stuff = thing.Stuff;

            container.Remove(thing);
            thing.Destroy(DestroyMode.Vanish);

            Hediff hediff = HediffMaker.MakeHediff(hediffDef, pawn, null);
            HediffComp_TVGearQuality qualityComp = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (qualityComp != null)
            {
                qualityComp.quality = quality;
                qualityComp.stuff = stuff;
            }

            if (hediffDef.CompProps<HediffCompProperties_TVGearDeviceSync>() != null)
            {
                // 协同类装备的 severity 由设备同步 Comp 驱动
                hediff.Severity = 1f;
            }
            else
            {
                hediff.Severity = GearDurability.ItemHpToSeverity(itemHp, itemDef, hediffDef, quality, stuff);
            }

            pawn.health.AddHediff(hediff, null, null, null);
            slot.SetEquip(hediff);
            return true;
        }

        public static bool Unequip(Pawn pawn, GearSlot slot, bool preferInventory)
        {
            if (pawn == null || slot == null) return false;
            Hediff hediff = slot.EquipHediff;
            if (hediff == null)
            {
                slot.ClearEquip();
                return false;
            }
            if (pawn.health == null) return false;

            HediffDef hediffDef = hediff.def;
            ThingDef itemDef = TVGearRegistry.ItemFor(hediffDef);

            QualityCategory quality = QualityCategory.Normal;
            ThingDef stuff = null;
            HediffComp_TVGearQuality qualityComp = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (qualityComp != null)
            {
                quality = qualityComp.quality;
                stuff = qualityComp.stuff;
            }
            float severity = hediff.Severity;
            int itemHp = GearDurability.SeverityToItemHp(severity, itemDef, hediffDef, quality, stuff);

            HediffComp_GameSuite gameSuite = HediffUtility.TryGetComp<HediffComp_GameSuite>(hediff);
            if (gameSuite != null) gameSuite.EjectConsole(pawn, preferInventory, false);

            slot.ClearEquip();
            pawn.health.RemoveHediff(hediff);

            if (itemDef == null) return false;

            ThingDef useStuff = stuff;
            if (itemDef.MadeFromStuff && useStuff == null) useStuff = GenStuff.DefaultStuffFor(itemDef);
            Thing thing = ThingMaker.MakeThing(itemDef, useStuff);
            if (thing == null) return false;

            CompQuality compQuality = thing.TryGetComp<CompQuality>();
            if (compQuality != null) compQuality.SetQuality(quality, null);
            thing.HitPoints = itemHp;

            bool placed = false;
            if (preferInventory && pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                placed = pawn.inventory.innerContainer.TryAdd(thing, false);
            }
            if (!placed && pawn.Spawned && pawn.Map != null)
            {
                placed = GenPlace.TryPlaceThing(thing, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            }
            if (!placed) thing.Destroy(DestroyMode.Vanish);
            return placed;
        }

        /// <summary>把一件装备直接塞进该小人的空槽（回收落地件用），失败返回 false。</summary>
        public static bool DeliverToPawn(Pawn pawn, HediffDef hediffDef, QualityCategory quality, ThingDef stuff, float severity)
        {
            if (pawn == null || hediffDef == null) return false;
            if (pawn.health == null || pawn.health.hediffSet == null) return false;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                if (comp == null) continue;
                if (comp.TryAddGear(hediffDef, quality, stuff, severity)) return true;
            }
            return false;
        }

        /// <summary>点选目标位置，把槽内装备掷出为部署态建筑（保留耐久、品质与材质），随后回收空槽。</summary>
        public static void BeginThrow(Pawn pawn, GearSlot slot)
        {
            if (pawn == null || slot == null || slot.IsEmpty) return;
            Map map = pawn.Map;
            if (map == null) return;

            Hediff hediff = slot.EquipHediff;
            if (hediff == null) return;
            HediffDef hediffDef = hediff.def;

            QualityCategory quality = QualityCategory.Normal;
            ThingDef stuff = null;
            HediffComp_TVGearQuality qualityComp = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (qualityComp != null)
            {
                quality = qualityComp.quality;
                stuff = qualityComp.stuff;
            }
            float durability = hediff.Severity;

            float range = 20f * TVMobilityUtility.RangeFactor(pawn);
            TargetingParameters tp = new TargetingParameters();
            tp.canTargetLocations = true;
            tp.canTargetPawns = false;
            tp.canTargetBuildings = false;
            tp.canTargetItems = false;
            tp.canTargetFires = false;
            tp.canTargetPlants = false;
            tp.canTargetSelf = false;
            tp.canTargetCorpses = false;

            Action<LocalTargetInfo> action = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid || !targ.Cell.InBounds(map)) return;
                IntVec3 cell = targ.Cell;
                if (!slot.IsEmpty && slot.EquipHediff == hediff) slot.ClearEquip();
                if (pawn.health != null) pawn.health.RemoveHediff(hediff);

                TV_FlyingDeployer pod = ThingMaker.MakeThing(TVDefOf.TV_FlyingDeployerPod, null) as TV_FlyingDeployer;
                if (pod == null) return;
                GenSpawn.Spawn(pod, pawn.PositionHeld, map, WipeMode.Vanish);
                pod.LaunchGear(cell, pawn.DrawPos, hediffDef, quality, stuff, durability, 40);
            };

            Func<LocalTargetInfo, bool> validator = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid) return false;
                IntVec3 cell = targ.Cell;
                if (!cell.InBounds(map)) return false;
                if (cell.Fogged(map)) return false;
                if (pawn.Position.DistanceTo(cell) > range) return false;
                if (cell.GetEdifice(map) != null) return false;
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null) return false;
                if (!terrain.affordances.Contains(TerrainAffordanceDefOf.Light)) return false;
                return true;
            };

            Find.Targeter.BeginTargeting(tp, action, null, validator, pawn, null, null, true, null, null);
        }
    }
}
