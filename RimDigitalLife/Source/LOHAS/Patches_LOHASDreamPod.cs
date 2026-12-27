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
                Rot4 rot = __instance.Rotation;
                if (rot == Rot4.South)
                {
                    __result = __instance.Position + new IntVec3(0, 0, 1);
                }
                else if (rot == Rot4.East)
                {
                    __result = __instance.Position;
                }
                else if (rot == Rot4.North)
                {
                    __result = __instance.Position + new IntVec3(1, 0, 0);
                }
                else
                {
                    __result = __instance.Position + new IntVec3(1, 0, 1);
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
}
