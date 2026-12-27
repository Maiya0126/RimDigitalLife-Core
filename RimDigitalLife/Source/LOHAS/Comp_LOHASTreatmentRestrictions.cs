using RimWorld;
using System.Collections.Generic;
using Verse;

namespace RimDigitalLife.LOHAS
{
    public class CompProperties_LOHASTreatmentRestrictions : CompProperties
    {
        public List<HediffDef> alwaysTreatableHediffs = new List<HediffDef>();
        public List<HediffDef> neverTreatableHediffs = new List<HediffDef>();
        public List<HediffDef> nonCriticalTreatableHediffs = new List<HediffDef>();
        public List<TraitDef> alwaysTreatableTraits = new List<TraitDef>();
        public List<HediffDef> usageBlockingHediffs = new List<HediffDef>();
        public List<TraitDef> usageBlockingTraits = new List<TraitDef>();
        public List<string> disallowedRaces = new List<string>();
        [MayRequireBiotech]
        public List<XenotypeDef> disallowedXenotypes = new List<XenotypeDef>();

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
