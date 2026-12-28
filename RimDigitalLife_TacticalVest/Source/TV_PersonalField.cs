using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>跟身力场护盾：不可见的 Ethereal 实体，跟随目标并挂原版弹道拦截器。</summary>
    public class TV_PersonalField : ThingWithComps
    {
        private Pawn target;

        public Pawn Target => target;

        public void SetTarget(Pawn pawn)
        {
            target = pawn;
        }

        public override Vector3 DrawPos => target != null ? target.DrawPos : base.DrawPos;

        protected override void Tick()
        {
            base.Tick();
            if (target == null || !target.Spawned || target.Dead || target.Map != Map
                || target.health == null || target.health.hediffSet == null
                || target.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_FieldProjector) == null)
            {
                Destroy();
                return;
            }
            if (Position != target.Position) Position = target.Position;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref target, "target");
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            // 睡觉、卧床或倒地时收起护盾罩子，但拦截器继续生效
            if (target != null && TV_GearSlotLayer.IsRestingOrSleeping(target)) return;
            Comps_PostDraw();
        }
    }
}
