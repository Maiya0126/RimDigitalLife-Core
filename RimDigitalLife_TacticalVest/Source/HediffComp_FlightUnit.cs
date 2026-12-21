using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_FlightUnit : HediffCompProperties
    {
        /// <summary>可选落点距离上限。</summary>
        public float range = 12f;

        /// <summary>每次跳跃消耗的耐久。</summary>
        public float durabilityPerJump = 60f;

        /// <summary>两次跳跃之间的最短间隔（tick）。</summary>
        public int cooldownTicks = 90;

        public HediffCompProperties_FlightUnit()
        {
            compClass = typeof(HediffComp_FlightUnit);
        }
    }

    /// <summary>
    /// 悬浮飞行单元：点选地面后借原版跳跃机制（JumpUtility + PawnFlyer）把佩戴者送到落点，
    /// 复用原版跳包的起飞/落地特效与音效，每次跳跃消耗耐久，耐久耗尽则装备损毁。
    /// </summary>
    public class HediffComp_FlightUnit : HediffComp
    {
        private int lastJumpTick = -99999;
        private static VerbProperties cachedVerbProps;

        public HediffCompProperties_FlightUnit Props => (HediffCompProperties_FlightUnit)props;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastJumpTick, "TV_flightLastJumpTick", -99999);
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Map == null) yield break;
            if (pawn.Downed) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;

            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = "TV_Command_FlightJump".Translate();
            cmd.defaultDesc = "TV_Command_FlightJumpDesc".Translate(TacticalVestSettings.FlightRange.ToString("F0"));
            Texture2D icon = ContentFinder<Texture2D>.Get("TV/TV_Equip_FlightUnit", false);
            cmd.icon = icon != null ? icon : TexCommand.Attack;
            cmd.action = delegate { BeginJump(pawn); };
            yield return cmd;
        }

        private void BeginJump(Pawn pawn)
        {
            TargetingParameters tp = new TargetingParameters();
            tp.canTargetLocations = true;
            tp.canTargetPawns = false;
            tp.canTargetBuildings = false;
            tp.canTargetItems = false;
            tp.canTargetFires = false;
            tp.canTargetPlants = false;
            tp.canTargetSelf = false;
            tp.canTargetCorpses = false;

            Map map = pawn.Map;
            float range = TacticalVestSettings.FlightRange;

            Action<LocalTargetInfo> action = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid || !targ.Cell.InBounds(map)) return;
                DoJump(pawn, map, targ.Cell);
            };

            Func<LocalTargetInfo, bool> validator = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid) return false;
                IntVec3 cell = targ.Cell;
                if (!cell.InBounds(map)) return false;
                if (pawn.Position.DistanceTo(cell) > range) return false;
                if (!JumpUtility.ValidJumpTarget(pawn, map, cell)) return false;
                if (!GenSight.LineOfSight(pawn.Position, cell, map)) return false;
                return true;
            };

            Find.Targeter.BeginTargeting(tp, action, null, validator, pawn, null, null, true, null, null);
        }

        private void DoJump(Pawn pawn, Map map, IntVec3 cell)
        {
            int now = Find.TickManager.TicksGame;
            int cooldown = Mathf.Max(0, Mathf.RoundToInt(TacticalVestSettings.FlightCooldownSeconds * 60f));
            if (now - lastJumpTick < cooldown) return;
            if (!JumpUtility.DoJump(pawn, new LocalTargetInfo(cell), null, VerbProps)) return;
            lastJumpTick = now;
            float durabilityCost = TacticalVestSettings.FlightDurabilityCost;
            if (durabilityCost > 0f && parent != null)
            {
                parent.Severity -= durabilityCost;
                if (parent.Severity <= 0f) ConsumeSelf(pawn);
            }
        }

        /// <summary>原版跳包的飞行特效与落地音效（Royalty 提供，缺失时静默降级）。</summary>
        private static VerbProperties VerbProps
        {
            get
            {
                if (cachedVerbProps == null)
                {
                    cachedVerbProps = new VerbProperties();
                    cachedVerbProps.flightEffecterDef = DefDatabase<EffecterDef>.GetNamedSilentFail("JumpFlightEffect");
                    cachedVerbProps.soundLanding = DefDatabase<SoundDef>.GetNamedSilentFail("JumpPackLand");
                    cachedVerbProps.flyWithCarriedThing = true;
                }
                return cachedVerbProps;
            }
        }

        private void ConsumeSelf(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null || parent == null) return;
            List<Hediff> all = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < all.Count; i++)
            {
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(all[i]);
                if (comp == null) continue;
                if (comp.SlotContaining(parent) == null) continue;
                comp.ConsumeEquip(parent);
                return;
            }
        }
    }
}
