using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    [DefOf]
    public static class TVDefOf
    {
        public static HediffDef TV_Hediff_GearSlots;
        public static HediffDef TV_Hediff_FlightUnit;
        public static HediffDef TV_Hediff_WingZero;
        public static HediffDef TV_Hediff_StrikeFreedom;
        public static HediffDef TV_Hediff_FieldProjector;
        public static HediffDef TV_Hediff_CoverProjector;
        public static HediffDef TV_Hediff_EMPArm;
        public static HediffDef TV_Hediff_BladeArm;
        public static HediffDef TV_Hediff_RailPistol;
        public static HediffDef TV_Hediff_CarryRack;
        public static HediffDef TV_Hediff_GameSuite;
        public static HediffDef TV_Hediff_SuiteResearch;
        public static HediffDef TV_Hediff_SuiteIndustry;
        public static HediffDef TV_Hediff_SuiteFarming;
        public static HediffDef TV_Hediff_SuiteChores;
        public static HediffDef TV_Hediff_CareKit;
        public static HediffDef TV_Hediff_SuiteRecovery;
        public static ThingDef TV_Equip_GameSuite;
        public static ThingDef TV_FlyingDeployerPod;
        public static ThingDef TV_FunnelSwarm;
        public static ThingDef TV_DeployedGear;
        public static ThingDef TV_DeployedFieldProjector;
        public static ThingDef TV_PersonalField;
        public static ThingDef TV_GearRepairKit;
        public static ThingDef TV_TacticalBench;

        static TVDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(TVDefOf));
        }
    }
}
