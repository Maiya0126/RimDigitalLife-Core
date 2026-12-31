using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮货箱的负重加成读取模组设置，影响“携带能力”属性与 1.7 的实际负重上限。</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized))]
    public static class Patch_StatWorker_GetValueUnfinalized
    {
        private static readonly FieldInfo StatField = typeof(StatWorker).GetField("stat", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void Postfix(StatWorker __instance, StatRequest req, ref float __result)
        {
            if (StatField == null) return;
            if ((StatDef)StatField.GetValue(__instance) != StatDefOf.CarryingCapacity) return;
            if (!req.HasThing) return;
            Pawn pawn = req.Thing as Pawn;
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            if (!pawn.health.hediffSet.HasHediff(TVDefOf.TV_Hediff_CarryRack)) return;
            __result += TacticalVestSettings.CarryCapacityBonus;
        }
    }

    /// <summary>悬浮推进单元的移速加成读取模组设置，不再写死在 HediffDef 里。</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized))]
    public static class Patch_StatWorker_GetValueUnfinalized_MoveSpeed
    {
        private static readonly FieldInfo StatField = typeof(StatWorker).GetField("stat", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void Postfix(StatWorker __instance, StatRequest req, ref float __result)
        {
            if (StatField == null) return;
            if ((StatDef)StatField.GetValue(__instance) != StatDefOf.MoveSpeed) return;
            if (!req.HasThing) return;
            Pawn pawn = req.Thing as Pawn;
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            if (!pawn.health.hediffSet.HasHediff(TVDefOf.TV_Hediff_FlightUnit)) return;
            __result += TacticalVestSettings.FlightMoveSpeed;
        }
    }

    /// <summary>
    /// 1.7 的 MassUtility.Capacity 直接按 BodySize * 35 计算，不再读取 CarryingCapacity 属性，
    /// 这里单独补上悬浮货箱的负重上限加成，使实际负重与装备页显示同步变化。
    /// </summary>
    [HarmonyPatch(typeof(MassUtility), nameof(MassUtility.Capacity))]
    public static class Patch_MassUtility_Capacity
    {
        public static void Postfix(Pawn p, StringBuilder explanation, ref float __result)
        {
            if (__result <= 0f) return;
            if (p == null || p.health == null || p.health.hediffSet == null) return;
            if (!p.health.hediffSet.HasHediff(TVDefOf.TV_Hediff_CarryRack)) return;
            __result += TacticalVestSettings.CarryCapacityBonus;
        }
    }
}
