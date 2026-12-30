using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// LOHAS医疗舱建筑。移植自MedPod（源码CC BY-SA 4.0, sumghai），适配1.6/1.7。
    /// 状态机：Idle→诊断→逐Hediff治疗→出院。专属核心门槛已移除（成本改零部件）。
    /// </summary>
    public class Building_LOHASMedPod : Building_Bed
    {
        public CompPowerTrader powerComp;
        public Comp_LOHASMedPodSettings medpodSettings;
        public Comp_LOHASTreatmentRestrictions treatmentRestrictions;

        private const int AutoCheckupInterval = 15000; // 6小时游戏时间

        private const float AutoCheckupRadius = 12f;

        private List<Hediff> patientTreatableHediffs = new List<Hediff>();

        private static List<Trait> patientTraitsToRemove = new List<Trait>();

        private Pawn checkupPawn;
        private int checkupAssignedTick;
        private int nextAutoCheckupTick;
        private Pawn checkupFinishedPawn;
        private List<LOHASHealthReport> reports = new List<LOHASHealthReport>();

        private float totalNormalizedSeverities = 0f;

        // 访客治疗结算：已完成的归一化治疗量与一次性结算标记
        private float guestTreatmentSeverity = 0f;
        private bool guestSettlementDone = false;

        public int DiagnosingTicks = 0;
        public int MaxDiagnosingTicks;
        public int PatientBodySizeScaledMaxDiagnosingTicks;
        public int HealingTicks = 0;
        public int MaxHealingTicks;
        public int PatientBodySizeScaledMaxHealingTicks;
        public float DiagnosingPowerConsumption;
        public float HealingPowerConsumption;

        public List<HediffDef> AlwaysTreatableHediffs;
        public List<HediffDef> NeverTreatableHediffs;
        public List<HediffDef> NonCriticalTreatableHediffs;
        public List<HediffDef> UsageBlockingHediffs;
        public List<TraitDef> UsageBlockingTraits;
        public List<TraitDef> AlwaysTreatableTraits;
        public List<string> DisallowedRaces;
        [MayRequireBiotech]
        public List<XenotypeDef> DisallowedXenotypes;

        public int ProgressHealingTicks = 0;
        public int TotalHealingTicks = 0;
        public bool allowGuests = false;
        public bool Aborted = false;

        public enum LOHASMedPodStatus
        {
            Idle = 0, DiagnosisStarted, DiagnosisFinished, HealingStarted, HealingFinished, PatientDischarged, Error
        }

        public LOHASMedPodStatus status = LOHASMedPodStatus.Idle;

        private Sustainer wickSustainer;

        private Pawn PatientPawn => GetCurOccupant(0);

        public IReadOnlyList<LOHASHealthReport> Reports => reports;

        /// <summary>是否可接诊治疗（空闲、有电、无体检占用）。</summary>
        public bool ProcessReady => powerComp != null && powerComp.PowerOn && PatientPawn == null && checkupPawn == null && !Aborted;

        /// <summary>是否通电（用于外圈呼吸灯待机微光）。</summary>
        public bool IsPowered => powerComp != null && powerComp.PowerOn;

        /// <summary>舱体是否运转中（通电且正在诊断/治疗/体征扫描），用于外圈呼吸灯。</summary>
        public bool IsOperating => IsPowered && GantryMoving();

        /// <summary>是否正在等待/进行手动体检。</summary>
        public bool CheckupPending => checkupPawn != null;

        public bool CheckupRequestedFor(Pawn pawn)
        {
            return checkupPawn != null && pawn != null && pawn == checkupPawn;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            Medical = true;
            powerComp = GetComp<CompPowerTrader>();
            medpodSettings = GetComp<Comp_LOHASMedPodSettings>();
            treatmentRestrictions = GetComp<Comp_LOHASTreatmentRestrictions>();

            MaxDiagnosingTicks = GenTicks.SecondsToTicks(medpodSettings.Props.maxDiagnosisTime);
            MaxHealingTicks = GenTicks.SecondsToTicks(medpodSettings.Props.maxPerHediffHealingTime);
            DiagnosingPowerConsumption = medpodSettings.Props.diagnosisModePowerConsumption;
            HealingPowerConsumption = medpodSettings.Props.healingModePowerConsumption;

            AlwaysTreatableHediffs = treatmentRestrictions.Props.alwaysTreatableHediffs ?? new List<HediffDef>();
            NeverTreatableHediffs = treatmentRestrictions.Props.neverTreatableHediffs ?? new List<HediffDef>();
            NonCriticalTreatableHediffs = treatmentRestrictions.Props.nonCriticalTreatableHediffs ?? new List<HediffDef>();
            UsageBlockingHediffs = treatmentRestrictions.Props.usageBlockingHediffs ?? new List<HediffDef>();
            UsageBlockingTraits = treatmentRestrictions.Props.usageBlockingTraits ?? new List<TraitDef>();
            AlwaysTreatableTraits = treatmentRestrictions.Props.alwaysTreatableTraits ?? new List<TraitDef>();
            DisallowedRaces = treatmentRestrictions.Props.disallowedRaces ?? new List<string>();
            DisallowedXenotypes = treatmentRestrictions.Props.disallowedXenotypes ?? new List<XenotypeDef>();

            if (nextAutoCheckupTick <= 0)
            {
                nextAutoCheckupTick = Find.TickManager.TicksGame + AutoCheckupInterval;
            }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (powerComp.PowerOn && ((status == LOHASMedPodStatus.DiagnosisFinished) || (status == LOHASMedPodStatus.HealingStarted) || (status == LOHASMedPodStatus.HealingFinished)))
            {
                DischargePatient(PatientPawn, false);
            }
            ForOwnerType = BedOwnerType.Colonist;
            Medical = false;
            allowGuests = false;
            District district = this.GetDistrict();
            base.DeSpawn(mode);
            if (district != null)
            {
                district.Notify_RoomShapeOrContainedBedsChanged();
                district.Room.Notify_RoomShapeChanged();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref allowGuests, "allowGuests", false);
            Scribe_References.Look(ref checkupPawn, "LOHAS_checkupPawn");
            Scribe_Values.Look(ref checkupAssignedTick, "LOHAS_checkupAssignedTick", 0);
            Scribe_Values.Look(ref nextAutoCheckupTick, "LOHAS_nextAutoCheckupTick", 0);
            Scribe_Values.Look(ref guestTreatmentSeverity, "LOHAS_guestTreatmentSeverity", 0f);
            Scribe_Values.Look(ref guestSettlementDone, "LOHAS_guestSettlementDone", false);
            Scribe_Collections.Look(ref reports, "LOHAS_healthReports", LookMode.Deep);
            if (reports == null)
            {
                reports = new List<LOHASHealthReport>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                reports.RemoveAll(r => r == null);
            }
        }

        public override string GetInspectString()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.AppendInNewLine(powerComp.CompInspectStringExtra());

            if (def.building.bed_humanlike)
            {
                switch (ForOwnerType)
                {
                    case BedOwnerType.Prisoner:
                        stringBuilder.AppendInNewLine("ForPrisonerUse".Translate());
                        break;
                    case BedOwnerType.Slave:
                        stringBuilder.AppendInNewLine("ForSlaveUse".Translate());
                        break;
                    case BedOwnerType.Colonist:
                        stringBuilder.AppendInNewLine(allowGuests ? "LOHASMedPod_Inspect_ColonistAndGuests".Translate() : "ForColonistUse".Translate());
                        break;
                }
            }

            string inspectorStatus;
            if (!powerComp.PowerOn)
            {
                inspectorStatus = "LOHASMedPod_InspectorStatus_NoPower".Translate();
            }
            else
            {
                switch (status)
                {
                    case LOHASMedPodStatus.DiagnosisStarted:
                        float diagnosingProgress = (float)(PatientBodySizeScaledMaxDiagnosingTicks - DiagnosingTicks) / PatientBodySizeScaledMaxDiagnosingTicks * 100;
                        inspectorStatus = CheckupRequestedFor(PatientPawn)
                            ? "LOHASMedPod_InspectorStatus_CheckupProgress".Translate((int)diagnosingProgress)
                            : "LOHASMedPod_InspectorStatus_DiagnosisProgress".Translate((int)diagnosingProgress);
                        break;
                    case LOHASMedPodStatus.DiagnosisFinished:
                        inspectorStatus = "LOHASMedPod_InspectorStatus_DiagnosisComplete".Translate();
                        break;
                    case LOHASMedPodStatus.HealingStarted:
                    case LOHASMedPodStatus.HealingFinished:
                        float healingProgress = (float)ProgressHealingTicks / TotalHealingTicks * 100;
                        inspectorStatus = "LOHASMedPod_InspectorStatus_HealingProgress".Translate((int)healingProgress);
                        break;
                    case LOHASMedPodStatus.PatientDischarged:
                        inspectorStatus = "LOHASMedPod_InspectorStatus_PatientDischarged".Translate();
                        break;
                    default:
                        if (checkupPawn != null && PatientPawn == null)
                        {
                            inspectorStatus = "LOHASMedPod_InspectorStatus_CheckupPending".Translate(checkupPawn.LabelShort);
                        }
                        else
                        {
                            inspectorStatus = "LOHASMedPod_InspectorStatus_Idle".Translate();
                        }
                        break;
                }
            }
            stringBuilder.AppendInNewLine(inspectorStatus);
            float gridNutrition = Building_LOHASFoodProcessor.NetworkNutrition(this);
            stringBuilder.AppendInNewLine("LOHAS_NetworkNutrition".Translate(gridNutrition.ToString("0.#")));
            return stringBuilder.ToString();
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn myPawn)
        {
            if (myPawn.RaceProps.Humanlike && !ForPrisoners && Medical && !myPawn.Drafted && Faction == Faction.OfPlayer && RestUtility.CanUseBedEver(myPawn, def))
            {
                if (LOHASMedPodHealthAIUtility.HasUsageBlockingHediffs(myPawn, UsageBlockingHediffs))
                {
                    List<Hediff> blockedHediffs = new List<Hediff>();
                    myPawn.health.hediffSet.GetHediffs(ref blockedHediffs);
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_PatientWithHediffNotAllowed".Translate(blockedHediffs.First(h => UsageBlockingHediffs.Contains(h.def)).LabelCap) + ")", null);
                    yield break;
                }
                if (LOHASMedPodHealthAIUtility.HasUsageBlockingTraits(myPawn, UsageBlockingTraits))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_PatientWithTraitNotAllowed".Translate(myPawn.story?.traits.allTraits.First(t => UsageBlockingTraits.Contains(t.def)).LabelCap) + ")", null);
                    yield break;
                }
                if (!LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(myPawn, DisallowedXenotypes))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_RaceNotAllowed".Translate(myPawn.genes?.Xenotype?.label.CapitalizeFirst() ?? myPawn.def.label.CapitalizeFirst()) + ")", null);
                    yield break;
                }
                if (!LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(myPawn, DisallowedRaces))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_RaceNotAllowed".Translate(myPawn.def.label.CapitalizeFirst()) + ")", null);
                    yield break;
                }
                if (!LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(myPawn, this))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "NotInjured".Translate() + ")", null);
                    yield break;
                }
                if (LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(myPawn, this) && !powerComp.PowerOn)
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_Unpowered".Translate() + ")", null);
                    yield break;
                }
                if (LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(myPawn, this) && this.IsForbidden(myPawn))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "ForbiddenLower".Translate() + ")", null);
                    yield break;
                }
                if (LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(myPawn, this) && !LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(myPawn, this))
                {
                    yield return new FloatMenuOption("UseMedicalBed".Translate() + " (" + "LOHASMedPod_FloatMenu_MedicalCareCategoryTooLow".Translate() + ")", null);
                    yield break;
                }
                Action action = delegate
                {
                    if (!ForPrisoners && Medical && myPawn.CanReserveAndReach(this, PathEndMode.ClosestTouch, Danger.Deadly, SleepingSlotsCount, -1, null, ignoreOtherReservations: true))
                    {
                        if (myPawn.CurJobDef == JobDefOf.LayDown && myPawn.CurJob.GetTarget(TargetIndex.A).Thing == this)
                        {
                            myPawn.CurJob.restUntilHealed = true;
                        }
                        else
                        {
                            Job job = JobMaker.MakeJob(JobDefOf.LayDown, this);
                            job.restUntilHealed = true;
                            myPawn.jobs.TryTakeOrderedJob(job);
                        }
                        myPawn.mindState.ResetLastDisturbanceTick();
                    }
                };
                yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption("UseMedicalBed".Translate(), action), myPawn, this, (AnyUnoccupiedSleepingSlot ? "ReservedBy" : "SomeoneElseSleeping").CapitalizeFirst());
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            string medicalToggleStr = "CommandBedSetAsMedicalLabel".Translate();
            string flickablePowerToggleStr = "CommandDesignateTogglePowerLabel".Translate();
            string allowToggleStr = "CommandAllow".Translate();
            string forPrisonersToggleStr = "CommandBedSetForPrisonersLabel".Translate();

            var gizmosToDisableWhileInUse = new string[]
            {
                flickablePowerToggleStr,
                allowToggleStr,
                forPrisonersToggleStr
            };

            foreach (Gizmo g in base.GetGizmos())
            {
                if (g is Command_Toggle act && act.defaultLabel == medicalToggleStr)
                {
                    continue; // 医疗舱恒为医疗床，隐藏切换
                }
                if ((g is Command_Toggle act2 && gizmosToDisableWhileInUse.Contains(act2.defaultLabel)) || g is Command_SetBedOwnerType)
                {
                    if (PatientPawn != null)
                    {
                        g.Disable("LOHASMedPod_CommandGizmoDisabled_MedPodInUse".Translate(def.LabelCap));
                    }
                }
                yield return g;
            }

            if (def.building.bed_humanlike && ForColonists)
            {
                yield return new Command_Toggle
                {
                    defaultLabel = "LOHASMedPod_CommandGizmoAllowGuests_Label".Translate(),
                    defaultDesc = "LOHASMedPod_CommandGizmoAllowGuests_Desc".Translate(this.LabelCap),
                    isActive = () => allowGuests,
                    toggleAction = delegate { allowGuests = !allowGuests; },
                    icon = ContentFinder<Texture2D>.Get("UI/Buttons/LOHAS_AllowGuests", false) ?? BaseContent.WhiteTex,
                    activateSound = SoundDefOf.Tick_Tiny
                };
            }

            var abortCommand = new Command_Action
            {
                defaultLabel = "LOHASMedPod_CommandGizmoAbortTreatment_Label".Translate(),
                defaultDesc = "LOHASMedPod_CommandGizmoAbortTreatment_Desc".Translate(),
                action = delegate
                {
                    if (PatientPawn != null)
                    {
                        DischargePatient(PatientPawn, false);
                        KickDownedPatientOffMedpod();
                        Aborted = true;
                        Reset();
                    }
                },
                icon = ContentFinder<Texture2D>.Get("UI/Buttons/LOHAS_AbortTreatment", false) ?? BaseContent.WhiteTex,
                activateSound = SoundDefOf.Click
            };
            if (PatientPawn == null)
            {
                abortCommand.Disable("LOHASMedPod_CommandGizmoDisabled_MedPodInUse".Translate(def.LabelCap));
            }
            yield return abortCommand;

            var healthCheckCommand = new Command_Action
            {
                defaultLabel = "LOHASMedPod_CommandGizmoHealthCheck_Label".Translate(),
                defaultDesc = "LOHASMedPod_CommandGizmoHealthCheck_Desc".Translate(),
                action = delegate { OpenHealthCheckMenu(); },
                icon = ContentFinder<Texture2D>.Get("UI/Buttons/LOHAS_HealthCheck", false) ?? BaseContent.WhiteTex,
                activateSound = SoundDefOf.Tick_Tiny
            };
            if (PatientPawn != null || checkupPawn != null || !powerComp.PowerOn)
            {
                healthCheckCommand.Disable("LOHASMedPod_CommandGizmoDisabled_CheckupUnavailable".Translate());
            }
            yield return healthCheckCommand;
        }

        // ============ 健康体检（手动触发 + 自动巡检 + 纸质报告数据） ============

        private void OpenHealthCheckMenu()
        {
            if (PatientPawn != null || checkupPawn != null || !powerComp.PowerOn || Map == null)
            {
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned.OrderBy(p => (p.Position - Position).LengthHorizontalSquared))
            {
                if (!IsValidCheckupTarget(p))
                {
                    continue;
                }
                Pawn target = p;
                options.Add(new FloatMenuOption(target.LabelShort, delegate
                {
                    AssignCheckup(target);
                }));
            }
            if (options.Count == 0)
            {
                Messages.Message("LOHASMedPod_Message_CheckupNoTarget".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private bool IsValidPodPawn(Pawn p)
        {
            if (p == null || p.Dead || !p.Spawned || p.Faction != Faction.OfPlayer)
            {
                return false;
            }
            if (!p.RaceProps.IsFlesh || p.RaceProps.IsMechanoid)
            {
                return false;
            }
            if (!RestUtility.CanUseBedEver(p, def))
            {
                return false;
            }
            if (!LOHASMedPodRestUtility.IsValidBedForUserType(this, p))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.IsValidRaceForMedPod(p, DisallowedRaces))
            {
                return false;
            }
            if (!LOHASMedPodHealthAIUtility.IsValidXenotypeForMedPod(p, DisallowedXenotypes))
            {
                return false;
            }
            if (LOHASMedPodHealthAIUtility.HasUsageBlockingHediffs(p, UsageBlockingHediffs))
            {
                return false;
            }
            if (LOHASMedPodHealthAIUtility.HasUsageBlockingTraits(p, UsageBlockingTraits))
            {
                return false;
            }
            return true;
        }

        private bool IsValidCheckupTarget(Pawn p)
        {
            if (!IsValidPodPawn(p) || p.Downed || p.GetPosture().InBed())
            {
                return false;
            }
            if (!p.CanReach(this, PathEndMode.OnCell, Danger.Deadly))
            {
                return false;
            }
            return true;
        }

        private void AssignCheckup(Pawn target)
        {
            if (target == null || !IsValidCheckupTarget(target) || PatientPawn != null || checkupPawn != null || !powerComp.PowerOn)
            {
                Messages.Message("LOHASMedPod_Message_CheckupNoTarget".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            checkupPawn = target;
            checkupAssignedTick = Find.TickManager.TicksGame;
            Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_PatientGoToMedPod, this);
            job.count = 1;
            if (!target.jobs.TryTakeOrderedJob(job))
            {
                checkupPawn = null;
                Messages.Message("LOHASMedPod_Message_CannotSchedule".Translate(target.LabelShort), MessageTypeDefOf.RejectInput, false);
                return;
            }
            target.mindState.ResetLastDisturbanceTick();
        }

        private void CompleteCheckup(Pawn pawn)
        {
            LOHASHealthReport report = LOHASHealthCheckUtility.Scan(pawn, this);
            checkupPawn = null;
            if (report.HasActionable)
            {
                UpsertReport(report);
                Messages.Message("LOHASMedPod_Message_CheckupFindings".Translate(pawn.LabelShort, report.CountActionable()), pawn, MessageTypeDefOf.NeutralEvent, false);
            }
            else
            {
                reports.RemoveAll(r => r == null || r.pawnId == pawn.thingIDNumber);
                Messages.Message("LOHASMedPod_Message_CheckupClean".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
            }
            checkupFinishedPawn = pawn;
            status = LOHASMedPodStatus.Idle;
            if (pawn.CurJobDef == LOHASMedPodDef.LOHAS_PatientGoToMedPod)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
            }
            if (pawn.GetPosture().InBed())
            {
                RestUtility.KickOutOfBed(pawn, this);
            }
            Reset();
        }

        private void UpsertReport(LOHASHealthReport report)
        {
            int idx = reports.FindIndex(r => r != null && r.pawnId == report.pawnId);
            if (idx >= 0)
            {
                reports[idx] = report;
            }
            else
            {
                reports.Add(report);
            }
        }

        private void TickCheckupState()
        {
            int now = Find.TickManager.TicksGame;
            if (checkupPawn != null)
            {
                bool invalid = checkupPawn.Dead || !checkupPawn.Spawned || checkupPawn.Downed
                    || (now - checkupAssignedTick > 120
                        && checkupPawn.CurJobDef != LOHASMedPodDef.LOHAS_PatientGoToMedPod
                        && checkupPawn.CurrentBed() != this);
                if (invalid)
                {
                    checkupPawn = null;
                }
                else
                {
                    return;
                }
            }
            if (powerComp.PowerOn && status == LOHASMedPodStatus.Idle && now >= nextAutoCheckupTick)
            {
                nextAutoCheckupTick = now + AutoCheckupInterval;
                RunAutoCheckup();
            }
        }

        private void RunAutoCheckup()
        {
            if (!Spawned || Map == null)
            {
                return;
            }
            float radiusSq = AutoCheckupRadius * AutoCheckupRadius;
            foreach (Pawn p in Map.mapPawns.AllPawnsSpawned)
            {
                if (!IsValidPodPawn(p))
                {
                    continue;
                }
                if ((p.Position - Position).LengthHorizontalSquared > radiusSq)
                {
                    continue;
                }
                LOHASHealthReport report = LOHASHealthCheckUtility.Scan(p, this);
                LOHASHealthReport existing = reports.FirstOrDefault(r => r != null && r.pawnId == report.pawnId);
                if (report.HasActionable)
                {
                    if (existing != null && existing.signature == report.signature)
                    {
                        existing.scanTick = report.scanTick;
                        existing.pawnName = report.pawnName;
                    }
                    else
                    {
                        UpsertReport(report);
                        Messages.Message("LOHASMedPod_Message_AutoCheckupFindings".Translate(p.LabelShort, LabelShort), p, MessageTypeDefOf.NeutralEvent, false);
                    }
                }
                else if (existing != null)
                {
                    reports.Remove(existing);
                }
            }
        }

        private void SwitchState()
        {
            switch (status)
            {
                case LOHASMedPodStatus.Idle: status = LOHASMedPodStatus.DiagnosisStarted; break;
                case LOHASMedPodStatus.DiagnosisStarted: status = LOHASMedPodStatus.DiagnosisFinished; break;
                case LOHASMedPodStatus.DiagnosisFinished: status = LOHASMedPodStatus.HealingStarted; break;
                case LOHASMedPodStatus.HealingStarted: status = LOHASMedPodStatus.HealingFinished; break;
                case LOHASMedPodStatus.HealingFinished: status = LOHASMedPodStatus.PatientDischarged; break;
                case LOHASMedPodStatus.PatientDischarged: status = LOHASMedPodStatus.Idle; break;
                default: status = LOHASMedPodStatus.Error; break;
            }
        }

        public bool GantryMoving()
        {
            switch (status)
            {
                case LOHASMedPodStatus.DiagnosisStarted:
                case LOHASMedPodStatus.DiagnosisFinished:
                case LOHASMedPodStatus.HealingStarted:
                case LOHASMedPodStatus.HealingFinished:
                    return true;
                default:
                    return false;
            }
        }

        private void DiagnosePatient(Pawn patientPawn)
        {
            patientTreatableHediffs = patientPawn.health.hediffSet.hediffs.OrderBy((Hediff x) => x.Part == null ? 9999 : x.Part.Index).ThenByDescending((Hediff x) => x.Severity).ToList();

            // 忽略已被植入体替代的部位缺失去向
            List<Hediff> artificialPartHediffs = patientTreatableHediffs.FindAll((Hediff x) => x.def.hediffClass.Equals(typeof(Hediff_AddedPart)) || x.def.hediffClass.BaseType == typeof(Hediff_AddedPart));
            List<BodyPartRecord> childPartsToSkip = new List<BodyPartRecord>();
            foreach (Hediff currentArtificialPartHediff in artificialPartHediffs)
            {
                childPartsToSkip.AddRange(GetBodyPartDescendants(currentArtificialPartHediff.Part));
            }
            patientTreatableHediffs.RemoveAll((Hediff x) => childPartsToSkip.Any(p => x.Part == p) && x.def.hediffClass == typeof(Hediff_MissingPart));

            patientTreatableHediffs.RemoveAll((Hediff x) =>
                !AlwaysTreatableHediffs.Contains(x.def) && (NeverTreatableHediffs.Contains(x.def) || (!NonCriticalTreatableHediffs.Contains(x.def) && !x.def.isBad && !x.TendableNow())));

            // 失血立即处理
            patientTreatableHediffs.RemoveAll(x => x.def == HediffDefOf.BloodLoss);
            patientPawn.health.hediffSet.hediffs.RemoveAll(x => x.def == HediffDefOf.BloodLoss);

            foreach (Hediff currentHediff in patientTreatableHediffs)
            {
                float currentSeverity = currentHediff.Severity;
                float currentBodyPartMaxHealth = (currentHediff.Part != null) ? currentHediff.Part.def.hitPoints : 1f;
                float currentNormalizedSeverity = (currentSeverity < 1) ? currentSeverity : currentSeverity / currentBodyPartMaxHealth;
                totalNormalizedSeverities += currentNormalizedSeverity;
                TotalHealingTicks += (int)Math.Ceiling(GetHediffNormalizedSeverity(currentHediff) * PatientBodySizeScaledMaxHealingTicks);
                if (currentHediff.Bleeding)
                {
                    currentHediff.Tended(1, 1);
                }
            }

            patientTraitsToRemove = patientPawn.story?.traits.allTraits.FindAll(x => AlwaysTreatableTraits.Contains(x.def)) ?? new List<Trait>();
        }

        private float GetHediffNormalizedSeverity(Hediff specificHediff = null)
        {
            Hediff currentHediff = (specificHediff == null) ? patientTreatableHediffs.First() : specificHediff;
            float currentHediffSeverity = currentHediff.Severity;
            float currentHediffBodyPartMaxHealth = (currentHediff.Part != null) ? currentHediff.Part.def.hitPoints : 1f;
            float currentHediffNormalizedSeverity = (currentHediffSeverity < 1) ? currentHediffSeverity : currentHediffSeverity / currentHediffBodyPartMaxHealth;
            return currentHediffNormalizedSeverity;
        }

        private List<BodyPartRecord> GetBodyPartDescendants(BodyPartRecord part)
        {
            List<BodyPartRecord> childParts = new List<BodyPartRecord>();
            if (part != null && part.parts.Count > 0)
            {
                foreach (BodyPartRecord currentChildPart in part.parts)
                {
                    childParts.Add(currentChildPart);
                    childParts.AddRange(GetBodyPartDescendants(currentChildPart));
                }
            }
            return childParts;
        }

        public void DischargePatient(Pawn patientPawn, bool finishTreatmentNormally = true)
        {
            if (patientPawn == null) return;

            TrySettleGuestTreatment(patientPawn);

            if (patientPawn.InMentalState)
            {
                patientPawn.MentalState.RecoverFromState();
            }

            string popupMessage = finishTreatmentNormally ? "LOHASMedPod_Message_TreatmentComplete".Translate(patientPawn.LabelCap, patientPawn) : "LOHASMedPod_Message_TreatmentInterrupted".Translate(patientPawn.LabelCap, patientPawn);
            MessageTypeDef popupMessageType = finishTreatmentNormally ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeHealthEvent;
            Messages.Message(popupMessage, patientPawn, popupMessageType, true);

            if (!patientTraitsToRemove.NullOrEmpty() && finishTreatmentNormally)
            {
                patientPawn.story?.traits.allTraits.RemoveAll(x => patientTraitsToRemove.Contains(x));
                string letterLabel = "LOHASMedPod_Letter_TraitRemoved_Label".Translate();
                string letterText = "LOHASMedPod_Letter_TraitRemoved_Desc".Translate(patientPawn.Named("PAWN")) + string.Join("", (from t in patientTraitsToRemove select "\n- " + t.def.degreeDatas.FirstOrDefault().LabelCap).ToArray());
                Find.LetterStack.ReceiveLetter(letterLabel, letterText, LetterDefOf.PositiveEvent, new TargetInfo(patientPawn));
            }

            // 吸血鬼补满血源
            if (ModsConfig.BiotechActive && patientPawn.RaceProps.Humanlike)
            {
                Gene_Hemogen gene_Hemogen = patientPawn.genes?.GetFirstGeneOfType<Gene_Hemogen>();
                if (gene_Hemogen != null)
                {
                    gene_Hemogen.Value = gene_Hemogen.InitialResourceMax;
                }
            }

            patientPawn.Drawer.renderer.SetAllGraphicsDirty();
            patientPawn.Notify_DisabledWorkTypesChanged();
            patientPawn.health.hediffSet.DirtyCache();
            patientPawn.health.CheckForStateChange(null, null);
        }

        private static bool IsGuestVisitor(Pawn pawn)
        {
            return LOHASMedPodRestUtility.IsAllowedExternalGuest(pawn);
        }

        private static bool IsExternalSettleable(Pawn pawn)
        {
            return IsGuestVisitor(pawn) || LOHASMedPodRestUtility.IsAllowedExternalAnimal(pawn);
        }

        private const float GuestAdmitRadius = 30f;

        private void TryAdmitGuestVisitor()
        {
            if (!Spawned || Map == null || !allowGuests || !ForColonists) return;
            if (powerComp == null || !powerComp.PowerOn || Aborted) return;
            if (PatientPawn != null || checkupPawn != null) return;
            IReadOnlyList<Pawn> pawns = Map.mapPawns.AllPawnsSpawned;
            if (pawns == null) return;
            float maxSq = GuestAdmitRadius * GuestAdmitRadius;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed || !p.Spawned || p.Map != Map) continue;
                if (p.Drafted || p.InMentalState || p.CurrentBed() != null) continue;
                if (p.CurJobDef == LOHASMedPodDef.LOHAS_PatientGoToMedPod) continue;
                if (!LOHASMedPodRestUtility.IsAllowedExternalGuest(p)) continue;
                if ((p.DrawPos - DrawPos).sqrMagnitude > maxSq) continue;
                if (!LOHASMedPodRestUtility.IsValidBedForUserType(this, p)) continue;
                if (!LOHASMedPodRestUtility.IsValidMedPodFor(this, p, p, p.GuestStatus)) continue;
                if (p.jobs == null) continue;
                Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_PatientGoToMedPod, this);
                job.count = 1;
                if (p.jobs.TryTakeOrderedJob(job))
                {
                    return;
                }
            }
        }

        /// <summary>访客与商队动物出院结算：按已完成治疗量扣除同电网营养，按消耗营养付银币并按治疗量提升其派系好感。</summary>
        private void TrySettleGuestTreatment(Pawn patient)
        {
            if (!Spawned || Map == null || guestSettlementDone) return;
            if (!IsExternalSettleable(patient)) return;
            if (guestTreatmentSeverity <= 0.0001f) return;
            guestSettlementDone = true;

            CompProperties_LOHASMedPodSettings props = medpodSettings?.Props;
            float nutritionPerSeverity = props != null ? props.guestNutritionPerSeverity : 20f;
            float silverPerNutrition = props != null ? props.guestSilverPerNutrition : 1f;
            float goodwillPerSeverity = props != null ? props.guestGoodwillPerSeverity : 1f;
            int maxGoodwill = props != null ? props.guestMaxGoodwill : 5;

            int goodwill = Mathf.Clamp(Mathf.CeilToInt(guestTreatmentSeverity * goodwillPerSeverity), 1, Mathf.Max(1, maxGoodwill));
            if (patient.Faction != null && patient.Faction != Faction.OfPlayer && goodwill > 0)
            {
                patient.Faction.TryAffectGoodwillWith(Faction.OfPlayer, goodwill, canSendMessage: true, canSendHostilityLetter: true, reason: null);
            }

            bool isAnimal = patient.RaceProps.Animal;
            string noNutritionKey = isAnimal ? "LOHASMedPod_Message_AnimalFeeNoNutrition" : "LOHASMedPod_Message_VisitorFeeNoNutrition";
            string feePaidKey = isAnimal ? "LOHASMedPod_Message_AnimalFeePaid" : "LOHASMedPod_Message_VisitorFeePaid";

            float nutritionWanted = guestTreatmentSeverity * nutritionPerSeverity;
            float available = Building_LOHASFoodProcessor.NetworkNutrition(this);
            float nutritionUsed = Mathf.Min(nutritionWanted, available);
            if (nutritionUsed <= 0.0001f)
            {
                Messages.Message(noNutritionKey.Translate(patient.LabelShort), patient, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            Building_LOHASFoodProcessor.DrawNetworkNutrition(this, nutritionUsed);
            int silverAmount = Mathf.Max(1, Mathf.RoundToInt(nutritionUsed * silverPerNutrition));
            PaySilverToPlayer(silverAmount);
            Messages.Message(feePaidKey.Translate(patient.LabelShort, nutritionUsed.ToString("0.#"), silverAmount), patient, MessageTypeDefOf.PositiveEvent, false);
        }

        private void PaySilverToPlayer(int amount)
        {
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = amount;
            if (GenPlace.TryPlaceThing(silver, Position, Map, ThingPlaceMode.Near))
            {
                return;
            }
            IntVec3 dropCell = DropCellFinder.TradeDropSpot(Map);
            if (GenPlace.TryPlaceThing(silver, dropCell, Map, ThingPlaceMode.Near))
            {
                return;
            }
            GenSpawn.Spawn(silver, dropCell, Map, Rot4.North);
        }

        public void StartWickSustainer()
        {
            SoundInfo info = SoundInfo.InMap(this, MaintenanceType.PerTick);
            wickSustainer = def.building.soundDispense.TrySpawnSustainer(info);
        }

        protected override void Tick()
        {
            base.Tick();

            if (allowGuests && this.IsHashIntervalTick(250))
            {
                TryAdmitGuestVisitor();
            }

            // 状态相关功耗
            if (status == LOHASMedPodStatus.DiagnosisStarted || status == LOHASMedPodStatus.DiagnosisFinished)
            {
                powerComp.PowerOutput = -DiagnosingPowerConsumption;
            }
            else if (status == LOHASMedPodStatus.HealingStarted || status == LOHASMedPodStatus.HealingFinished)
            {
                powerComp.PowerOutput = -HealingPowerConsumption;
            }
            else
            {
                powerComp.PowerOutput = -powerComp.Props.PowerConsumption;
            }

            if (PatientPawn != null)
            {
                if (checkupFinishedPawn == PatientPawn)
                {
                    // 体检结束，等待受检者离开舱体
                }
                else
                {
                    PatientBodySizeScaledMaxDiagnosingTicks = (int)(MaxDiagnosingTicks * PatientPawn.BodySize);
                    PatientBodySizeScaledMaxHealingTicks = (int)(MaxHealingTicks * PatientPawn.BodySize);

                    if (checkupPawn != null && PatientPawn != checkupPawn)
                    {
                        checkupPawn = null;
                    }

                    if (!powerComp.PowerOn)
                    {
                        if (CheckupRequestedFor(PatientPawn))
                        {
                            Pawn abortedCheckupPawn = PatientPawn;
                            checkupPawn = null;
                            checkupFinishedPawn = abortedCheckupPawn;
                            Messages.Message("LOHASMedPod_Message_CheckupInterrupted".Translate(abortedCheckupPawn.LabelShort), abortedCheckupPawn, MessageTypeDefOf.NegativeEvent, false);
                            if (abortedCheckupPawn.CurJobDef == LOHASMedPodDef.LOHAS_PatientGoToMedPod)
                            {
                                abortedCheckupPawn.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
                            }
                            if (abortedCheckupPawn.GetPosture().InBed())
                            {
                                RestUtility.KickOutOfBed(abortedCheckupPawn, this);
                            }
                            Reset();
                        }
                        else
                        {
                            DischargePatient(PatientPawn, false);
                        }
                    }
                    else
                    {
                        // 治疗/扫描期间从同电网膳坊营养池补给
                        if (this.IsHashIntervalTick(250))
                        {
                            LOHASFoodUtility.TryFeedFromGrid(PatientPawn, this);
                        }

                        switch (status)
                        {
                            case LOHASMedPodStatus.Idle:
                                DiagnosingTicks = PatientBodySizeScaledMaxDiagnosingTicks;
                                SwitchState();
                                break;

                            case LOHASMedPodStatus.DiagnosisStarted:
                                DiagnosingTicks--;
                                if (DiagnosingTicks <= 0)
                                {
                                    SwitchState();
                                }
                                break;

                            case LOHASMedPodStatus.DiagnosisFinished:
                                if (CheckupRequestedFor(PatientPawn))
                                {
                                    CompleteCheckup(PatientPawn);
                                    break;
                                }
                                DiagnosePatient(PatientPawn);
                                if (patientTreatableHediffs.NullOrEmpty())
                                {
                                    status = LOHASMedPodStatus.PatientDischarged;
                                }
                                else
                                {
                                    HealingTicks = (int)Math.Ceiling(GetHediffNormalizedSeverity() * PatientBodySizeScaledMaxHealingTicks);
                                    SwitchState();
                                }
                                break;

                            case LOHASMedPodStatus.HealingStarted:
                                HealingTicks--;
                                ProgressHealingTicks++;
                                if (HealingTicks <= 0)
                                {
                                    SwitchState();
                                }
                                break;

                            case LOHASMedPodStatus.HealingFinished:
                                float treatedSeverity = GetHediffNormalizedSeverity(patientTreatableHediffs.First());
                                if (!patientTreatableHediffs.First().def.isBad && !AlwaysTreatableHediffs.Contains(patientTreatableHediffs.First().def) && !NonCriticalTreatableHediffs.Contains(patientTreatableHediffs.First().def))
                                {
                                    patientTreatableHediffs.First().Tended(1, 1);
                                }
                                else
                                {
                                    PatientPawn.health.hediffSet.hediffs.Remove(patientTreatableHediffs.First());
                                }
                                if (IsExternalSettleable(PatientPawn))
                                {
                                    guestTreatmentSeverity += treatedSeverity;
                                }
                                patientTreatableHediffs.RemoveAt(0);
                                if (!patientTreatableHediffs.NullOrEmpty())
                                {
                                    HealingTicks = (int)Math.Ceiling(GetHediffNormalizedSeverity() * PatientBodySizeScaledMaxHealingTicks);
                                    status = LOHASMedPodStatus.HealingStarted;
                                }
                                else
                                {
                                    DischargePatient(PatientPawn);
                                    SwitchState();
                                }
                                break;

                            case LOHASMedPodStatus.PatientDischarged:
                                SwitchState();
                                Reset();
                                break;
                        }
                    }
                }
            }
            else
            {
                checkupFinishedPawn = null;
                Reset();
                Aborted = false;
                TickCheckupState();
            }

            // 蓝光扫描特效驱动（由Comp_LOHASRotatingGlow读取状态）
            if (this.IsHashIntervalTick(2) && !GantryMoving() && wickSustainer != null && !wickSustainer.Ended)
            {
                wickSustainer.End();
                wickSustainer = null;
            }
        }

        public void KickDownedPatientOffMedpod()
        {
            if (PatientPawn != null && PatientPawn.Downed)
            {
                PatientPawn.Position = this.GetFootSlotPos(0);
            }
        }

        public void Reset()
        {
            status = LOHASMedPodStatus.Idle;
            if (!patientTreatableHediffs.NullOrEmpty())
            {
                patientTreatableHediffs.Clear();
            }
            if (!patientTraitsToRemove.NullOrEmpty())
            {
                patientTraitsToRemove.Clear();
            }
            DiagnosingTicks = 0;
            HealingTicks = 0;
            ProgressHealingTicks = 0;
            TotalHealingTicks = 0;
            totalNormalizedSeverities = 0f;
            guestTreatmentSeverity = 0f;
            guestSettlementDone = false;
        }
    }
}
