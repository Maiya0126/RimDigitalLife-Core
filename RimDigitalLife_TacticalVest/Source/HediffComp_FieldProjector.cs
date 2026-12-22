using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_FieldProjector : HediffCompProperties
    {
        public ThingDef shieldDef;

        public HediffCompProperties_FieldProjector()
        {
            compClass = typeof(HediffComp_FieldProjector);
        }
    }

    /// <summary>穿戴态力场投射器：在佩戴者所在格维持一个跟身能量护盾实体。</summary>
    public class HediffComp_FieldProjector : HediffComp
    {
        public HediffCompProperties_FieldProjector Props => (HediffCompProperties_FieldProjector)props;

        private TV_PersonalField shield;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Map == null) return;
            if (shield != null && !shield.Destroyed && shield.Spawned && shield.Map == pawn.Map) return;

            ThingDef def = Props != null && Props.shieldDef != null ? Props.shieldDef : TVDefOf.TV_PersonalField;
            if (def == null) return;
            shield = GenSpawn.Spawn(def, pawn.Position, pawn.Map, WipeMode.Vanish) as TV_PersonalField;
            if (shield == null) return;
            if (shield.Faction != Faction.OfPlayer) shield.SetFaction(Faction.OfPlayer);
            shield.SetTarget(pawn);
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            if (shield != null && !shield.Destroyed) shield.Destroy();
            shield = null;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref shield, "shield");
        }
    }
}
