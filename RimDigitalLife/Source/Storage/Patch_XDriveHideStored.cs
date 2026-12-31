using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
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
            MethodInfo thingOverlays = AccessTools.Method(typeof(ThingOverlays), "ThingOverlaysOnGUI");
            if (thingOverlays != null)
            {
                harmony.Patch(
                    thingOverlays,
                    transpiler: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(ThingOverlaysTranspiler)));
            }
            MethodInfo mouseoverReadout = AccessTools.Method(typeof(MouseoverReadout), "MouseoverReadoutOnGUI");
            if (mouseoverReadout != null)
            {
                harmony.Patch(
                    mouseoverReadout,
                    transpiler: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(MouseoverReadoutTranspiler)));
            }
            MethodInfo itemCenterAt = AccessTools.Method(typeof(GenThing), "ItemCenterAt", new[] { typeof(Thing) });
            if (itemCenterAt != null)
            {
                harmony.Patch(
                    itemCenterAt,
                    prefix: new HarmonyMethod(typeof(Patch_XDriveHideStored), nameof(ItemCenterAtPrefix)));
            }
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

        public static IEnumerable<CodeInstruction> ThingOverlaysTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo drawGUIOverlay = AccessTools.Method(typeof(Thing), nameof(Thing.DrawGUIOverlay));
            MethodInfo replacement = AccessTools.Method(typeof(Patch_XDriveHideStored), nameof(DrawThingOverlayIfVisible));
            if (drawGUIOverlay == null || replacement == null)
            {
                return list;
            }
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction ci = list[i];
                if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt)
                    && ci.operand is MethodInfo mi && SameMethod(mi, drawGUIOverlay))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = replacement;
                }
            }
            return list;
        }

        public static void DrawThingOverlayIfVisible(Thing t)
        {
            if (!IsStoredInVault(t))
            {
                t.DrawGUIOverlay();
            }
        }

        public static IEnumerable<CodeInstruction> MouseoverReadoutTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo getThingList = AccessTools.Method(
                typeof(GridsUtility),
                nameof(GridsUtility.GetThingList),
                new[] { typeof(IntVec3), typeof(Map) });
            MethodInfo replacement = AccessTools.Method(typeof(Patch_XDriveHideStored), nameof(VisibleThingList));
            if (getThingList == null || replacement == null)
            {
                return list;
            }
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction ci = list[i];
                if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt)
                    && ci.operand is MethodInfo mi && SameMethod(mi, getThingList))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = replacement;
                }
            }
            return list;
        }

        private static bool SameMethod(MethodInfo a, MethodInfo b)
        {
            return a != null && b != null && (a == b || (a.MetadataToken == b.MetadataToken && a.Module == b.Module));
        }

        public static List<Thing> VisibleThingList(IntVec3 cell, Map map)
        {
            List<Thing> list = cell.GetThingList(map);
            if (map == null || !(cell.GetEdifice(map) is Building_DigitalVault))
            {
                return list;
            }
            return list.FindAll(t => t == null || t.def == null || t.def.category != ThingCategory.Item);
        }

        public static bool ItemCenterAtPrefix(Thing thing, ref Vector3 __result)
        {
            if (!IsStoredInVault(thing))
            {
                return true;
            }
            Vector3 pos = thing.Position.ToVector3Shifted();
            pos.y = thing.def.Altitude;
            __result = pos;
            return false;
        }
    }
}
