using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>背包物品与悬浮装备 Hediff 之间的装备与卸下流转。</summary>
    public static class GearEquipUtility
    {
        /// <summary>婴儿等无法拾取物品的小人可以直接从身边这个范围内取用装备。</summary>
        public const float NearbyEquipRadius = 12f;

        public static bool EquipFromInventory(Pawn pawn, GearSlot slot, ThingDef itemDef)
        {
            if (pawn == null || slot == null || itemDef == null) return false;
            if (itemDef.IsApparel) return false;
            if (!slot.IsEmpty) return false;
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return false;

            Thing thing = FindInventoryItem(pawn, itemDef);
            if (thing == null) return false;
            if (!CanEquip(pawn, itemDef)) return false;

            pawn.inventory.innerContainer.Remove(thing);
            return EquipThing(pawn, slot, itemDef, thing, true);
        }

        public static bool EquipFromNearby(Pawn pawn, GearSlot slot, ThingDef itemDef)
        {
            if (pawn == null || slot == null || itemDef == null) return false;
            if (itemDef.IsApparel) return false;
            if (!slot.IsEmpty) return false;

            Thing thing = FindNearbyItem(pawn, itemDef, NearbyEquipRadius);
            if (thing == null) return false;
            if (!CanEquip(pawn, itemDef)) return false;

            return EquipThing(pawn, slot, itemDef, thing, false);
        }

        /// <summary>由另一名小人从自己背包或身边地面取出装备，安装到目标小人（如婴儿包被）的空槽。</summary>
        public static bool EquipFromProvider(Pawn provider, Pawn target, ThingDef itemDef)
        {
            if (provider == null || target == null || itemDef == null) return false;
            if (itemDef.IsApparel) return false;
            if (provider.Map == null || target.Map == null || provider.Map != target.Map) return false;
            if (!provider.Spawned || !target.Spawned) return false;
            if (provider.Position.DistanceTo(target.Position) > NearbyEquipRadius) return false;

            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(itemDef, out hediffDef)) return false;

            HediffComp_GearSlots targetComp = FindGearSlots(target);
            if (targetComp == null) return false;
            if (!targetComp.CategoryAllowed(hediffDef)) return false;
            if (HediffComp_GearSlots.IsFootOnly(hediffDef) && targetComp.HasFootOnlyGear()) return false;
            if (!CanEquip(target, itemDef)) return false;

            targetComp.EnsureSlots();
            GearSlot slot = null;
            if (targetComp.slots != null)
            {
                for (int i = 0; i < targetComp.slots.Count; i++)
                {
                    if (targetComp.slots[i] != null && targetComp.slots[i].IsEmpty)
                    {
                        slot = targetComp.slots[i];
                        break;
                    }
                }
            }
            if (slot == null) return false;

            Thing thing = FindInventoryItem(provider, itemDef);
            bool fromInventory = thing != null;
            if (fromInventory)
            {
                provider.inventory.innerContainer.Remove(thing);
            }
            else
            {
                thing = FindNearbyItem(provider, itemDef, NearbyEquipRadius);
                if (thing == null) return false;
            }
            return EquipThing(target, slot, itemDef, thing, fromInventory);
        }

        public static HediffComp_GearSlots FindGearSlots(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return null;
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_GearSlots, false);
            return hediff != null ? HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff) : null;
        }

        public static Thing FindInventoryItem(Pawn pawn, ThingDef itemDef)
        {
            if (pawn == null || itemDef == null || pawn.inventory == null || pawn.inventory.innerContainer == null) return null;
            ThingOwner<Thing> container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                if (container[i] != null && container[i].def == itemDef) return container[i];
            }
            return null;
        }

        public static Thing FindNearbyItem(Pawn pawn, ThingDef itemDef, float radius)
        {
            if (pawn == null || itemDef == null || pawn.Map == null || !pawn.Spawned) return null;
            Map map = pawn.Map;
            List<Thing> things = map.listerThings.ThingsOfDef(itemDef);
            if (things == null) return null;

            Thing best = null;
            float bestDist = radius;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null || !thing.Spawned || thing.Map != map) continue;
                if (thing.IsForbidden(pawn) || thing.IsBurning()) continue;
                if (thing.Position.Fogged(map)) continue;
                float dist = pawn.Position.DistanceTo(thing.Position);
                if (dist > radius || dist >= bestDist) continue;
                best = thing;
                bestDist = dist;
            }
            return best;
        }

        private static bool CanEquip(Pawn pawn, ThingDef itemDef)
        {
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
            return true;
        }

        private static bool EquipThing(Pawn pawn, GearSlot slot, ThingDef itemDef, Thing thing, bool alreadyRemoved)
        {
            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(itemDef, out hediffDef)) return false;

            int itemHp = thing.HitPoints;
            QualityCategory quality = QualityCategory.Normal;
            QualityUtility.TryGetQuality(thing, out quality);
            ThingDef stuff = thing.Stuff;

            if (!alreadyRemoved && thing.Spawned) thing.DeSpawn(DestroyMode.Vanish);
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
