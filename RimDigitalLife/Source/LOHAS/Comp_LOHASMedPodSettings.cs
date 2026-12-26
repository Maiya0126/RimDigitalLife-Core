using System.Collections.Generic;
using RimWorld;
using System.Xml;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    public class CompProperties_LOHASMedPodSettings : CompProperties
    {
        public float maxDiagnosisTime = 5f;
        public float maxPerHediffHealingTime = 10f;
        public float diagnosisModePowerConsumption = 8000f;
        public float healingModePowerConsumption = 32000f;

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
            if (maxDiagnosisTime > 30f)
            {
                yield return $"{nameof(CompProperties_LOHASMedPodSettings)}.{nameof(maxDiagnosisTime)} above allowed maximum; value capped at 30 seconds";
                maxDiagnosisTime = 30f;
            }
            if (maxPerHediffHealingTime > 30f)
            {
                yield return $"{nameof(CompProperties_LOHASMedPodSettings)}.{nameof(maxPerHediffHealingTime)} above allowed maximum; value capped at 30 seconds";
                maxPerHediffHealingTime = 30f;
            }
        }
    }

    public class Comp_LOHASMedPodSettings : ThingComp
    {
        public CompProperties_LOHASMedPodSettings Props => (CompProperties_LOHASMedPodSettings)props;
    }
}
