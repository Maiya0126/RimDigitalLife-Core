using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_TVMobileJoy : HediffCompProperties
    {
        public float joyPerCheck = 0.02f;
        public int checkIntervalTicks = 250;

        public HediffCompProperties_TVMobileJoy()
        {
            compClass = typeof(HediffComp_TVMobileJoy);
        }
    }

    /// <summary>
    /// 掌机入槽：清醒且站立时持续缓慢提升娱乐值，移动中也能生效（边走边玩）。
    /// </summary>
    public class HediffComp_TVMobileJoy : HediffComp
    {
        private int accum;

        public HediffCompProperties_TVMobileJoy Props => (HediffCompProperties_TVMobileJoy)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null) return;

            int interval = Props != null && Props.checkIntervalTicks > 0 ? Props.checkIntervalTicks : 250;
            accum++;
            if (accum < interval) return;
            accum = 0;

            if (pawn.Dead || pawn.Downed || pawn.CarriedBy != null) return;
            if (pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep) return;
            if (PawnUtility.GetPosture(pawn) != PawnPosture.Standing) return;

            Need_Joy joy = pawn.needs != null ? pawn.needs.joy : null;
            if (joy == null) return;
            float amount = (Props != null ? Props.joyPerCheck : 0.02f) * TacticalVestSettings.AuxEffectMultiplier;
            if (amount > 0f) joy.GainJoy(amount, JoyKindDefOf.Social);
        }
    }
}
