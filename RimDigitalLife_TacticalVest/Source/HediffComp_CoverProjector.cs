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

        public HediffCompProperties_CoverProjector()
        {
            compClass = typeof(HediffComp_CoverProjector);
        }
    }

    /// <summary>掩体投射器：点选地面后在落点生成一座临时掩体，随后消耗本件装备。</summary>
    public class HediffComp_CoverProjector : HediffComp
    {
        public HediffCompProperties_CoverProjector Props => (HediffCompProperties_CoverProjector)props;

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || pawn.Map == null) yield break;
            if (pawn.Faction != Faction.OfPlayer) yield break;
            if (Props == null || Props.coverDef == null) yield break;

            Command_Action cmd = new Command_Action();
            cmd.defaultLabel = "TV_Command_DeployCover".Translate();
            cmd.defaultDesc = "TV_Command_DeployCoverDesc".Translate();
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
            float range = Props.range > 0f ? Props.range : 8f;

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
            GenSpawn.Spawn(Props.coverDef, cell, map, WipeMode.Vanish);

            Vector3 start = pawn.DrawPos;
            Vector3 end = cell.ToVector3Shifted();
            for (int i = 0; i < 10; i++)
            {
                float t = i / 10f;
                Vector3 pos = Vector3.Lerp(start, end, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * 1.2f;
                FleckMaker.ThrowDustPuff(pos, map, 0.9f);
            }
            FleckMaker.ThrowDustPuffThick(end, map, 2.2f, new Color(0.60f, 0.66f, 0.74f));
            SoundDefOf.Building_Complete.PlayOneShot(new TargetInfo(cell, map));

            ConsumeSelf(pawn);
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
