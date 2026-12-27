using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    // ============ 搴婇摵浣嶏細鍗曟Ы灞呬腑 ============

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.SleepingSlotsCount), MethodType.Getter)]
    public static class LOHAS_Harmony_SleepingSlotsCount
    {
        public static void Postfix(ref int __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASMedPod))
            {
                __result = 1;
            }
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetSleepingSlotPos))]
    public static class LOHAS_Harmony_GetSleepingSlotPos
    {
        public static void Postfix(ref IntVec3 __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASMedPod))
            {
                __result = __instance.Position;
            }
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetFootSlotPos))]
    public static class LOHAS_Harmony_GetFootSlotPos
    {
        public static void Postfix(ref IntVec3 __result, ref Building_Bed __instance)
        {
            if (__instance.def.thingClass == typeof(Building_LOHASMedPod))
            {
                __result = __instance.Position + __instance.Rotation.FacingCell;
            }
        }
    }

    // ============ 鐥呬汉韬哄Э锛氫汉浠板崸銆佸姩鐗╀晶鍗?============

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.LayingFacing))]
    public static class LOHAS_Harmony_LayingFacing
    {
        public static void Postfix(ref Rot4 __result, Pawn ___pawn)
        {
            if (___pawn.CurrentBed() is Building_LOHASMedPod bedMedPod)
            {
                if (___pawn.RaceProps.Humanlike)
                {
                    __result = Rot4.South;
                }
                else
                {
                    __result = (bedMedPod.Rotation == Rot4.West) ? Rot4.East : Rot4.West;
                }
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.BodyAngle))]
    public static class LOHAS_Harmony_BodyAngle
    {
        public static void Postfix(ref float __result, Pawn ___pawn)
        {
            if (___pawn.CurrentBed() is Building_LOHASMedPod bedMedPod && !___pawn.RaceProps.Humanlike && !bedMedPod.def.building.bed_humanlike)
            {
                Rot4 rotation = bedMedPod.Rotation;
                if (rotation == Rot4.North)
                {
                    __result = -90f;
                }
                else if (rotation == Rot4.South)
                {
                    __result = 90f;
                }
                else if (rotation == Rot4.East)
                {
                    __result = 180f;
                }
                else
                {
                    __result = 0f;
                }
            }
        }
    }

    // ============ 娌荤枟鏈熼棿灞忚斀澶栭儴骞查 ============

    [HarmonyPatch(typeof(WorkGiver_Tend), nameof(WorkGiver_Tend.HasJobOnThing))]
    public static class LOHAS_Harmony_WorkGiver_Tend
    {
        public static void Postfix(ref bool __result, Thing t)
        {
            Pawn patient = t as Pawn;
            if (patient != null && patient.CurrentBed() is Building_LOHASMedPod bedMedPod && bedMedPod.powerComp.PowerOn)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch]
    public static class LOHAS_Harmony_FeedingUtilities
    {
        public static IEnumerable<MethodInfo> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FeedPatientUtility), "ShouldBeFed");
            yield return AccessTools.Method(typeof(WardenFeedUtility), "ShouldBeFed");
        }

        public static void Postfix(ref bool __result, Pawn p)
        {
            if (p.CurrentBed() is Building_LOHASMedPod bedMedPod && bedMedPod.powerComp.PowerOn)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CurrentlyUsableForBills))]
    public static class LOHAS_Harmony_Pawn_CurrentlyUsableForBills
    {
        public static void Postfix(ref bool __result, Pawn __instance)
        {
            if (__instance.InBed() && __instance.CurrentBed() is Building_LOHASMedPod)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Designator_Strip), nameof(Designator_Strip.CanDesignateThing))]
    public static class LOHAS_Harmony_Designator_Strip
    {
        public static void Postfix(ref AcceptanceReport __result, Thing t)
        {
            if (t is Pawn pawn && !pawn.Dead && pawn.CurrentBed() is Building_LOHASMedPod)
            {
                __result = false;
            }
        }
    }

    // ============ RestUtility鎷︽埅锛氬尰鐤楄埍鍚堟硶鎬?+ 鍥氱姱鎶撴崟鎺掗櫎 ============

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.CanUseBedNow))]
    public static class LOHAS_Harmony_RestUtility_CanUseBedNow
    {
        public static void Postfix(ref bool __result, Thing bedThing, Pawn sleeper)
        {
            if (bedThing is Building_LOHASMedPod bedMedPod)
            {
                if (bedMedPod.CheckupPending)
                {
                    if (bedMedPod.CheckupRequestedFor(sleeper))
                    {
                        __result = bedMedPod.Spawned
                            && !bedMedPod.IsBurning()
                            && sleeper.MapHeld == bedMedPod.Map
                            && bedMedPod.powerComp.PowerOn
                            && !bedMedPod.IsForbidden(sleeper)
                            && LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(sleeper, bedMedPod.DisallowedRaces)
                            && LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(sleeper, bedMedPod.DisallowedXenotypes)
                            && LOHASMedPodRestUtility.IsValidBedForUserType(bedMedPod, sleeper)
                            && !bedMedPod.Aborted;
                    }
                    else
                    {
                        __result = false;
                    }
                    return;
                }
                __result = __result
                    && bedMedPod.powerComp.PowerOn
                    && !bedMedPod.IsForbidden(sleeper)
                    && LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(sleeper, bedMedPod)
                    && LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(sleeper, bedMedPod.DisallowedRaces)
                    && LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(sleeper, bedMedPod.DisallowedXenotypes)
                    && LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(sleeper)
                    && LOHASMedPodRestUtility.IsValidBedForUserType(bedMedPod, sleeper)
                    && !bedMedPod.Aborted;
            }
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.IsValidBedFor))]
    public static class LOHAS_Harmony_RestUtility_IsValidBedFor
    {
        public static void Postfix(ref bool __result, Thing bedThing, Pawn sleeper, Pawn traveler, Pawn sleepingSlotOwnerType, bool checkSocialProperness, bool ignoreOtherReservations, Pawn guestStatus)
        {
            if (bedThing is Building_LOHASMedPod && __result && traveler != sleeper && sleeper.Faction != traveler.Faction)
            {
                // 鎶撴崟鏂板洑鐘椂鎺掗櫎鍖荤枟鑸憋紙闃叉鍥氱姱琚涪杩涙不鐤楄埍锛?                __result = false;
            }
        }
    }

    // ============ 鍏哥嫳闀垮線杩旀寰幆闃叉姢 ============

    [HarmonyPatch(typeof(WorkGiver_Warden_TakeToBed), nameof(WorkGiver_Warden_TakeToBed.JobOnThing))]
    public static class LOHAS_Harmony_WardenTakeToBed
    {
        public static bool Prefix(Thing t, ref Job __result)
        {
            if (t is Pawn prisoner && prisoner.IsPrisonerOfColony && prisoner.CurrentBed() is Building_LOHASMedPod medPod)
            {
                if (LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(prisoner, medPod))
                {
                    __result = null;
                    return false;
                }
            }
            return true;
        }
    }

    // ============ 鑽夌/浜や簰灞忚斀 ============

    [HarmonyPatch(typeof(Pawn_DraftController), "GetGizmos")]
    public static class LOHAS_Harmony_DraftController
    {
        public static void Postfix(Pawn_DraftController __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance.pawn.CurrentBed() is Building_LOHASMedPod)
            {
                var patched = new List<Gizmo>();
                foreach (var gizmo in __result)
                {
                    if (gizmo is Command_Toggle toggleCommand && toggleCommand.defaultDesc == "CommandToggleDraftDesc".Translate())
                    {
                        toggleCommand.Disable("LOHASMedPod_CommandGizmoDisabled_PatientReceivingTreatment".Translate(__instance.pawn.LabelShort, __instance.pawn.CurrentBed()));
                    }
                    patched.Add(gizmo);
                }
                __result = patched;
            }
        }
    }

}
