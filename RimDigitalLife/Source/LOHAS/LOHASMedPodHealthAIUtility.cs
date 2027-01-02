using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>医疗舱AI判定工具。移植自MedPodHealthAIUtility（CC BY-SA 4.0）。</summary>
    public static class LOHASMedPodHealthAIUtility
    {
        // 事件型机械感染会被事件源反复补上，医疗舱自动治疗后只会来回刷屏，默认不纳入自动就医与体检。
        private const string DefaultIgnoredHediffDefName = "SensoryMechanites";

        private static string cachedIgnoredRaw;
        private static HashSet<HediffDef> cachedIgnoredDefs;

        public static bool IsIgnoredHediff(HediffDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (string.Equals(def.defName, DefaultIgnoredHediffDefName, StringComparison.Ordinal))
            {
                return true;
            }
            string raw = RimDigitalMod.settings?.lohasIgnoredMedPodHediffs ?? "";
            if (cachedIgnoredDefs == null || !string.Equals(raw, cachedIgnoredRaw, StringComparison.Ordinal))
            {
                HashSet<HediffDef> set = new HashSet<HediffDef>();
                string[] tokens = raw.Split(new[] { ',', '，', ';', '；', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < tokens.Length; i++)
                {
                    string token = tokens[i].Trim();
                    if (token.Length == 0)
                    {
                        continue;
                    }
                    HediffDef found = DefDatabase<HediffDef>.GetNamed(token, false);
                    if (found == null)
                    {
                        found = DefDatabase<HediffDef>.AllDefsListForReading.FirstOrDefault(d =>
                            string.Equals(d.defName, token, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(d.label, token, StringComparison.OrdinalIgnoreCase));
                    }
                    if (found != null)
                    {
                        set.Add(found);
                    }
                }
                cachedIgnoredRaw = raw;
                cachedIgnoredDefs = set;
            }
            return cachedIgnoredDefs.Contains(def);
        }

        public static bool ShouldSeekMedPodRest(Pawn patientPawn, Building_LOHASMedPod bedMedPod)
        {
            var props = bedMedPod.treatmentRestrictions.Props;
            List<HediffDef> alwaysTreatableHediffs = props.alwaysTreatableHediffs;
            List<HediffDef> neverTreatableHediffs = props.neverTreatableHediffs;
            List<HediffDef> nonCriticalTreatableHediffs = props.nonCriticalTreatableHediffs;
            List<HediffDef> usageBlockingHediffs = props.usageBlockingHediffs;
            List<TraitDef> usageBlockingTraits = props.usageBlockingTraits;

            bool isDowned = (patientPawn.Downed && !LifeStageUtility.AlwaysDowned(patientPawn));
            bool hasTendableHediffs = false;
            bool hasSickThoughtHediffs = false;
            bool hasPermanentInjuries = false;
            bool hasChronicDiseases = false;
            bool hasAddictions = false;
            bool hasAlwaysTreatableHediffs = false;
            bool hasNonCriticalHediffs = false;
            bool hasUsageBlockingHediff = false;
            List<Hediff> patientHediffs = patientPawn.health.hediffSet.hediffs;
            for (int i = 0; i < patientHediffs.Count; i++)
            {
                Hediff hediff = patientHediffs[i];
                if (hediff == null)
                {
                    continue;
                }
                HediffDef hediffDef = hediff.def;
                if (IsIgnoredHediff(hediffDef))
                {
                    continue;
                }
                bool isNever = neverTreatableHediffs != null && neverTreatableHediffs.Contains(hediffDef);
                bool isNonCritical = nonCriticalTreatableHediffs != null && nonCriticalTreatableHediffs.Contains(hediffDef);
                if (isNonCritical)
                {
                    hasNonCriticalHediffs = true;
                }
                if (usageBlockingHediffs != null && usageBlockingHediffs.Contains(hediffDef))
                {
                    hasUsageBlockingHediff = true;
                }
                if (!isNever && !isNonCritical)
                {
                    if (hediff.Visible && hediff.TendableNow())
                    {
                        hasTendableHediffs = true;
                    }
                    if (hediffDef.makesSickThought && hediff.Visible)
                    {
                        hasSickThoughtHediffs = true;
                    }
                    if (hediffDef.chronic)
                    {
                        hasChronicDiseases = true;
                    }
                    if (hediffDef.IsAddiction)
                    {
                        hasAddictions = true;
                    }
                }
                if (!isNever && hediff.IsPermanent())
                {
                    hasPermanentInjuries = true;
                }
                if (alwaysTreatableHediffs != null && alwaysTreatableHediffs.Contains(hediffDef))
                {
                    hasAlwaysTreatableHediffs = true;
                }
            }
            bool hasTendedAndHealingInjuries = patientPawn.health.hediffSet.HasTendedAndHealingInjury();
            bool hasImmunizableNotImmuneHediffs = patientPawn.health.hediffSet.HasImmunizableNotImmuneHediff();
            bool hasMissingBodyParts = false;
            if (neverTreatableHediffs == null || !neverTreatableHediffs.Contains(HediffDefOf.MissingBodyPart))
            {
                List<Hediff_MissingPart> missingParts = patientPawn.health.hediffSet.GetMissingPartsCommonAncestors();
                for (int i = 0; i < missingParts.Count; i++)
                {
                    if (missingParts[i].def.isBad)
                    {
                        hasMissingBodyParts = true;
                        break;
                    }
                }
            }
            bool hasGreylistedHediffsDuringTreatment = hasNonCriticalHediffs && patientPawn.CurrentBed() == bedMedPod;
            bool hasNoBlockingHediffsOrTraits = !hasUsageBlockingHediff && !HasUsageBlockingTraits(patientPawn, usageBlockingTraits);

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
            // 本模组的医疗舱全自动运行，不消耗药物，不需要殖民者把医疗护理等级调到普通药物以上。
            return patientPawn != null;
        }

        /// <summary>
        /// 兽用舱不看人类那套“医疗护理等级必须≥普通药物”的门槛：
        /// 动物默认医疗护理是 NoMeds，只需没有被设为 NoCare 即可（与 ShouldEverReceiveMedicalCareFromPlayer 一致）。
        /// </summary>
        public static bool HasAllowedMedicalCareCategory(Pawn patientPawn, Building_LOHASMedPod bedMedPod)
        {
            if (patientPawn == null)
            {
                return false;
            }
            if (patientPawn.RaceProps.Animal && bedMedPod != null && !bedMedPod.def.building.bed_humanlike)
            {
                return patientPawn.playerSettings == null || patientPawn.playerSettings.medCare != MedicalCareCategory.NoCare;
            }
            return true;
        }

        public static bool HasUsageBlockingHediffs(Pawn patientPawn, List<HediffDef> usageBlockingHediffs)
        {
            if (usageBlockingHediffs.NullOrEmpty())
            {
                return false;
            }
            List<Hediff> patientHediffs = patientPawn.health.hediffSet.hediffs;
            for (int i = 0; i < patientHediffs.Count; i++)
            {
                Hediff hediff = patientHediffs[i];
                if (hediff != null && usageBlockingHediffs.Contains(hediff.def))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool HasUsageBlockingTraits(Pawn patientPawn, List<TraitDef> usageBlockingTraits)
        {
            if (usageBlockingTraits.NullOrEmpty())
            {
                return false;
            }
            List<Trait> allTraits = patientPawn.story?.traits?.allTraits;
            if (allTraits == null)
            {
                return false;
            }
            for (int i = 0; i < allTraits.Count; i++)
            {
                Trait trait = allTraits[i];
                if (trait != null && usageBlockingTraits.Contains(trait.def))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
