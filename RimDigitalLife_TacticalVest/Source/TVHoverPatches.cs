using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮推进单元的穿戴视觉：佩戴者身上挂有推进单元 hediff 时，把它整体上浮并做正弦悬浮，
    /// 同时把影子拉回地面，形成悬浮错觉。只改渲染位置，不动 pawn.Position 等逻辑数据。
    /// </summary>
    internal static class TVHoverUtility
    {
        private const float LiftZ = 0.26f;
        private const float LiftY = 0.016f;
        private const float BobAmplitude = 0.035f;
        private const float BobPeriodTicks = 120f;

        public static bool IsHovering(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            if (!pawn.Spawned || pawn.Dead) return false;
            HediffSet set = pawn.health.hediffSet;
            return set.GetFirstHediffOfDef(TVDefOf.TV_Hediff_FlightUnit) != null
                || set.GetFirstHediffOfDef(TVDefOf.TV_Hediff_WingZero) != null
                || set.GetFirstHediffOfDef(TVDefOf.TV_Hediff_StrikeFreedom) != null;
        }

        public static Vector3 OffsetFor(Pawn pawn)
        {
            float phase = (GenTicks.TicksAbs + pawn.thingIDNumber * 71) / BobPeriodTicks * Mathf.PI * 2f;
            float bob = Mathf.Sin(phase) * BobAmplitude;
            return new Vector3(0f, LiftY + bob * 0.3f, LiftZ + bob);
        }
    }

    /// <summary>把悬浮佩戴者的绘制位置整体上浮。</summary>
    [HarmonyPatch(typeof(Pawn), "get_DrawPos")]
    public static class Patch_Pawn_DrawPos
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref Vector3 __result)
        {
            if (!TVHoverUtility.IsHovering(__instance)) return;
            __result += TVHoverUtility.OffsetFor(__instance);
        }
    }

    /// <summary>把悬浮佩戴者的影子拉回真正的落脚格，凸显身体上浮。</summary>
    [HarmonyPatch(typeof(PawnRenderer), "DrawShadowInternal")]
    public static class Patch_PawnRenderer_DrawShadowInternal
    {
        private static readonly FieldInfo PawnField = typeof(PawnRenderer).GetField(
            "pawn", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        [HarmonyPrefix]
        public static void Prefix(PawnRenderer __instance, ref Vector3 drawLoc)
        {
            Pawn pawn = PawnField != null ? PawnField.GetValue(__instance) as Pawn : null;
            if (!TVHoverUtility.IsHovering(pawn)) return;
            drawLoc -= TVHoverUtility.OffsetFor(pawn);
        }
    }
}
