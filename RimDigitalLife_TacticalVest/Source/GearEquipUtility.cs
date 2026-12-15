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
            if (!slot.IsEmpty) return false;
            if (pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            if (pawn.health == null || pawn.health.hediffSet == null) return false;

            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(itemDef, out hediffDef)) return false;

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

            slot.ClearEquip();
            pawn.health.RemoveHediff(hediff);

            if (itemDef == null) return false;

            Thing thing = ThingMaker.MakeThing(itemDef, null);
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
    }
}
