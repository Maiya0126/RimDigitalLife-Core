using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮装备维修：维修包消耗、耐久恢复与整备台附近取包。</summary>
    public static class GearRepairUtility
    {
        /// <summary>每个维修包恢复装备最大耐久的88%。</summary>
        public const float RepairFractionPerKit = 0.88f;

        /// <summary>耐久耗尽后的最低耐久值，此时装备损坏停机但不会销毁。</summary>
        public const float BrokenSeverity = 1f;

        /// <summary>整备台搜索范围内维修包的半径。</summary>
        public const float BenchKitRadius = 12f;

        /// <summary>QuantumNet 网络覆盖时每个维修包额外恢复的比例。</summary>
        public const float QuantumRepairBonus = 1.5f;

        /// <summary>访客在整备台每消耗一个维修包的费用（RimPay 或银币）。</summary>
        public const int VisitorCostPerKit = 50;

        public static bool IsRepairable(Hediff hediff)
        {
            if (hediff == null || hediff.def == null) return false;
            if (hediff.def.CompProps<HediffCompProperties_TVGearDeviceSync>() != null) return false;
            HediffComp_TVGearQuality quality = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (quality == null) return false;
            float ceiling = quality.Ceiling;
            if (ceiling <= 0f) return false;
            // 耐久耗尽后损坏停机，可用维修包修复
            if (hediff.Severity <= 0f) return false;
            return hediff.Severity < ceiling - 0.01f;
        }

        public static bool IsBroken(Hediff hediff)
        {
            return hediff != null && hediff.Severity <= BrokenSeverity + 0.001f;
        }

        /// <summary>装备损坏时自动收回背包或掉在脚边，并发出醒目提醒。</summary>
        public static void ReturnBrokenGear(Pawn pawn, Hediff hediff)
        {
            if (pawn == null || hediff == null || !IsBroken(hediff)) return;
            string label = GearLabel(hediff);
            bool placedInInventory;
            if (!GearEquipUtility.ReturnBrokenGearToPawn(pawn, hediff, out placedInInventory)) return;
            string key = placedInInventory ? "TV_GearBrokeReturnedToInventory" : "TV_GearBrokeDroppedOnGround";
            Messages.Message(key.Translate(label), MessageTypeDefOf.NegativeEvent, false);
        }

        public static float DurabilityRatio(Hediff hediff)
        {
            if (hediff == null) return 0f;
            float ceiling = GearDurability.CeilingOf(hediff);
            if (ceiling <= 0f) return 0f;
            return hediff.Severity / ceiling;
        }

        public static float Repair(Hediff hediff, float fractionMultiplier = 1f)
        {
            if (hediff == null) return 0f;
            float ceiling = GearDurability.CeilingOf(hediff);
            if (ceiling <= 0f) return 0f;
            float before = hediff.Severity;
            float add = ceiling * RepairFractionPerKit * Math.Max(0.1f, fractionMultiplier);
            hediff.Severity = Math.Min(ceiling, before + add);
            return hediff.Severity - before;
        }

        public static string GearLabel(Hediff hediff)
        {
            if (hediff == null) return string.Empty;
            ThingDef itemDef = TVGearRegistry.ItemFor(hediff.def);
            if (itemDef != null) return itemDef.LabelCap.ToString();
            return hediff.def.LabelCap.ToString();
        }

        public static int CountKitsInPawn(Pawn pawn)
        {
            if (pawn == null || pawn.inventory == null || pawn.inventory.innerContainer == null) return 0;
            int count = 0;
            ThingOwner<Thing> container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing != null && thing.def == TVDefOf.TV_GearRepairKit) count += thing.stackCount;
            }
            return count;
        }

        public static bool ConsumeKitFromPawn(Pawn pawn)
        {
            if (pawn == null || pawn.inventory == null || pawn.inventory.innerContainer == null) return false;
            ThingOwner<Thing> container = pawn.inventory.innerContainer;
            for (int i = 0; i < container.Count; i++)
            {
                Thing thing = container[i];
                if (thing == null || thing.def != TVDefOf.TV_GearRepairKit) continue;
                if (thing.stackCount <= 1)
                {
                    container.Remove(thing);
                    thing.Destroy(DestroyMode.Vanish);
                }
                else
                {
                    thing.stackCount -= 1;
                }
                return true;
            }
            return false;
        }

        /// <summary>从整备台附近地面或储存建筑消耗一个维修包；找不到时返回 false。</summary>
        public static bool ConsumeKitAtBench(Map map, IntVec3 center)
        {
            if (map == null) return false;
            List<Thing> things = map.listerThings.ThingsOfDef(TVDefOf.TV_GearRepairKit);
            if (things == null) return false;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null || !thing.Spawned || thing.Map != map) continue;
                if (thing.Position.DistanceTo(center) > BenchKitRadius) continue;
                if (thing.stackCount <= 1)
                {
                    thing.Destroy(DestroyMode.Vanish);
                }
                else
                {
                    thing.stackCount -= 1;
                }
                return true;
            }
            return false;
        }

        public static int CountKitsAtBench(Map map, IntVec3 center)
        {
            int count = 0;
            if (map == null) return count;
            List<Thing> things = map.listerThings.ThingsOfDef(TVDefOf.TV_GearRepairKit);
            if (things == null) return count;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null || !thing.Spawned || thing.Map != map) continue;
                if (thing.Position.DistanceTo(center) > BenchKitRadius) continue;
                count += thing.stackCount;
            }
            return count;
        }

        /// <summary>整备台维修取包：优先整备台附近地面，其次小人背包。</summary>
        public static bool ConsumeKitForBench(Pawn pawn, Map map, IntVec3 center)
        {
            if (ConsumeKitAtBench(map, center)) return true;
            return ConsumeKitFromPawn(pawn);
        }
    }
}
