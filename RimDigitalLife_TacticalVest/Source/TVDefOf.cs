using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    [DefOf]
    public static class TVDefOf
    {
        public static HediffDef TV_Hediff_GearSlots;
        public static HediffDef TV_Hediff_FlightUnit;
        public static ThingDef TV_FlyingDeployerPod;

        static TVDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(TVDefOf));
        }
    }
}
