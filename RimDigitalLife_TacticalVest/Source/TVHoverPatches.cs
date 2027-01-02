using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮推进单元的穿戴视觉：读取 HediffComp_FlightUnit 的当前高度（含起飞/落地插值与呼吸浮动），
    /// 把佩戴者绘制位置上移，同时把影子拉回地面，形成高度可变的悬浮效果。只改渲染位置，不动逻辑数据。
    /// </summary>
    internal static class TVHoverUtility
    {
        public static bool IsHovering(Pawn pawn)
        {
            return TVFlightUtility.ShouldVisuallyHover(pawn);
        }

        public static float HeightFor(Pawn pawn)
        {
            return TVFlightUtility.GetVisualHeight(pawn);
        }
    }

    /// <summary>把悬浮佩戴者的绘制位置按当前飞行高度上移（参考联合重工的高度偏移方式）。</summary>
    [HarmonyPatch(typeof(Pawn), "get_DrawPos")]
    public static class Patch_Pawn_DrawPos
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref Vector3 __result)
        {
            if (__instance == null || __instance.Map == null || !TVHoverUtility.IsHovering(__instance)) return;
            float height = TVHoverUtility.HeightFor(__instance);
            if (height <= 0.001f) return;
            float maxZ = __instance.Map.Size.z - 1.5f;
            if (__result.z + height > maxZ)
            {
                height = Mathf.Max(0f, maxZ - __result.z);
            }
            __result.z += height;
            __result.y += 0.02f;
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
            if (pawn == null || !TVHoverUtility.IsHovering(pawn)) return;
            float height = TVHoverUtility.HeightFor(pawn);
            if (height <= 0.001f) return;
            drawLoc.z -= height;
            drawLoc.y -= 0.02f;
        }
    }
}
