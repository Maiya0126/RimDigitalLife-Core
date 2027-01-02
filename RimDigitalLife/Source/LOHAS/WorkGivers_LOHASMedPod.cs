using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    /// <summary>病人自救去医疗舱（可走动的病人自己找舱躺上）。</summary>
    public class WorkGiver_LOHASPatientGoToMedPod : WorkGiver
    {
        public override Job NonScanJob(Pawn pawn)
        {
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, pawn);
            if (bedMedPod == null)
            {
                return null;
            }
            Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_PatientGoToMedPod, bedMedPod);
            job.count = 1;
            return job;
        }
    }

    /// <summary>访客（Hospitality）也能像 MedPod 一样触发去医疗舱。</summary>
    public class JobGiver_LOHASPatientGoToMedPod : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, pawn);
            return (bedMedPod != null) ? JobMaker.MakeJob(LOHASMedPodDef.LOHAS_PatientGoToMedPod, bedMedPod) : null;
        }
    }

    /// <summary>医生把躺普通床的病人抬去医疗舱。</summary>
    public class WorkGiver_LOHASDoctorCarryFromBedToMedPod : WorkGiver_LOHASDoctorRescueToMedPod
    {
        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            List<Pawn> list = pawn.Map.mapPawns.SpawnedPawnsInFaction(pawn.Faction);
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].InBed())
                {
                    return false;
                }
            }
            return true;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = t as Pawn;
            if (patient == null || patient == pawn || !patient.InBed() || patient.CurrentBed()?.def.thingClass == typeof(Building_LOHASMedPod) || patient.health.surgeryBills.Bills.Any(x => x.suspended == false) || patient.IsForbidden(pawn) || !pawn.CanReserve(patient, 1, -1, null, forced) || GenAI.EnemyIsNear(patient, 40f) || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                return false;
            }
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, patient);
            if (bedMedPod != null && LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(patient, bedMedPod) && LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(patient, bedMedPod) && patient.CanReserve(bedMedPod))
            {
                return true;
            }
            return false;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = t as Pawn;
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, patient);
            Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_CarryToMedPod, patient, bedMedPod);
            job.count = 1;
            return job;
        }
    }

    /// <summary>医生把倒地病人救援进医疗舱。</summary>
    public class WorkGiver_LOHASDoctorRescueToMedPod : WorkGiver_RescueDowned
    {
        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = t as Pawn;
            bool sameFaction = patient != null && patient.Faction == pawn.Faction;
            bool externalAllowed = patient != null && (LOHASMedPodRestUtility.IsAllowedExternalGuest(patient) || LOHASMedPodRestUtility.IsAllowedExternalAnimal(patient));
            if (patient == null || !patient.Downed || patient == pawn || (!sameFaction && !externalAllowed) || patient.CurrentBed()?.def.thingClass == typeof(Building_LOHASMedPod) || patient.IsForbidden(pawn) || !pawn.CanReserve(patient, 1, -1, null, forced) || GenAI.EnemyIsNear(patient, 40f) || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                return false;
            }
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, patient);
            if (bedMedPod != null && patient.CanReserve(bedMedPod))
            {
                return true;
            }
            return false;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = t as Pawn;
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(pawn, patient);
            Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_RescueToMedPod, patient, bedMedPod);
            job.count = 1;
            return job;
        }
    }

    /// <summary>典狱长把倒地囚犯送进医疗舱。</summary>
    public class WorkGiver_LOHASWardenRescueToMedPod : WorkGiver_Warden
    {
        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn warden = pawn;
            Pawn prisoner = t as Pawn;
            if (!ShouldTakeCareOfPrisoner(pawn, prisoner))
            {
                return null;
            }
            if (!prisoner.Downed || prisoner.InBed() || prisoner.CurrentBed()?.def.thingClass == typeof(Building_LOHASMedPod) || !warden.CanReserve(prisoner))
            {
                return null;
            }
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(warden, prisoner);
            if (bedMedPod != null && prisoner.CanReserve(bedMedPod))
            {
                Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_RescueToMedPod, prisoner, bedMedPod);
                job.count = 1;
                return job;
            }
            return null;
        }
    }

    /// <summary>典狱长把躺普通床的囚犯抬去医疗舱。</summary>
    public class WorkGiver_LOHASWardenCarryFromBedToMedPod : WorkGiver_Warden
    {
        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn warden = pawn;
            Pawn prisoner = t as Pawn;
            if (!ShouldTakeCareOfPrisoner(pawn, prisoner))
            {
                return null;
            }
            if (!prisoner.InBed() || prisoner.CurrentBed()?.def.thingClass == typeof(Building_LOHASMedPod) || prisoner.health.surgeryBills.Bills.Any(x => x.suspended == false) || !warden.CanReserve(prisoner))
            {
                return null;
            }
            Building_LOHASMedPod bedMedPod = LOHASMedPodRestUtility.FindBestMedPod(warden, prisoner);
            if (bedMedPod != null && LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(prisoner, bedMedPod) && LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(prisoner, bedMedPod) && prisoner.CanReserve(bedMedPod))
            {
                Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_CarryToMedPod, prisoner, bedMedPod);
                job.count = 1;
                return job;
            }
            return null;
        }
    }
}
