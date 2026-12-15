using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_TVSuppression : HediffCompProperties
    {
        public int checkIntervalTicks = 2500;
        public float resistancePerCheck = 0.02f;
        public float willPerCheck = 0.02f;

        public HediffCompProperties_TVSuppression()
        {
            compClass = typeof(HediffComp_TVSuppression);
        }
    }

    /// <summary>压制：周期性降低囚犯的招募抵抗与奴隶的反抗意志。</summary>
    public class HediffComp_TVSuppression : HediffComp
    {
        private int accum;

        public HediffCompProperties_TVSuppression Props => (HediffCompProperties_TVSuppression)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            int interval = Props != null && Props.checkIntervalTicks > 0 ? Props.checkIntervalTicks : 2500;
            accum++;
            if (accum < interval) return;
            accum = 0;

            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || pawn.guest == null) return;

            if (pawn.guest.IsPrisoner && pawn.guest.resistance > 0f)
            {
                pawn.guest.resistance = Mathf.Max(0f, pawn.guest.resistance - Props.resistancePerCheck);
            }
            if (pawn.guest.IsSlave && pawn.guest.will > 0f)
            {
                pawn.guest.will = Mathf.Max(0f, pawn.guest.will - Props.willPerCheck);
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                Pawn pawn = parent != null ? parent.pawn : null;
                if (pawn == null || pawn.guest == null) return null;
                if (pawn.guest.IsPrisoner)
                {
                    return "TV_Tip_Resistance".Translate(pawn.guest.resistance.ToString("F2"));
                }
                if (pawn.guest.IsSlave)
                {
                    return "TV_Tip_Will".Translate(pawn.guest.will.ToString("F2"));
                }
                return null;
            }
        }
    }
}
