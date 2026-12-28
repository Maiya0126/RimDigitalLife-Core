using HarmonyLib;
using RimWorld;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    // ============ 床铺位：单铺居中 ============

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
                // 从 OccupiedRect 取中心格：偶数尺寸（1x2/2x2）的 Position 不是左下角。
                CellRect rect = __instance.OccupiedRect();
                __result = new IntVec3(rect.minX + (rect.Width - 1) / 2, 0, rect.minZ + (rect.Height - 1) / 2);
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
                CellRect rect = __instance.OccupiedRect();
                IntVec3 center = new IntVec3(rect.minX + (rect.Width - 1) / 2, 0, rect.minZ + (rect.Height - 1) / 2);
                __result = center + __instance.Rotation.FacingCell;
            }
        }
    }

    // ============ 病人躺姿：人仰卧、动物侧卧 ============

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

    // ============ 治疗期间屏蔽外部干预 ============

    [HarmonyPatch(typeof(WorkGiver_Tend), nameof(WorkGiver_Tend.HasJobOnThing))]
    public static class LOHAS_Harmony_WorkGiver_Tend
    {
        public static void Postfix(ref bool __result, Thing t)
        {
            Pawn patient = t as Pawn;
            if (patient != null && patient.CurrentBed() is Building_LOHASMedPod bedMedPod && bedMedPod.powerComp != null && bedMedPod.powerComp.PowerOn)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch]
    public static class LOHAS_Harmony_FeedingUtilities
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FeedPatientUtility), "ShouldBeFed");
            yield return AccessTools.Method(typeof(WardenFeedUtility), "ShouldBeFed");
        }

        public static void Postfix(ref bool __result, Pawn p)
        {
            if (p.CurrentBed() is Building_LOHASMedPod bedMedPod && bedMedPod.powerComp != null && bedMedPod.powerComp.PowerOn)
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

    // ============ RestUtility拦截：医疗舱合法性 + 囚犯抓捕排除 ============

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
                            && bedMedPod.powerComp != null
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
                    && bedMedPod.powerComp != null
                    && bedMedPod.powerComp.PowerOn
                    && !bedMedPod.IsForbidden(sleeper)
                    && LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(sleeper, bedMedPod)
                    && LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(sleeper, bedMedPod.DisallowedRaces)
                    && LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(sleeper, bedMedPod.DisallowedXenotypes)
                    && LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(sleeper, bedMedPod)
                    && LOHASMedPodRestUtility.IsValidBedForUserType(bedMedPod, sleeper)
                    && !bedMedPod.Aborted;
            }
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.IsValidBedFor))]
    public static class LOHAS_Harmony_RestUtility_IsValidBedFor
    {
        public static void Postfix(ref bool __result, Thing bedThing, Pawn sleeper, Pawn traveler, bool checkSocialProperness, bool allowMedBedEvenIfSetToNoCare, bool ignoreOtherReservations, GuestStatus? guestStatus)
        {
            if (bedThing is Building_LOHASMedPod && __result && traveler != sleeper && sleeper.Faction != traveler.Faction)
            {
                // 抓捕新囚犯时排除医疗舱（防止囚犯被丢进治疗舱）
                __result = false;
            }
        }
    }

    // ============ 医疗舱访客权限联动 ============

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.SetBedOwnerTypeByInterface))]
    public static class LOHAS_Harmony_BedOwnerType_DisableAllowGuests
    {
        public static void Postfix(Building_Bed __instance, BedOwnerType ownerType)
        {
            if (__instance is Building_LOHASMedPod bedMedPod && ownerType != BedOwnerType.Colonist)
            {
                bedMedPod.allowGuests = false;
            }
        }
    }

    // ============ 典狱长往返死循环防护 ============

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

    // ============ 草案/交互屏蔽 ============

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
