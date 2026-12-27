using System.Collections.Generic;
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
                prefix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(HideThingPrefix)));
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

        public static IEnumerable<Thing> MultiSelectPostfix(IEnumerable<Thing> values)
        {
            if (values == null)
            {
                yield break;
            }
            foreach (Thing t in values)
            {
                if (!IsStoredInVault(t))
                {
                    yield return t;
                }
            }
        }

        public static IEnumerable<object> SelectableUnderMousePostfix(IEnumerable<object> values)
        {
            if (values == null)
            {
                yield break;
            }
            foreach (object value in values)
            {
                if (value is Thing t && IsStoredInVault(t))
                {
                    continue;
                }
                yield return value;
            }
        }
    }
}
