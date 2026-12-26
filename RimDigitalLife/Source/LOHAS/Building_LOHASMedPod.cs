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

        private List<Hediff> patientTreatableHediffs = new List<Hediff>();

        private static float patientSavedFoodNeed;

        private static List<Trait> patientTraitsToRemove = new List<Trait>();

        private float totalNormalizedSeverities = 0f;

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

            AlwaysTreatableHediffs = treatmentRestrictions.Props.alwaysTreatableHediffs;
            NeverTreatableHediffs = treatmentRestrictions.Props.neverTreatableHediffs;
            NonCriticalTreatableHediffs = treatmentRestrictions.Props.nonCriticalTreatableHediffs;
            UsageBlockingHediffs = treatmentRestrictions.Props.usageBlockingHediffs;
            UsageBlockingTraits = treatmentRestrictions.Props.usageBlockingTraits;
            AlwaysTreatableTraits = treatmentRestrictions.Props.alwaysTreatableTraits;
            DisallowedRaces = treatmentRestrictions.Props.disallowedRaces;
            DisallowedXenotypes = treatmentRestrictions.Props.disallowedXenotypes;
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
                        stringBuilder.AppendInNewLine("ForColonistUse".Translate());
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
                        inspectorStatus = "LOHASMedPod_InspectorStatus_DiagnosisProgress".Translate((int)diagnosingProgress);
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
                        inspectorStatus = "LOHASMedPod_InspectorStatus_Idle".Translate();
                        break;
                }
            }
            stringBuilder.AppendInNewLine(inspectorStatus);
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
                if (LOHASMedPodHealthAIUtility.ShouldSeekMedPodRest(myPawn, this) && !LOHASMedPodHealthAIUtility.HasAllowedMedicalCareCategory(myPawn))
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
                    icon = ContentFinder<Texture2D>.Get("UI/Buttons/LOHAS_AllowGuests", false) ?? ContentFinder<Texture2D>.Get("UI/Buttons/AllowGuests", false),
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
                icon = ContentFinder<Texture2D>.Get("UI/Buttons/AbortTreatment", true),
                activateSound = SoundDefOf.Click
            };
            if (PatientPawn == null)
            {
                abortCommand.Disable("LOHASMedPod_CommandGizmoDisabled_MedPodInUse".Translate(def.LabelCap));
            }
            yield return abortCommand;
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

            if (patientPawn.InMentalState)
            {
                patientPawn.MentalState.RecoverFromState();
            }

            string popupMessage = finishTreatmentNormally ? "LOHASMedPod_Message_TreatmentComplete".Translate(patientPawn.LabelCap, patientPawn) : "LOHASMedPod_Message_TreatmentInterrupted".Translate(patientPawn.LabelCap, patientPawn);
            MessageTypeDef popupMessageType = finishTreatmentNormally ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NegativeHealthEvent;
            Messages.Message(popupMessage, patientPawn, popupMessageType, true);

            if (patientPawn.needs.food != null)
            {
                patientPawn.needs.food.CurLevelPercentage = patientSavedFoodNeed;
            }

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

        public void StartWickSustainer()
        {
            SoundInfo info = SoundInfo.InMap(this, MaintenanceType.PerTick);
            wickSustainer = def.building.soundDispense.TrySpawnSustainer(info);
        }

        protected override void Tick()
        {
            base.Tick();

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
                PatientBodySizeScaledMaxDiagnosingTicks = (int)(MaxDiagnosingTicks * PatientPawn.BodySize);
                PatientBodySizeScaledMaxHealingTicks = (int)(MaxHealingTicks * PatientPawn.BodySize);

                if (!powerComp.PowerOn)
                {
                    DischargePatient(PatientPawn, false);
                }

                switch (status)
                {
                    case LOHASMedPodStatus.Idle:
                        DiagnosingTicks = PatientBodySizeScaledMaxDiagnosingTicks;
                        if (PatientPawn.needs.food != null)
                        {
                            patientSavedFoodNeed = PatientPawn.needs.food.CurLevelPercentage;
                        }
                        SwitchState();
                        break;

                    case LOHASMedPodStatus.DiagnosisStarted:
                        DiagnosingTicks--;
                        if (DiagnosingTicks == 0)
                        {
                            SwitchState();
                        }
                        break;

                    case LOHASMedPodStatus.DiagnosisFinished:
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
                        if (HealingTicks == 0)
                        {
                            SwitchState();
                        }
                        break;

                    case LOHASMedPodStatus.HealingFinished:
                        if (!patientTreatableHediffs.First().def.isBad && !AlwaysTreatableHediffs.Contains(patientTreatableHediffs.First().def) && !NonCriticalTreatableHediffs.Contains(patientTreatableHediffs.First().def))
                        {
                            patientTreatableHediffs.First().Tended(1, 1);
                        }
                        else
                        {
                            PatientPawn.health.hediffSet.hediffs.Remove(patientTreatableHediffs.First());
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

                // 治疗期间冻结饥饿需求
                if (status == LOHASMedPodStatus.DiagnosisStarted || status == LOHASMedPodStatus.DiagnosisFinished || status == LOHASMedPodStatus.HealingStarted || status == LOHASMedPodStatus.HealingFinished)
                {
                    if (PatientPawn.needs.food != null)
                    {
                        PatientPawn.needs.food.CurLevelPercentage = 1f;
                    }
                }
            }
            else
            {
                Reset();
                Aborted = false;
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
        }
    }
}
