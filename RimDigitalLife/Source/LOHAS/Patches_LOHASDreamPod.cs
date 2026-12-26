using HarmonyLib;
using RimWorld;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活睡眠舱床铺位补丁：2x2建筑仅1个睡位。
    /// 南朝向（rotatable=false恒South）时原版BedUtility.GetSleepingSlotPos(0) = (minX, maxZ)，
    /// 即左侧蛋形按摩舱列的上格，脚位(minX, minZ)在下格——小人实际躺卧在左侧蛋舱内，无需自定义坐标。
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
}
