using HarmonyLib;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活睡眠舱床铺位补丁：2x2建筑仅1个睡位，槽位落在按摩舱一侧，并随建筑朝向旋转。
    /// 贴图对应关系：South蛋舱在左列（床头左上格），East在底行（床头左下格），
    /// North在右列（床头右下格），West在顶行（床头右上格）。
    /// </summary>
    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.SleepingSlotsCount), MethodType.Getter)]
    public static class LOHAS_Harmony_DreamPodSleepingSlotsCount
    {
        public static void Postfix(ref int __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASDreamPod))
            {
                __result = 1;
            }
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetSleepingSlotPos))]
    public static class LOHAS_Harmony_DreamPodGetSleepingSlotPos
    {
        public static void Postfix(ref IntVec3 __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASDreamPod))
            {
                // 站位格必须取自 OccupiedRect：偶数尺寸在 South/West 时 Position 是右上角，
                // 不能直接对 Position 加偏移，否则睡位落到占用格之外，LayDown 会报红。
                CellRect rect = __instance.OccupiedRect();
                Rot4 rot = __instance.Rotation;
                if (rot == Rot4.South)
                {
                    __result = new IntVec3(rect.minX, 0, rect.maxZ);
                }
                else if (rot == Rot4.East)
                {
                    __result = new IntVec3(rect.minX, 0, rect.minZ);
                }
                else if (rot == Rot4.North)
                {
                    __result = new IntVec3(rect.maxX, 0, rect.minZ);
                }
                else
                {
                    __result = new IntVec3(rect.maxX, 0, rect.maxZ);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetFootSlotPos))]
    public static class LOHAS_Harmony_DreamPodGetFootSlotPos
    {
        public static void Postfix(ref IntVec3 __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASDreamPod))
            {
                __result = __instance.GetSleepingSlotPos(0) + __instance.Rotation.FacingCell;
            }
        }
    }

    // 睡眠舱内只显示闭合舱盖，不显示小人头部与身体，避免睡下后脸从盖板边缘漏出。
    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt))]
    public static class LOHAS_Harmony_DreamPodHideSleeperRender
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return ___pawn == null || !(___pawn.CurrentBed() is Building_LOHASDreamPod);
        }
    }
}
