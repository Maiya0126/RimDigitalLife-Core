using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_ArmWeapon : HediffCompProperties
    {
        public DamageDef damageDef;
        public float damage = 18f;
        public float armorPenetration = 30f;
        public int cooldownTicks = 90;
        public float range = 3.5f;
        public bool isBlade = true;

        public HediffCompProperties_ArmWeapon()
        {
            compClass = typeof(HediffComp_ArmWeapon);
        }
    }

    /// <summary>
    /// 悬浮战斗臂自动攻击：定期锁定附近敌对目标并造成伤害。
    /// 斩击臂造成切割伤害，电磁臂造成钝击伤害并附带眩晕与机械族EMP。
    /// </summary>
    public class HediffComp_ArmWeapon : HediffComp
    {
        public const int SwingDuration = 28;

        public int cooldownTicks;
        public int swingTicks;
        public Vector3 swingTarget;
        private int scanAccum;

        public HediffCompProperties_ArmWeapon Props => (HediffCompProperties_ArmWeapon)props;

        public bool Swinging => swingTicks > 0;

        public float SwingProgress
        {
            get { return 1f - Mathf.Clamp01((float)swingTicks / SwingDuration); }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (swingTicks > 0) swingTicks--;
            if (cooldownTicks > 0) cooldownTicks--;

            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed) return;
            if (Props == null || cooldownTicks > 0 || swingTicks > 0) return;

            scanAccum++;
            if (scanAccum < 15) return;
            scanAccum = 0;

            Pawn target = FindTarget(pawn);
            if (target == null) return;
            Strike(pawn, target);
        }

        private Pawn FindTarget(Pawn pawn)
        {
            Map map = pawn.Map;
            if (map == null) return null;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            if (pawns == null) return null;

            float range = Mathf.Max(0.5f, Props.range);
            float bestSq = range * range;
            Pawn best = null;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p == pawn || p.Dead || p.Destroyed || !p.Spawned) continue;
                if (p.Faction == null || pawn.Faction == null || !p.Faction.HostileTo(pawn.Faction)) continue;
                float sq = (p.DrawPos - pawn.DrawPos).sqrMagnitude;
                if (sq > bestSq) continue;
                if (!GenSight.LineOfSight(pawn.Position, p.Position, map, true)) continue;
                bestSq = sq;
                best = p;
            }
            return best;
        }

        private void Strike(Pawn pawn, Pawn target)
        {
            swingTarget = target.DrawPos;
            swingTicks = SwingDuration;
            cooldownTicks = Mathf.Max(10, Props.cooldownTicks);

            DamageDef def = Props.damageDef != null ? Props.damageDef : (Props.isBlade ? DamageDefOf.Cut : DamageDefOf.Blunt);
            DamageInfo info = new DamageInfo(
                def,
                Props.damage,
                Props.armorPenetration,
                -1f,
                pawn,
                null,
                null,
                DamageInfo.SourceCategory.ThingOrUnknown,
                target);
            target.TakeDamage(info);

            if (!Props.isBlade && target != null && !target.Dead)
            {
                TVEMPAttack.ApplyStunAndEmp(pawn, target);
            }
        }
    }
}
