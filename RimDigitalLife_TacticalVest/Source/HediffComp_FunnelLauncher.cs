using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_FunnelLauncher : HediffCompProperties
    {
        /// <summary>可选目标的最大距离。</summary>
        public float range = 18f;

        /// <summary>两次发射之间的最短间隔（tick）。</summary>
        public int cooldownTicks = 240;

        /// <summary>一次展开投放的浮游炮瓣数。</summary>
        public int petalCount = 3;

        /// <summary>每瓣命中造成的伤害。</summary>
        public float damage = 12f;

        public float armorPenetration = 12f;

        /// <summary>每次发射消耗的耐久。</summary>
        public float durabilityPerVolley = 20f;

        public HediffCompProperties_FunnelLauncher()
        {
            compClass = typeof(HediffComp_FunnelLauncher);
        }
    }

    /// <summary>
    /// 浮游炮发射组件：点选敌对目标后展开三瓣浮游炮飞出去追踪攻击，
    /// 每次齐射消耗耐久，耐久耗尽则装备损毁。平时浮游炮以收拢姿态悬浮在佩戴者身旁。
    /// </summary>
    public class HediffComp_FunnelLauncher : HediffComp
    {
        private int lastFireTick = -99999;

        public HediffCompProperties_FunnelLauncher Props => (HediffCompProperties_FunnelLauncher)props;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastFireTick, "TV_funnelLastFireTick", -99999);
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Map == null) yield break;
            if (pawn.Downed || pawn.Dead) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;

            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = "TV_Command_FireFunnels".Translate();
            cmd.defaultDesc = "TV_Command_FireFunnelsDesc".Translate(
                TacticalVestSettings.FunnelRange.ToString("F0"), Props.petalCount.ToString());
            Texture2D icon = ContentFinder<Texture2D>.Get("TV/TV_Equip_RailPistol", false);
            cmd.icon = icon != null ? icon : TexCommand.Attack;
            cmd.action = delegate { BeginTarget(pawn); };
            yield return cmd;
        }

        private void BeginTarget(Pawn pawn)
        {
            TargetingParameters tp = new TargetingParameters();
            tp.canTargetLocations = false;
            tp.canTargetPawns = true;
            tp.canTargetBuildings = false;
            tp.canTargetItems = false;
            tp.canTargetFires = false;
            tp.canTargetPlants = false;
            tp.canTargetSelf = false;
            tp.canTargetCorpses = false;

            Map map = pawn.Map;
            float range = TacticalVestSettings.FunnelRange;

            Action<LocalTargetInfo> action = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid) return;
                Fire(pawn, map, targ.Pawn);
            };

            Func<LocalTargetInfo, bool> validator = delegate (LocalTargetInfo targ)
            {
                Pawn target = targ.Pawn;
                if (target == null || !target.Spawned || target.Dead) return false;
                if (target.Map != map) return false;
                if (!target.HostileTo(pawn)) return false;
                if (pawn.Position.DistanceTo(target.Position) > range) return false;
                return true;
            };

            Find.Targeter.BeginTargeting(tp, action, null, validator, pawn, null, null, true, null, null);
        }

        private void Fire(Pawn pawn, Map map, Pawn target)
        {
            if (pawn == null || map == null || target == null) return;
            int now = Find.TickManager.TicksGame;
            int cooldown = Mathf.Max(1, Mathf.RoundToInt(TacticalVestSettings.FunnelCooldownSeconds * 60f));
            if (now - lastFireTick < cooldown)
            {
                int remain = Mathf.Max(1, cooldown - (now - lastFireTick));
                Messages.Message("TV_FunnelOnCooldown".Translate((remain / 60f).ToString("F1")), MessageTypeDefOf.RejectInput, false);
                return;
            }

            TV_FunnelSwarm swarm = ThingMaker.MakeThing(TVDefOf.TV_FunnelSwarm, null) as TV_FunnelSwarm;
            if (swarm == null) return;
            GenSpawn.Spawn(swarm, pawn.PositionHeld, map, WipeMode.Vanish);
            int petals = Props.petalCount > 0 ? Props.petalCount : 3;
            float damage = TacticalVestSettings.FunnelDamage;
            float armorPen = Props.armorPenetration > 0f ? Props.armorPenetration : 12f;
            swarm.Launch(pawn, target, damage, armorPen, petals);

            lastFireTick = now;
            float durabilityCost = TacticalVestSettings.FunnelDurabilityCost;
            if (durabilityCost > 0f && parent != null)
            {
                parent.Severity -= durabilityCost;
                if (parent.Severity <= 0f) ConsumeSelf(pawn);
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
