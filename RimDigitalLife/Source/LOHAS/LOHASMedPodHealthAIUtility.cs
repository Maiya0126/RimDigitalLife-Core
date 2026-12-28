using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>医疗舱AI判定工具。移植自MedPodHealthAIUtility（CC BY-SA 4.0）。</summary>
    public static class LOHASMedPodHealthAIUtility
    {
        public static bool ShouldSeekMedPodRest(Pawn patientPawn, Building_LOHASMedPod bedMedPod)
        {
            List<Hediff> patientHediffs = new List<Hediff>();
            patientPawn.health.hediffSet.GetHediffs(ref patientHediffs);

            var props = bedMedPod.treatmentRestrictions.Props;
            List<HediffDef> alwaysTreatableHediffs = props.alwaysTreatableHediffs ?? new List<HediffDef>();
            List<HediffDef> neverTreatableHediffs = props.neverTreatableHediffs ?? new List<HediffDef>();
            List<HediffDef> nonCriticalTreatableHediffs = props.nonCriticalTreatableHediffs ?? new List<HediffDef>();
            List<HediffDef> usageBlockingHediffs = props.usageBlockingHediffs ?? new List<HediffDef>();
            List<TraitDef> usageBlockingTraits = props.usageBlockingTraits ?? new List<TraitDef>();

            bool isDowned = (patientPawn.Downed && !LifeStageUtility.AlwaysDowned(patientPawn));
            bool hasTendableHediffs = patientHediffs.Any(x => x.Visible && x.TendableNow() && !neverTreatableHediffs.Contains(x.def) && !nonCriticalTreatableHediffs.Contains(x.def));
            bool hasTendedAndHealingInjuries = patientPawn.health.hediffSet.HasTendedAndHealingInjury();
            bool hasImmunizableNotImmuneHediffs = patientPawn.health.hediffSet.HasImmunizableNotImmuneHediff();
            bool hasSickThoughtHediffs = patientHediffs.Any(x => x.def.makesSickThought && x.Visible && !neverTreatableHediffs.Contains(x.def) && !nonCriticalTreatableHediffs.Contains(x.def));
            bool hasMissingBodyParts = !patientPawn.health.hediffSet.GetMissingPartsCommonAncestors().Where(x => x.def.isBad).ToList().NullOrEmpty() && !neverTreatableHediffs.Contains(HediffDefOf.MissingBodyPart);
            bool hasPermanentInjuries = patientHediffs.Any(x => x.IsPermanent() && !neverTreatableHediffs.Contains(x.def));
            bool hasChronicDiseases = patientHediffs.Any(x => x.def.chronic && !neverTreatableHediffs.Contains(x.def) && !nonCriticalTreatableHediffs.Contains(x.def));
            bool hasAddictions = patientHediffs.Any(x => x.def.IsAddiction && !neverTreatableHediffs.Contains(x.def) && !nonCriticalTreatableHediffs.Contains(x.def));
            bool hasAlwaysTreatableHediffs = patientHediffs.Any(x => alwaysTreatableHediffs.Contains(x.def));
            bool hasGreylistedHediffsDuringTreatment = patientPawn.CurrentBed() == bedMedPod && patientHediffs.Any(x => nonCriticalTreatableHediffs.Contains(x.def));
            bool hasNoBlockingHediffsOrTraits = !HasUsageBlockingHediffs(patientPawn, usageBlockingHediffs) && !HasUsageBlockingTraits(patientPawn, usageBlockingTraits);

            return (isDowned || hasTendableHediffs || hasTendedAndHealingInjuries || hasImmunizableNotImmuneHediffs || hasSickThoughtHediffs || hasMissingBodyParts || hasPermanentInjuries || hasChronicDiseases || hasAddictions || hasAlwaysTreatableHediffs || hasGreylistedHediffsDuringTreatment) && hasNoBlockingHediffsOrTraits;
        }

        public static bool IsValidRaceForMedPod(Pawn patientPawn, List<string> disallowedRaces)
        {
            string patientRace = patientPawn.def.ToString();
            if (!disallowedRaces.NullOrEmpty())
            {
                return !disallowedRaces.Contains(patientRace);
            }
            return true;
        }

        public static bool IsValidXenotypeForMedPod(Pawn patientPawn, List<XenotypeDef> disallowedXenotypes)
        {
            XenotypeDef patientXenotype = patientPawn.genes?.Xenotype;
            if (patientXenotype == null)
            {
                return true;
            }
            if (!disallowedXenotypes.NullOrEmpty())
            {
                return !disallowedXenotypes.Contains(patientXenotype);
            }
            return true;
        }

        public static bool HasAllowedMedicalCareCategory(Pawn patientPawn)
        {
            bool hasAllowedCareCategory = WorkGiver_DoBill.GetMedicalCareCategory(patientPawn) >= MedicalCareCategory.NormalOrWorse;
            bool isGuest = patientPawn.GuestStatus == GuestStatus.Guest;
            return hasAllowedCareCategory || isGuest;
        }

        /// <summary>
        /// 兽用舱不看人类那套“医疗护理等级必须≥普通药物”的门槛：
        /// 动物默认医疗护理是 NoMeds，只需没有被设为 NoCare 即可（与 ShouldEverReceiveMedicalCareFromPlayer 一致）。
        /// </summary>
        public static bool HasAllowedMedicalCareCategory(Pawn patientPawn, Building_LOHASMedPod bedMedPod)
        {
            if (patientPawn.RaceProps.Animal && bedMedPod != null && !bedMedPod.def.building.bed_humanlike)
            {
                return patientPawn.playerSettings == null || patientPawn.playerSettings.medCare != MedicalCareCategory.NoCare;
            }
            return HasAllowedMedicalCareCategory(patientPawn);
        }

        public static bool HasUsageBlockingHediffs(Pawn patientPawn, List<HediffDef> usageBlockingHediffs)
        {
            if (usageBlockingHediffs.NullOrEmpty())
            {
                return false;
            }
            List<Hediff> patientHediffs = new List<Hediff>();
            patientPawn.health.hediffSet.GetHediffs(ref patientHediffs);
            return patientHediffs.Any(x => usageBlockingHediffs.Contains(x.def));
        }

        public static bool HasUsageBlockingTraits(Pawn patientPawn, List<TraitDef> usageBlockingTraits)
        {
            if (usageBlockingTraits.NullOrEmpty())
            {
                return false;
            }
            return patientPawn.story?.traits.allTraits.Any(x => usageBlockingTraits.Contains(x.def)) ?? false;
        }
    }
}
