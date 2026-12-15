using HarmonyLib;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class TacticalVestMod : Mod
    {
        public const string ModVersion = "v0.1.0";

        private static Harmony harmony;

        public TacticalVestMod(ModContentPack content) : base(content)
        {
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
    }
}
