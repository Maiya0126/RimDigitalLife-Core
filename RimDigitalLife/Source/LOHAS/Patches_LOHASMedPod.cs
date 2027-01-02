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

    // 兽用康复舱（3x3）：睡位固定在正中心格，脚位落在外缘格。
    // 动物渲染直接取 pawn.DrawPos，不做原版人形床尾偏移，所以睡位放中心即可居中。
    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetSleepingSlotPos))]
    public static class LOHAS_Harmony_MedPod_GetSleepingSlotPos
    {
        public static void Postfix(ref IntVec3 __result, Building_Bed __instance)
        {
            if (__instance is Building_LOHASMedPod && !__instance.def.building.bed_humanlike)
            {
                __result = __instance.Position;
            }
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetFootSlotPos))]
    public static class LOHAS_Harmony_MedPod_GetFootSlotPos
    {
        public static void Postfix(ref IntVec3 __result, Building_Bed __instance)
        {
            if (__instance is Building_LOHASMedPod && !__instance.def.building.bed_humanlike)
            {
                __result = __instance.Position + __instance.Rotation.FacingCell;
            }
        }
    }

    // 人形康复舱沿用原版 BedUtility 睡位/脚位。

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
                    __result = 0f;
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
        // 原版对 Medical 床强制要求 ShouldSeekMedicalRest，会把本模组可治的慢性病/成瘾/永久伤挡在门外；
        // 这里对康复舱完整接管判定，用本模组自己的 ShouldSeekMedPodRest 与医疗等级规则。
        public static bool Prefix(Thing bedThing, Pawn sleeper, bool checkSocialProperness, bool allowMedBedEvenIfSetToNoCare, GuestStatus? guestStatusOverride, ref bool __result)
        {
            if (!(bedThing is Building_LOHASMedPod bedMedPod))
            {
                return true;
            }
            __result = CanUseLOHASMedPodNow(bedMedPod, sleeper, checkSocialProperness, allowMedBedEvenIfSetToNoCare, guestStatusOverride);
            return false;
        }

        private static bool CanUseLOHASMedPodNow(Building_LOHASMedPod bedMedPod, Pawn sleeper, bool checkSocialProperness, bool allowMedBedEvenIfSetToNoCare, GuestStatus? guestStatusOverride)
        {
            if (!bedMedPod.Spawned) return false;
            if (bedMedPod.Map != sleeper.MapHeld) return false;
            if (bedMedPod.IsBurning()) return false;
            if (sleeper.HarmedByVacuum && bedMedPod.Position.GetVacuum(bedMedPod.Map) >= 0.5f) return false;
            if (!RestUtility.CanUseBedEver(sleeper, bedMedPod.def)) return false;
            if (sleeper.IsColonist && LOHASMedPodRestUtility.IsHospitalMarked(bedMedPod)) return false;
            if (bedMedPod.CompAssignableToPawn.IdeoligionForbids(sleeper)) return false;

            bool isOwner = bedMedPod.IsOwner(sleeper, out int? assignedSleepingSlot);
            bool isInThisBed = sleeper.CurrentBed(out int? sleepingSlot) == bedMedPod;
            if (!bedMedPod.AnyUnoccupiedSleepingSlot && !isOwner && !isInThisBed) return false;

            GuestStatus? guestStatus = guestStatusOverride ?? sleeper.GuestStatus;
            bool isPrisoner = guestStatus == GuestStatus.Prisoner;
            bool isSlave = guestStatus == GuestStatus.Slave;
            bool isAllowedGuest = bedMedPod.allowGuests
                && (guestStatus == GuestStatus.Guest || LOHASMedPodRestUtility.IsAllowedExternalGuest(sleeper));
            if (checkSocialProperness && !isAllowedGuest && !bedMedPod.IsSociallyProper(sleeper, isPrisoner)) return false;
            if (bedMedPod.ForPrisoners != isPrisoner) return false;
            if (bedMedPod.ForSlaves != isSlave) return false;
            if (bedMedPod.ForPrisoners && !bedMedPod.Position.IsInPrisonCell(bedMedPod.Map)) return false;

            if (bedMedPod.CheckupPending)
            {
                if (!bedMedPod.CheckupRequestedFor(sleeper)) return false;
            }
            else
            {
                if (!bedMedPod.IsPowered) return false;
                if (bedMedPod.Aborted) return false;
                if (!LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(sleeper, bedMedPod.DisallowedRaces)) return false;
                if (!LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(sleeper, bedMedPod.DisallowedXenotypes)) return false;
                if (!LOHASMedPodRestUtility.IsValidBedForUserType(bedMedPod, sleeper)) return false;
                if (!LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(sleeper, bedMedPod)) return false;
                if (!allowMedBedEvenIfSetToNoCare && !LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(sleeper, bedMedPod)) return false;
            }

            if (sleeper.IsColonist && !isPrisoner)
            {
                Job curJob = sleeper.CurJob;
                if ((curJob == null || !curJob.ignoreForbidden) && !sleeper.Downed && bedMedPod.IsForbidden(sleeper)) return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.IsValidBedFor))]
    public static class LOHAS_Harmony_RestUtility_IsValidBedFor
    {
        public static void Postfix(ref bool __result, Thing bedThing, Pawn sleeper, Pawn traveler, bool checkSocialProperness, bool allowMedBedEvenIfSetToNoCare, bool ignoreOtherReservations, GuestStatus? guestStatus)
        {
            if (bedThing is Building_LOHASMedPod bedMedPod && __result && traveler != sleeper && sleeper.Faction != traveler.Faction)
            {
                // 抓捕新囚犯时排除医疗舱，但允许医生搬运已开启访客权限的友方访客
                if (!(bedMedPod.allowGuests && LOHASMedPodRestUtility.IsAllowedExternalGuest(sleeper)))
                {
                    __result = false;
                }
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

    // 医院床颜色只按20%混入原色，保持康复舱贴图完全不透明
    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.DrawColorTwo), MethodType.Getter)]
    public static class LOHAS_Harmony_Bed_DrawColorTwo
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Building_Bed __instance, ref Color __result)
        {
            if (__instance is Building_LOHASMedPod && LOHASMedPodRestUtility.IsHospitalMarked(__instance))
            {
                Color original = __instance.def.graphicData != null ? __instance.def.graphicData.colorTwo : Color.white;
                Color blended = Color.Lerp(original, __result, 0.2f);
                blended.a = 1f;
                __result = blended;
            }
        }
    }
}
