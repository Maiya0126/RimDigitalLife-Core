using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    internal static class TVGearRecovery
    {
        /// <summary>把小人身上所有悬浮装备卸下。preferInventory 为 true 时优先放背包，否则落地。</summary>
        public static void RecoverAll(Pawn pawn, bool preferInventory)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff == null || hediff.def != TVDefOf.TV_Hediff_GearSlots) continue;
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff);
                if (comp != null) comp.RecoverAllEquips(preferInventory);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance)
        {
            TVGearRecovery.RecoverAll(__instance, false);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExitMap))]
    public static class Patch_Pawn_ExitMap
    {
        [HarmonyPrefix]
        public static void Prefix(Pawn __instance)
        {
            TVGearRecovery.RecoverAll(__instance, true);
        }
    }
}
