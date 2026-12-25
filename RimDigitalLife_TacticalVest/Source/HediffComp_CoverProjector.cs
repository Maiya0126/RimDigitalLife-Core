using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_CoverProjector : HediffCompProperties
    {
        public ThingDef coverDef;
        public float range = 8f;
        public int maxCharges = 4;

        public HediffCompProperties_CoverProjector()
        {
            compClass = typeof(HediffComp_CoverProjector);
        }
    }

    /// <summary>掩体投射器：点选地面后在落点生成一座临时掩体，箱内可储存多次投射，耗尽后装备损毁。</summary>
    public class HediffComp_CoverProjector : HediffComp
    {
        private int remainingCharges = -1;

        public HediffCompProperties_CoverProjector Props => (HediffCompProperties_CoverProjector)props;

        private int MaxCharges
        {
            get { return Props != null && Props.maxCharges > 0 ? Props.maxCharges : 4; }
        }

        private int RemainingCharges
        {
            get
            {
                if (remainingCharges < 0) remainingCharges = MaxCharges;
                return remainingCharges;
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref remainingCharges, "TV_coverProjectorCharges", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (remainingCharges < 0) remainingCharges = MaxCharges;
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || pawn.Map == null) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;
            if (Props == null || Props.coverDef == null) yield break;

            int remaining = RemainingCharges;
            int max = MaxCharges;
            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = "TV_Command_DeployCoverLabel".Translate(remaining.ToString(), max.ToString());
            cmd.defaultDesc = "TV_Command_DeployCoverDesc".Translate(remaining.ToString(), max.ToString());
            Texture2D icon = ContentFinder<Texture2D>.Get("TV/TV_Equip_CoverProjector", false);
            cmd.icon = icon != null ? icon : TexCommand.Attack;
            cmd.action = delegate { BeginDeploy(pawn); };
            yield return cmd;
        }

        private void BeginDeploy(Pawn pawn)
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
            float range = (Props.range > 0f ? Props.range : 8f) * TVMobilityUtility.RangeFactor(pawn);

            Action<LocalTargetInfo> action = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid || !targ.Cell.InBounds(map)) return;
                Deploy(pawn, map, targ.Cell);
            };

            Func<LocalTargetInfo, bool> validator = delegate (LocalTargetInfo targ)
            {
                if (!targ.IsValid) return false;
                IntVec3 cell = targ.Cell;
                if (!cell.InBounds(map)) return false;
                if (cell.Fogged(map)) return false;
                if (pawn.Position.DistanceTo(cell) > range) return false;
                if (cell.GetEdifice(map) != null) return false;
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null) return false;
                if (!terrain.affordances.Contains(TerrainAffordanceDefOf.Light)) return false;
                return true;
            };

            Find.Targeter.BeginTargeting(tp, action, null, validator, pawn, null, null, true, null, null);
        }

        private void Deploy(Pawn pawn, Map map, IntVec3 cell)
        {
            if (RemainingCharges <= 0) return;
            // 生成飞行投影舱，由它从背后掩体箱飞向落点，落地后自己生成掩体
            TV_FlyingDeployer pod = GenSpawn.Spawn(TVDefOf.TV_FlyingDeployerPod, cell, map, WipeMode.Vanish) as TV_FlyingDeployer;
            if (pod != null)
            {
                pod.LaunchToCell(cell, TV_GearSlotLayer.GetCoverBoxPos(pawn), Props.coverDef, 40);
            }
            remainingCharges = RemainingCharges - 1;
            if (remainingCharges <= 0) ConsumeSelf(pawn);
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
