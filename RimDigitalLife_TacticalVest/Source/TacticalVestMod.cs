using System;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class TacticalVestMod : Mod
    {
        public const string ModVersion = "v0.1.0";

        private static Harmony harmony;
        private readonly TacticalVestSettings settings;
        private readonly TVSettingsPanel panel;

        public TacticalVestMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<TacticalVestSettings>();
            TacticalVestSettings.Loaded = settings;
            settings.ClampAll();
            panel = new TVSettingsPanel(this, settings);
            if (harmony == null)
            {
                harmony = new Harmony("maiya.rimdigitallife.tacticalvest");
                try
                {
                    // Harmony 3.0 的 PatchAll(Assembly) 参数类型来自 .NET 10 的 System.Runtime，net472 编译会报 CS1705，故用无参重载
#pragma warning disable 0618
                    harmony.PatchAll();
#pragma warning restore 0618
                }
                catch (Exception ex)
                {
                    // 补丁失败不应中断 Mod 构造，否则模组设置页会一起消失
                    Log.Error("[RimDigitalLife.TacticalVest] Harmony patch failed: " + ex);
                }
            }
            Log.Message("[RimDigitalLife.TacticalVest] loaded " + ModVersion);
        }

        public override string SettingsCategory()
        {
            return "RimDigitalLife - Tactical Vest";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            panel.Draw(inRect);
        }
    }
}
