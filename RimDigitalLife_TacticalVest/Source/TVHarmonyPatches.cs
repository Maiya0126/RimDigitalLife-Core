using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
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

    /// <summary>
    /// 背心与新生儿包被的穿戴放行规则。原版按 pawn.DevelopmentalStage 过滤，
    /// 部分外星种族的生命阶段没有对应标记，会被误判为不可穿，所以这里统一接管：
    /// TV_GearVest 系列（战术背心）儿童与成人可穿，婴儿与新生儿不可穿；
    /// TV_Swaddle 系列（新生儿包被）只有婴儿与新生儿可穿。
    /// </summary>
    [HarmonyPatch(typeof(Apparel), nameof(Apparel.PawnCanWear))]
    public static class Patch_Apparel_PawnCanWear
    {
        [HarmonyPrefix]
        public static bool Prefix(Apparel __instance, Pawn pawn, ref bool __result)
        {
            ThingDef def = __instance != null ? __instance.def : null;
            if (def == null || def.defName == null || pawn == null) return true;

            if (def.defName.StartsWith("TV_GearVest"))
            {
                __result = !TVPawnUtility.IsBabyStage(pawn);
                return false;
            }
            if (def.defName.StartsWith("TV_Swaddle"))
            {
                __result = TVPawnUtility.IsBabyStage(pawn);
                return false;
            }
            return true;
        }
    }
}
