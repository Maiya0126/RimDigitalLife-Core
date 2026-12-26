using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>LOHAS医疗舱DefOf。</summary>
    [DefOf]
    public static class LOHASMedPodDef
    {
        public static JobDef LOHAS_CarryToMedPod;
        public static JobDef LOHAS_PatientGoToMedPod;
        public static JobDef LOHAS_RescueToMedPod;

        public static ThingDef LOHAS_MediPod;
        public static ThingDef LOHAS_VetPod;

        static LOHASMedPodDef()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(LOHASMedPodDef));
        }
    }
}
