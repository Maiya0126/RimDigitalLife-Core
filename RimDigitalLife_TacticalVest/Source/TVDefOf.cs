using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    [DefOf]
    public static class TVDefOf
    {
        public static HediffDef TV_Hediff_GearSlots;

        static TVDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(TVDefOf));
        }
    }
}
