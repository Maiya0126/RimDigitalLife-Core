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

        /// <summary>每瓣每次出击可连续射击的次数。</summary>
        public int shotsPerPetal = 6;

        /// <summary>每瓣命中造成的伤害。</summary>
        public float damage = 8f;

        public float armorPenetration = 12f;

        /// <summary>每次发射消耗的耐久。</summary>
        public float durabilityPerVolley = 20f;

        /// <summary>是否读取模组设置滑块；强袭自由超级龙骑兵可设为 false 以使用独立数值。</summary>
        public bool useSettings = true;

        public HediffCompProperties_FunnelLauncher()
        {
            compClass = typeof(HediffComp_FunnelLauncher);
        }
    }

    /// <summary>
    /// 浮游炮发射组件：点选敌对目标后展开三瓣浮游炮飞出去追踪攻击，
    /// 每次齐射消耗耐久，耐久耗尽后损坏停机，可用维修包修复。平时浮游炮以收拢姿态悬浮在佩戴者身旁。
    /// </summary>
    public class HediffComp_FunnelLauncher : HediffComp
    {
        private int lastFireTick = -99999;

        private int autoScanAccum;

        public HediffCompProperties_FunnelLauncher Props => (HediffCompProperties_FunnelLauncher)props;

        private float EffectiveRange => Props.useSettings
            ? TacticalVestSettings.FunnelRange
            : Mathf.Max(1f, Props.range);

        private int EffectiveCooldownTicks => Props.useSettings
            ? Mathf.Max(1, Mathf.RoundToInt(TacticalVestSettings.FunnelCooldownSeconds * 60f))
            : Mathf.Max(1, Props.cooldownTicks);

        private float EffectiveDamage => Props.useSettings
            ? TacticalVestSettings.FunnelDamage
            : Mathf.Max(1f, Props.damage);

        private float EffectiveDurabilityCost => Props.useSettings
            ? TacticalVestSettings.FunnelDurabilityCost
            : Mathf.Max(0f, Props.durabilityPerVolley);

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastFireTick, "TV_funnelLastFireTick", -99999);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Dead || pawn.Downed) return;
            if (pawn.Faction != Faction.OfPlayer) return;
            if (GearRepairUtility.IsBroken(parent)) return;

            autoScanAccum++;
            if (autoScanAccum < 30)
            {
                return;
            }
            autoScanAccum = 0;

            int now = Find.TickManager.TicksGame;
            int cooldown = EffectiveCooldownTicks;
            if (now - lastFireTick < cooldown) return;
            if (HasActiveSwarm(pawn, pawn.Map)) return;

            Pawn target = FindAutoTarget(pawn, EffectiveRange);
            if (target == null) return;
            Fire(pawn, pawn.Map, target, false);
        }

        private static bool HasActiveSwarm(Pawn pawn, Map map)
        {
            if (map == null || map.listerThings == null) return false;
            List<Thing> active = map.listerThings.ThingsOfDef(TVDefOf.TV_FunnelSwarm);
            if (active == null) return false;
            for (int i = 0; i < active.Count; i++)
            {
                TV_FunnelSwarm existing = active[i] as TV_FunnelSwarm;
                if (existing != null && existing.OwnedBy(pawn))
                {
                    return true;
                }
            }
            return false;
        }

        private static Pawn FindAutoTarget(Pawn pawn, float range)
        {
            Map map = pawn.Map;
            if (map == null || map.mapPawns == null) return null;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            if (pawns == null) return null;

            float bestSq = range * range;
            Pawn best = null;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p == pawn || p.Dead || p.Destroyed || !p.Spawned || p.Downed) continue;
                if (p.Faction == null || pawn.Faction == null || !p.Faction.HostileTo(pawn.Faction)) continue;
                float sq = (p.DrawPos - pawn.DrawPos).sqrMagnitude;
                if (sq > bestSq) continue;
                if (!GenSight.LineOfSight(pawn.Position, p.Position, map, true)) continue;
                bestSq = sq;
                best = p;
            }
            return best;
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Map == null) yield break;
            if (pawn.Downed || pawn.Dead) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;

            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = "TV_Command_FireFunnels".Translate();
            int shots = Props.shotsPerPetal > 0 ? Props.shotsPerPetal : 6;
            cmd.defaultDesc = "TV_Command_FireFunnelsDesc".Translate(
                EffectiveRange.ToString("F0"),
                Props.petalCount.ToString(),
                shots.ToString(),
                EffectiveDurabilityCost.ToString("F0"));
            ThingDef itemDef = TVGearRegistry.ItemFor(parent.def);
            Texture2D icon = itemDef != null && itemDef.uiIcon != null
                ? itemDef.uiIcon
                : ContentFinder<Texture2D>.Get("TV/TV_Equip_RailPistol", false);
            cmd.icon = icon != null ? icon : TexCommand.Attack;
            cmd.action = delegate { BeginTarget(pawn); };
            if (GearRepairUtility.IsBroken(parent)) cmd.Disable("TV_GearBrokenHint".Translate());
            yield return cmd;
        }

        private void BeginTarget(Pawn pawn)
        {
            TargetingParameters tp = new TargetingParameters();
            tp.canTargetLocations = false;
            tp.canTargetPawns = true;
            tp.canTargetBuildings = true;
            tp.canTargetItems = false;
            tp.canTargetFires = false;
            tp.canTargetPlants = true;
            tp.canTargetSelf = false;
            tp.canTargetCorpses = false;

            Map map = pawn.Map;
            float range = EffectiveRange;

            Action<LocalTargetInfo> action = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid) return;
                Fire(pawn, map, targ.Thing);
            };

            Func<LocalTargetInfo, bool> validator = delegate (LocalTargetInfo targ)
            {
                Thing target = targ.Thing;
                if (target == null || target == pawn || !target.Spawned || target.Destroyed) return false;
                if (target.Map != map) return false;
                if (pawn.Position.DistanceTo(target.Position) > range) return false;
                return true;
            };

            Find.Targeter.BeginTargeting(tp, action, null, validator, pawn, null, null, true, null, null);
        }

        private void Fire(Pawn pawn, Map map, Thing target, bool notify = true)
        {
            if (pawn == null || map == null || target == null) return;
            if (GearRepairUtility.IsBroken(parent))
            {
                if (notify) Messages.Message("TV_GearBrokenHint".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            int now = Find.TickManager.TicksGame;
            int cooldown = EffectiveCooldownTicks;
            if (now - lastFireTick < cooldown)
            {
                if (notify)
                {
                    int remain = Mathf.Max(1, cooldown - (now - lastFireTick));
                    Messages.Message("TV_FunnelOnCooldown".Translate((remain / 60f).ToString("F1")), MessageTypeDefOf.RejectInput, false);
                }
                return;
            }

            if (HasActiveSwarm(pawn, map))
            {
                if (notify)
                {
                    Messages.Message("TV_FunnelStillActive".Translate(), MessageTypeDefOf.RejectInput, false);
                }
                return;
            }

            TV_FunnelSwarm swarm = ThingMaker.MakeThing(TVDefOf.TV_FunnelSwarm, null) as TV_FunnelSwarm;
            if (swarm == null) return;
            GenSpawn.Spawn(swarm, pawn.PositionHeld, map, WipeMode.Vanish);
            int petals = Props.petalCount > 0 ? Props.petalCount : 3;
            int shots = Props.shotsPerPetal > 0 ? Props.shotsPerPetal : 6;
            float damage = EffectiveDamage;
            float armorPen = Props.armorPenetration > 0f ? Props.armorPenetration : 12f;
            swarm.Launch(pawn, target, damage, armorPen, petals, shots);

            lastFireTick = now;
            float durabilityCost = EffectiveDurabilityCost;
            if (durabilityCost > 0f && parent != null)
            {
                parent.Severity -= durabilityCost;
                if (parent.Severity <= GearRepairUtility.BrokenSeverity)
                {
                    parent.Severity = GearRepairUtility.BrokenSeverity;
                    GearRepairUtility.ReturnBrokenGear(pawn, parent);
                }
            }
        }
    }
}
