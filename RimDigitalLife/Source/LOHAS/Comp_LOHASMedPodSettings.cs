using System.Collections.Generic;
using RimWorld;
using System.Xml;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    public class CompProperties_LOHASMedPodSettings : CompProperties
    {
        public float maxDiagnosisTime = 8f;
        public float maxPerHediffHealingTime = 18f;
        public float diagnosisModePowerConsumption = 8000f;
        public float healingModePowerConsumption = 32000f;

        // 访客治疗结算：参考 Hospital 模组量级（单次好感1~5，收费约等于一次用药）
        public float guestNutritionPerSeverity = 20f;
        public float guestSilverPerNutrition = 1f;
        public float guestGoodwillPerSeverity = 1f;
        public int guestMaxGoodwill = 5;

        public CompProperties_LOHASMedPodSettings()
        {
            compClass = typeof(Comp_LOHASMedPodSettings);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (string item in base.ConfigErrors(parentDef))
            {
                yield return item;
            }
            if (maxDiagnosisTime > 300f)
            {
                yield return $"{nameof(CompProperties_LOHASMedPodSettings)}.{nameof(maxDiagnosisTime)} above allowed maximum; value capped at 300 seconds";
                maxDiagnosisTime = 300f;
            }
            if (maxPerHediffHealingTime > 300f)
            {
                yield return $"{nameof(CompProperties_LOHASMedPodSettings)}.{nameof(maxPerHediffHealingTime)} above allowed maximum; value capped at 300 seconds";
                maxPerHediffHealingTime = 300f;
            }
        }
    }

    public class Comp_LOHASMedPodSettings : ThingComp
    {
        public CompProperties_LOHASMedPodSettings Props => (CompProperties_LOHASMedPodSettings)props;
    }
}
