using RimWorld;
using System.Collections.Generic;
using Verse;

namespace RimDigitalLife.LOHAS
{
    public class CompProperties_LOHASTreatmentRestrictions : CompProperties
    {
        public List<HediffDef> alwaysTreatableHediffs = null;
        public List<HediffDef> neverTreatableHediffs = null;
        public List<HediffDef> nonCriticalTreatableHediffs = null;
        public List<TraitDef> alwaysTreatableTraits = null;
        public List<HediffDef> usageBlockingHediffs = null;
        public List<TraitDef> usageBlockingTraits = null;
        public List<string> disallowedRaces = null;
        [MayRequireBiotech]
        public List<XenotypeDef> disallowedXenotypes = null;

        public CompProperties_LOHASTreatmentRestrictions()
        {
            compClass = typeof(Comp_LOHASTreatmentRestrictions);
        }
    }

    public class Comp_LOHASTreatmentRestrictions : ThingComp
    {
        public CompProperties_LOHASTreatmentRestrictions Props => (CompProperties_LOHASTreatmentRestrictions)props;
    }
}
