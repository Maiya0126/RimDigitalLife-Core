using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    /// <summary>医疗舱寻床工具。移植自MedPodRestUtility（CC BY-SA 4.0）。</summary>
    public static class LOHASMedPodRestUtility
    {
        private static List<ThingDef> medPodDefsBestToWorst
        {
            get
            {
                if (medPodDefsBestToWorstCached == null)
                {
                    medPodDefsBestToWorstCached = new List<ThingDef> { LOHASMedPodDef.LOHAS_MediPod, LOHASMedPodDef.LOHAS_VetPod };
                }
                return medPodDefsBestToWorstCached;
            }
        }

        private static List<ThingDef> medPodDefsBestToWorstCached;

        private static List<Thing> tempMedPodList = new List<Thing>();

        public static string NoPathTrans;

        public static void ResetStaticData()
        {
            NoPathTrans = "NoPath".Translate();
        }

        private static Type hospitalBedCompType;
        private static bool hospitalBedCompTypeSearched;
        private static PropertyInfo hospitalProperty;
        private static PropertyInfo surgeryProperty;

        private static Type HospitalBedCompType
        {
            get
            {
                if (!hospitalBedCompTypeSearched)
                {
                    hospitalBedCompTypeSearched = true;
                    Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < assemblies.Length; i++)
                    {
                        Type t = assemblies[i].GetType("Hospital.CompHospitalBed", false);
                        if (t != null)
                        {
                            hospitalBedCompType = t;
                            hospitalProperty = t.GetProperty("Hospital", BindingFlags.Public | BindingFlags.Instance);
                            surgeryProperty = t.GetProperty("Surgery", BindingFlags.Public | BindingFlags.Instance);
                            break;
                        }
                    }
                }
                return hospitalBedCompType;
            }
        }

        private static bool GetHospitalBool(Thing thing, PropertyInfo property)
        {
            Type compType = HospitalBedCompType;
            ThingWithComps thingWithComps = thing as ThingWithComps;
            if (compType == null || thingWithComps == null || thingWithComps.AllComps == null || property == null)
            {
                return false;
            }
            List<ThingComp> comps = thingWithComps.AllComps;
            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (comp != null && comp.GetType() == compType)
                {
                    object value = property.GetValue(comp, null);
                    return value is bool b && b;
                }
            }
            return false;
        }

        /// <summary>康复舱是否被殖民地医院标记为医院床或手术床（软兼容，不依赖 Hospital 程序集）。</summary>
        public static bool IsHospitalMarked(Thing thing)
        {
            if (HospitalBedCompType == null)
            {
                return false;
            }
            return GetHospitalBool(thing, hospitalProperty) || GetHospitalBool(thing, surgeryProperty);
        }

        public static bool IsValidBedForUserType(Building_LOHASMedPod bedMedPod, Pawn pawn)
        {
            if (pawn.RaceProps.Animal && !bedMedPod.def.building.bed_humanlike)
            {
                return true;
            }
            bool isSlave = pawn.GuestStatus == GuestStatus.Slave;
            bool isPrisoner = pawn.GuestStatus == GuestStatus.Prisoner;

            if (bedMedPod.ForSlaves != isSlave)
            {
                return false;
            }
            if (bedMedPod.ForPrisoners != isPrisoner)
            {
                return false;
            }
            if (bedMedPod.ForColonists && !pawn.IsColonist && !(bedMedPod.allowGuests && IsAllowedExternalGuest(pawn)))
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 允许非玩家且非敌对的类人访客使用医疗舱，包括原版访客、商队、友军以及 Hospitality 访客。
        /// </summary>
        public static bool IsAllowedExternalGuest(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return false;
            }
            if (pawn.Faction == null || pawn.Faction == Faction.OfPlayer)
            {
                return false;
            }
            if (pawn.Faction.HostileTo(Faction.OfPlayer))
            {
                return false;
            }
            GuestStatus? status = pawn.GuestStatus;
            if (status == GuestStatus.Prisoner || status == GuestStatus.Slave)
            {
                return false;
            }
            if (pawn.HostFaction != null && pawn.HostFaction != Faction.OfPlayer)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 允许非玩家且非敌对派系的动物（商队驮兽、友军动物等）使用兽用舱并参与治疗结算。
        /// 野生动物没有派系，不纳入，避免医生满地图把野兽搬进舱。
        /// </summary>
        public static bool IsAllowedExternalAnimal(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Animal)
            {
                return false;
            }
            if (pawn.Faction == null || pawn.Faction == Faction.OfPlayer)
            {
                return false;
            }
            if (pawn.Faction.HostileTo(Faction.OfPlayer))
            {
                return false;
            }
            return true;
        }

        public static bool IsValidMedPodFor(Building_LOHASMedPod bedMedPod, Pawn patientPawn, Pawn travelerPawn, GuestStatus? guestStatus = null)
        {
            if (bedMedPod == null)
            {
                return false;
            }
            if (patientPawn.IsColonist && IsHospitalMarked(bedMedPod))
            {
                return false;
            }
            if (bedMedPod.CheckupPending)
            {
                return false;
            }
            if (!bedMedPod.powerComp.PowerOn)
            {
                return false;
            }
            if (bedMedPod.IsForbidden(travelerPawn))
            {
                return false;
            }
            if (!travelerPawn.CanReserve(bedMedPod))
            {
                Pawn otherPawn = travelerPawn.Map.reservationManager.FirstRespectedReserver(bedMedPod, patientPawn);
                if (otherPawn != null)
                {
                    JobFailReason.Is("ReservedBy".Translate(otherPawn.LabelShort, otherPawn));
                }
                return false;
            }
            if (!travelerPawn.CanReach(bedMedPod, PathEndMode.OnCell, Danger.Deadly))
            {
                JobFailReason.Is(NoPathTrans);
                return false;
            }
            if (travelerPawn.Map.designationManager.DesignationOn(bedMedPod, DesignationDefOf.Deconstruct) != null)
            {
                return false;
            }
            if (!RestUtility.CanUseBedEver(patientPawn, bedMedPod.def))
            {
                return false;
            }
            if (!IsValidBedForUserType(bedMedPod, patientPawn))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(patientPawn, bedMedPod))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(patientPawn, bedMedPod))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(patientPawn, bedMedPod.DisallowedRaces))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(patientPawn, bedMedPod.DisallowedXenotypes))
            {
                return false;
            }
            if (bedMedPod.Aborted)
            {
                return false;
            }
            if (bedMedPod.IsBurning())
            {
                return false;
            }
            if (bedMedPod.IsBrokenDown())
            {
                return false;
            }
            return true;
        }

        public static Building_LOHASMedPod FindBestMedPod(Pawn pawn, Pawn patient)
        {
            if (medPodDefsBestToWorst.Count == 0)
            {
                return null;
            }

            Map map = patient.Map;
            ListerThings listerThings = map.listerThings;
            tempMedPodList.Clear();

            try
            {
                foreach (ThingDef medPodDef in medPodDefsBestToWorst)
                {
                    if (!RestUtility.CanUseBedEver(patient, medPodDef))
                    {
                        continue;
                    }
                    foreach (Thing medPod in listerThings.ThingsOfDef(medPodDef))
                    {
                        var bedMedPod = medPod as Building_LOHASMedPod;
                        if (bedMedPod != null && bedMedPod.Medical
                        && IsValidMedPodFor(bedMedPod, patient, pawn, patient.GuestStatus))
                        {
                            tempMedPodList.Add(bedMedPod);
                        }
                    }
                }

                for (int i = 0; i < 2; i++)
                {
                    Danger maxDanger = i == 0 ? Danger.None : Danger.Deadly;
                    Building_LOHASMedPod bedMedPod = (Building_LOHASMedPod)GenClosest.ClosestThingReachable(patient.Position, map, ThingRequest.ForUndefined(), PathEndMode.OnCell, TraverseParms.For(pawn), validator: thing => thing.Position.GetDangerFor(patient, map) <= maxDanger, customGlobalSearchSet: tempMedPodList);
                    if (bedMedPod != null)
                    {
                        return bedMedPod;
                    }
                }
            }
            finally
            {
                tempMedPodList.Clear();
            }
            return null;
        }
    }
}
