using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 把云窖建筑的 settings.filter 换成 XDriveThingFilter（保留原版过滤能力）。
    /// PostMake 时机替换（Building_Storage.PostMake 创建 settings 后）。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patch_XDriveFilterInject
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Building_Storage), nameof(Building_Storage.PostMake))]
        public static void PostMakePostfix(Building_Storage __instance)
        {
            if (__instance is Building_DigitalVault vault)
            {
                vault.InjectModFilter();
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Building_Storage), nameof(Building_Storage.ExposeData))]
        public static void ExposeDataPostfix(Building_Storage __instance)
        {
            // 存档加载后（settings 由 Scribe_Deep 重建），重新包一层 mod 过滤器
            if (__instance is Building_DigitalVault vault && Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                vault.InjectModFilter();
            }
        }
    }
}
