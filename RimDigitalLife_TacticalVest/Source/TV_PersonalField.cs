using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>跟身力场护盾：不可见的 Ethereal 实体，跟随目标并挂原版弹道拦截器。</summary>
    public class TV_PersonalField : ThingWithComps
    {
        private const float RestScale = 0.50f;
        private const float RestAlpha = 0.65f;

        private static Material restFieldMat;
        private static MaterialPropertyBlock restPropertyBlock;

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
            // 睡觉、卧床或倒地时进入低功耗状态：护盾罩缩小到小人范围并更透明，拦截器继续生效
            if (target != null && TV_GearSlotLayer.IsRestingOrSleeping(target))
            {
                DrawLowPowerField();
                return;
            }
            Comps_PostDraw();
        }

        private void DrawLowPowerField()
        {
            CompProjectileInterceptor comp = GetComp<CompProjectileInterceptor>();
            if (comp == null || comp.Props == null) return;
            if (restFieldMat == null) restFieldMat = MaterialPool.MatFrom("Other/ForceField", ShaderDatabase.MoteGlow);
            if (restPropertyBlock == null) restPropertyBlock = new MaterialPropertyBlock();

            Vector3 drawPos = target != null ? target.DrawPos : base.DrawPos;
            drawPos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float pulse = 0.85f + 0.15f * Mathf.Sin(GenTicks.TicksAbs * 0.08f);
            Color color = comp.Props.color;
            color.a = comp.Props.minAlpha * RestAlpha * pulse;
            restPropertyBlock.SetColor(ShaderPropertyIDs.Color, color);
            float scale = comp.Props.radius * 2f * 1.1601562f * RestScale;
            Matrix4x4 matrix = default(Matrix4x4);
            matrix.SetTRS(drawPos, Quaternion.identity, new Vector3(scale, 1f, scale));
            Graphics.DrawMesh(MeshPool.plane10, matrix, restFieldMat, 0, null, 0, restPropertyBlock);
        }
    }
}
