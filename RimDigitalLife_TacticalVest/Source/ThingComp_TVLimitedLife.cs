using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class ThingCompProperties_TVLimitedLife : CompProperties
    {
        public int despawnAfterTicks = 2400;
        public bool playDespawnEffect = true;

        public ThingCompProperties_TVLimitedLife()
        {
            compClass = typeof(ThingComp_TVLimitedLife);
        }
    }

    /// <summary>限时存在：到点后自行消散。用于掩体投射器生成的临时掩体。</summary>
    public class ThingComp_TVLimitedLife : ThingComp
    {
        private int elapsed;

        public ThingCompProperties_TVLimitedLife Props => (ThingCompProperties_TVLimitedLife)props;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref elapsed, "TV_lifeElapsed", 0);
        }

        /// <summary>头顶倒计时：在物体上方绘制剩余秒数。</summary>
        public override void DrawGUIOverlay()
        {
            if (parent == null || parent.Map == null) return;
            int limit = Props != null && Props.despawnAfterTicks > 0 ? Props.despawnAfterTicks : 2400;
            int remain = limit - elapsed;
            if (remain <= 0) return;
            int seconds = Mathf.CeilToInt(remain / 60f);
            GenMapUI.DrawThingLabel(parent, "TV_CoverCountdown".Translate(seconds), new Color(0.78f, 0.92f, 1f));
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null || parent.Destroyed) return;
            int limit = Props != null && Props.despawnAfterTicks > 0 ? Props.despawnAfterTicks : 2400;
            elapsed++;
            if (elapsed < limit) return;
            if (Props != null && Props.playDespawnEffect && parent.Map != null)
            {
                FleckMaker.ThrowDustPuffThick(parent.DrawPos, parent.Map, 2f, new Color(0.62f, 0.66f, 0.72f));
            }
            parent.Destroy(DestroyMode.Vanish);
        }
    }
}
