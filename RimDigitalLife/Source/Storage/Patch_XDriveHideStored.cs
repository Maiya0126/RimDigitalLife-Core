using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 参考 Adaptive Storage Framework（飞船货舱使用）的隐藏机制：
    /// 云窖格内存储的物品不参与地图网格/实时绘制，不显示禁用角标，也不能被框选或点选。
    /// 实时绘制物品的注销/恢复由 Building_DigitalVault 在收放时处理。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patch_XDriveHideStored
    {
        static Patch_XDriveHideStored()
        {
            Harmony harmony = new Harmony("com.rimdigitallife.xdrive.hide");
            harmony.Patch(
                AccessTools.Method(typeof(SectionLayer_ThingsGeneral), "TakePrintFrom"),
                prefix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(HideThingPrefix)));
            harmony.Patch(
                AccessTools.Method(typeof(OverlayDrawer), "RenderForbiddenOverlay"),
                prefix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(HideThingPrefix)));
            harmony.Patch(
                AccessTools.Method(typeof(ThingWithComps), "DrawAt", new[] { typeof(Vector3), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(HideDrawAtPrefix)));
            harmony.Patch(
                AccessTools.Method(typeof(ThingSelectionUtility), "MultiSelectableThingsInScreenRectDistinct"),
                postfix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(MultiSelectPostfix)));
            harmony.Patch(
                AccessTools.Method(typeof(Selector), "SelectableObjectsUnderMouse"),
                postfix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(SelectableUnderMousePostfix)));
        }

        public static bool IsStoredInVault(Thing t)
        {
            if (t == null || t.def == null || t.def.category != ThingCategory.Item || !t.Spawned)
            {
                return false;
            }
            Map map = t.Map;
            return map != null && t.Position.GetEdifice(map) is Building_DigitalVault;
        }

        public static bool HideThingPrefix(Thing t)
        {
            return !IsStoredInVault(t);
        }

        // DrawAt 的参数表里没有名为 t 的参数，前缀必须用 __instance（否则 WPP 会拒绝挂载）。
        public static bool HideDrawAtPrefix(ThingWithComps __instance)
        {
            return !IsStoredInVault(__instance);
        }

        // 两个过滤方法都没有原参数，必须通过 __result 改写返回序列（写成 values 参数会被 WPP 拒绝挂载）。
        public static void MultiSelectPostfix(ref IEnumerable<Thing> __result)
        {
            if (__result == null)
            {
                return;
            }
            __result = __result.Where(t => !IsStoredInVault(t)).ToList();
        }

        public static void SelectableUnderMousePostfix(ref IEnumerable<object> __result)
        {
            if (__result == null)
            {
                return;
            }
            __result = __result.Where(o => !(o is Thing t) || !IsStoredInVault(t)).ToList();
        }
    }
}
