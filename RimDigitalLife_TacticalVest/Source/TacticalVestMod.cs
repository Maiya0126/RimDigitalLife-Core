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
        private string carryBuffer = "30";

        public TacticalVestMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<TacticalVestSettings>();
            TacticalVestSettings.Loaded = settings;
            carryBuffer = Mathf.RoundToInt(settings.carryCapacityBonus).ToString();
            if (harmony == null)
            {
                harmony = new Harmony("maiya.rimdigitallife.tacticalvest");
                // Harmony 3.0 的 PatchAll(Assembly) 参数类型来自 .NET 10 的 System.Runtime，net472 编译会报 CS1705，故用无参重载
#pragma warning disable 0618
                harmony.PatchAll();
#pragma warning restore 0618
            }
            Log.Message("[RimDigitalLife.TacticalVest] loaded " + ModVersion);
        }

        public override string SettingsCategory()
        {
            return "RimDigitalLife - Tactical Vest";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            float oldValue = settings.carryCapacityBonus;
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.Label("TV_Settings_CarryHeader".Translate());
            listing.Gap(4f);
            listing.Label("TV_Settings_CarryDesc".Translate(
                TacticalVestSettings.MinCarryBonus.ToString("F0"),
                TacticalVestSettings.MaxCarryBonus.ToString("F0"),
                TacticalVestSettings.DefaultCarryBonus.ToString("F0")));
            listing.Gap(10f);
            listing.TextFieldNumericLabeled<float>(
                "TV_Settings_CarryBonus".Translate(),
                ref settings.carryCapacityBonus,
                ref carryBuffer,
                TacticalVestSettings.MinCarryBonus,
                TacticalVestSettings.MaxCarryBonus);
            settings.carryCapacityBonus = Mathf.Clamp(settings.carryCapacityBonus, TacticalVestSettings.MinCarryBonus, TacticalVestSettings.MaxCarryBonus);
            listing.End();

            if (!Mathf.Approximately(oldValue, settings.carryCapacityBonus))
            {
                TacticalVestSettings.RefreshCarryCache();
                WriteSettings();
            }
        }
    }
}
