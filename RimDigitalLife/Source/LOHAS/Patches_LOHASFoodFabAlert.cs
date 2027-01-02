using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>屏蔽原版营养膏机警报对乐活出餐终端的误报。终端的营养来自电网，不需要进料口。</summary>
    [HarmonyPatch(typeof(Alert_PasteDispenserNeedsHopper), "BadDispensers", MethodType.Getter)]
    public static class Harmony_Alert_PasteDispenserNeedsHopper_BadDispensers
    {
        public static void Postfix(ref List<Thing> __result)
        {
            if (__result == null || __result.Count == 0)
            {
                return;
            }
            __result.RemoveAll(t => t is Building_LOHASFoodTerminal);
        }
    }
}
