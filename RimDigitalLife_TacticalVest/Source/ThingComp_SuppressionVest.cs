using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class ThingCompProperties_SuppressionVest : CompProperties
    {
        public HediffDef hediffDef;

        public ThingCompProperties_SuppressionVest()
        {
            compClass = typeof(ThingComp_SuppressionVest);
        }
    }

    /// <summary>抑制背心：穿在身上时自动挂上压制 Hediff，脱下移除。纯管控服，不带悬浮槽位。</summary>
    public class ThingComp_SuppressionVest : ThingComp
    {
        private int checkAccum;

        public ThingCompProperties_SuppressionVest Props => (ThingCompProperties_SuppressionVest)props;

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            EnsureHediff(pawn);
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            RemoveHediff(pawn);
        }

        public override void CompTick()
        {
            base.CompTick();
            checkAccum++;
            if (checkAccum < 250) return;
            checkAccum = 0;
            Pawn pawn = WornPawn;
            if (pawn == null) return;
            EnsureHediff(pawn);
        }

        private Pawn WornPawn
        {
            get
            {
                Pawn_ApparelTracker tracker = parent != null ? parent.ParentHolder as Pawn_ApparelTracker : null;
                return tracker != null ? tracker.pawn : null;
            }
        }

        private void EnsureHediff(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            HediffDef def = Props != null ? Props.hediffDef : null;
            if (def == null) return;
            if (pawn.health.hediffSet.GetFirstHediffOfDef(def, false) != null) return;
            Hediff hediff = HediffMaker.MakeHediff(def, pawn, null);
            hediff.Severity = 1f;
            pawn.health.AddHediff(hediff, null, null, null);
        }

        private void RemoveHediff(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            HediffDef def = Props != null ? Props.hediffDef : null;
            if (def == null) return;
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(def, false);
            if (hediff != null) pawn.health.RemoveHediff(hediff);
        }
    }
}
