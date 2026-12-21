using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮货箱的负重加成读取模组设置，而不是固定写死在 HediffDef 里。</summary>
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
}
