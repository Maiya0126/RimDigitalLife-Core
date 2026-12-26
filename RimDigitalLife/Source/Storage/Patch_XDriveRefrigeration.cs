using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive 恒温冷藏（自实现，不依赖 ASF）：
    /// postfix 挂 Thing.AmbientTemperature getter，物品位于通电的云窖格内时改写感知温度。
    /// 3档起：压到 -10℃；5档起：额外保鲜强化（再压到 -18℃，配合腐坏速率公式天然更保鲜）。
    /// 断电时温度还原，存货保留。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patch_XDriveRefrigeration
    {
        public const float RefrigerationTargetTemp = -10f;
        public const float EnhancedTargetTemp = -18f;

        static Patch_XDriveRefrigeration()
        {
            new Harmony("com.rimdigitallife.xdrive").Patch(
                AccessTools.PropertyGetter(typeof(Thing), nameof(Thing.AmbientTemperature)),
                postfix: new HarmonyMethod(typeof(Patch_XDriveRefrigeration), nameof(AmbientTemperaturePostfix)));
        }

        public static void AmbientTemperaturePostfix(Thing __instance, ref float __result)
        {
            if (__instance == null || __instance.def.category != ThingCategory.Item)
            {
                return;
            }
            Map map = __instance.MapHeld;
            if (map == null || !__instance.Spawned)
            {
                return;
            }
            Building_DigitalVault vault = __instance.Position.GetEdifice(map) as Building_DigitalVault;
            if (vault == null)
            {
                return;
            }
            Comp_XDriveUpgrade comp = vault.VaultComp;
            if (comp == null || !comp.RefrigerationActive)
            {
                return;
            }
            float target = comp.EnhancedPreservation ? EnhancedTargetTemp : RefrigerationTargetTemp;
            // 只向下压（制冷），不加热：环境本来更冷就保持环境值
            __result = Mathf.Min(__result, target);
        }
    }
}
