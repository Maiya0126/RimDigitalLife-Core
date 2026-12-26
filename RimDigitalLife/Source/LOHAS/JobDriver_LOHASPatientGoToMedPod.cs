using RimWorld;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    public class JobDriver_LOHASPatientGoToMedPod : JobDriver
    {
        private const TargetIndex MedPodInd = TargetIndex.A;

        protected Building_LOHASMedPod BedMedPod => (Building_LOHASMedPod)job.GetTarget(TargetIndex.A).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(BedMedPod, job, 1, -1, null, errorOnFailed);
        }

        public override bool CanBeginNowWhileLyingDown()
        {
            return JobInBedUtility.InBedOrRestSpotNow(pawn, job.GetTarget(MedPodInd));
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(MedPodInd);
            this.FailOnBurningImmobile(MedPodInd);
            this.FailOn(delegate
            {
                return !BedMedPod.powerComp.PowerOn || !pawn.CanReach(BedMedPod, PathEndMode.OnCell, Danger.Deadly) || !LOHASMedPodRestUtility.IsValidBedForUserType(BedMedPod, pawn);
            });

            yield return Toils_General.DoAtomic(delegate
            {
                job.count = 1;
            });
            yield return Toils_Bed.GotoBed(MedPodInd);
            yield return Toils_LayDown.LayDown(MedPodInd, true, false);
        }
    }
}
