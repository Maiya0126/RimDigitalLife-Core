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
            return EquipInventoryThing(pawn, slot, thing);
        }

        public static bool EquipInventoryThing(Pawn pawn, GearSlot slot, Thing thing)
        {
            if (pawn == null || slot == null || thing == null || thing.def == null) return false;
            if (thing.def.IsApparel) return false;
            if (!slot.IsEmpty) return false;
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            if (!pawn.inventory.innerContainer.Contains(thing)) return false;
            if (!CanEquip(pawn, thing.def)) return false;

            pawn.inventory.innerContainer.Remove(thing);
            return EquipThing(pawn, slot, thing.def, thing, true);
        }

        public static bool EquipFromNearby(Pawn pawn, GearSlot slot, ThingDef itemDef)
        {
            if (pawn == null || slot == null || itemDef == null) return false;
            if (itemDef.IsApparel) return false;
            if (!slot.IsEmpty) return false;

            Thing thing = FindNearbyItem(pawn, itemDef, NearbyEquipRadius);
            if (thing == null) return false;
            return EquipNearbyThing(pawn, slot, thing);
        }

        public static bool EquipNearbyThing(Pawn pawn, GearSlot slot, Thing thing)
        {
            if (pawn == null || slot == null || thing == null || thing.def == null) return false;
            if (thing.def.IsApparel) return false;
            if (!slot.IsEmpty) return false;
            if (!CanEquip(pawn, thing.def)) return false;

            return EquipThing(pawn, slot, thing.def, thing, false);
        }

        /// <summary>殖民地有可用的护理或康复悬浮套件时，自动装进婴儿包被的空槽。</summary>
        public static bool AutoEquipSwaddleCare(Pawn pawn, HediffComp_GearSlots comp)
        {
            if (pawn == null || comp == null) return false;
            if (pawn.Map == null || !pawn.Spawned) return false;
            if (pawn.health == null || pawn.health.hediffSet == null) return false;
            comp.EnsureSlots();
            if (!comp.HasFreeSlot) return false;

            bool installed = false;
            foreach (KeyValuePair<ThingDef, HediffDef> pair in TVGearRegistry.ItemToHediff)
            {
                ThingDef itemDef = pair.Key;
                HediffDef hediffDef = pair.Value;
                if (itemDef == null || itemDef.IsApparel) continue;
                if (TVGearRegistry.CategoryOf(hediffDef) != "care") continue;
                if (!comp.CategoryAllowed(hediffDef)) continue;
                if (IsEquipped(comp, hediffDef)) continue;

                GearSlot slot = FindFreeSlot(comp);
                if (slot == null) break;
                if (!CanEquip(pawn, itemDef)) continue;

                ThingOwner<Thing> owner;
                Thing thing = FindColonyCareItem(pawn, itemDef, out owner);
                if (thing == null) continue;

                if (owner != null) owner.Remove(thing);
                if (EquipThing(pawn, slot, itemDef, thing, owner != null)) installed = true;
            }
            return installed;
        }

        private static bool IsEquipped(HediffComp_GearSlots comp, HediffDef hediffDef)
        {
            if (comp.slots == null) return false;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot != null && slot.EquipHediff != null && slot.EquipHediff.def == hediffDef) return true;
            }
            return false;
        }

        private static GearSlot FindFreeSlot(HediffComp_GearSlots comp)
        {
            if (comp.slots == null) return null;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                if (comp.slots[i] != null && comp.slots[i].IsEmpty) return comp.slots[i];
            }
            return null;
        }

        /// <summary>在当前地图或玩家殖民者背包里找一件可用的护理类悬浮装备。</summary>
        private static Thing FindColonyCareItem(Pawn pawn, ThingDef itemDef, out ThingOwner<Thing> owner)
        {
            owner = null;
            Map map = pawn.Map;
            List<Thing> things = map.listerThings.ThingsOfDef(itemDef);
            if (things != null)
            {
                for (int i = 0; i < things.Count; i++)
                {
                    Thing thing = things[i];
                    if (thing == null || !thing.Spawned || thing.Map != map) continue;
                    if (thing.IsForbidden(pawn) || thing.IsBurning()) continue;
                    if (thing.Position.Fogged(map)) continue;
                    return thing;
                }
            }

            List<Pawn> colonists = map.mapPawns.FreeColonists;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn colonist = colonists[i];
                if (colonist == null || colonist.inventory == null || colonist.inventory.innerContainer == null) continue;
                Thing thing = FindInventoryItem(colonist, itemDef);
                if (thing != null)
                {
                    owner = colonist.inventory.innerContainer;
                    return thing;
                }
            }
            return null;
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

        /// <summary>预设配装应用前确认背包或12格附近是否有对应装备。</summary>
        public static bool HasPresetSource(Pawn pawn, ThingDef itemDef)
        {
            if (pawn == null || itemDef == null) return false;
            if (FindInventoryItem(pawn, itemDef) != null) return true;
            return FindNearbyItem(pawn, itemDef, NearbyEquipRadius) != null;
        }

        /// <summary>预设配装：优先从背包取用，其次从12格附近取用。</summary>
        public static bool EquipPresetItem(Pawn pawn, GearSlot slot, ThingDef itemDef)
        {
            if (EquipFromInventory(pawn, slot, itemDef)) return true;
            return EquipFromNearby(pawn, slot, itemDef);
        }

        private static bool CanEquip(Pawn pawn, ThingDef itemDef)
        {
            if (pawn.health == null || pawn.health.hediffSet == null) return false;

            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(itemDef, out hediffDef)) return false;

            if (HediffComp_GearSlots.PawnHasGear(pawn, hediffDef))
            {
                Messages.Message("TV_GearAlreadyEquipped".Translate(itemDef.LabelCap), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (HediffComp_GearSlots.IsFlightGear(hediffDef))
            {
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    HediffComp_GearSlots gearComp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                    if (gearComp != null && gearComp.HasFlightGear())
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

        /// <summary>耐久耗尽后自动收回背包或掉在脚边，保留品质、材质与损坏耐久。</summary>
        public static bool ReturnBrokenGearToPawn(Pawn pawn, Hediff hediff, out bool placedInInventory)
        {
            placedInInventory = false;
            if (pawn == null || pawn.health == null || hediff == null) return false;
            HediffComp_GearSlots comp = null;
            List<Hediff> hediffs = pawn.health.hediffSet != null ? pawn.health.hediffSet.hediffs : null;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    HediffComp_GearSlots found = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                    if (found != null && found.SlotContaining(hediff) != null)
                    {
                        comp = found;
                        break;
                    }
                }
            }
            if (comp == null) return false;
            GearSlot slot = comp.SlotContaining(hediff);
            if (slot == null) return false;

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
            int itemHp = GearDurability.SeverityToItemHp(hediff.Severity, itemDef, hediffDef, quality, stuff);

            ThingDef useStuff = stuff;
            if (itemDef != null && itemDef.MadeFromStuff && useStuff == null) useStuff = GenStuff.DefaultStuffFor(itemDef);
            Thing thing = itemDef != null ? ThingMaker.MakeThing(itemDef, useStuff) : null;
            if (thing == null) return false;
            CompQuality compQuality = thing.TryGetComp<CompQuality>();
            if (compQuality != null) compQuality.SetQuality(quality, null);
            thing.HitPoints = itemHp;

            bool placed = false;
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                placed = pawn.inventory.innerContainer.TryAdd(thing, false);
                placedInInventory = placed;
            }
            if (!placed && pawn.Spawned && pawn.Map != null)
            {
                placed = GenPlace.TryPlaceThing(thing, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            }
            if (!placed)
            {
                thing.Destroy(DestroyMode.Vanish);
                return false;
            }

            slot.ClearEquip();
            pawn.health.RemoveHediff(hediff);
            return true;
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
