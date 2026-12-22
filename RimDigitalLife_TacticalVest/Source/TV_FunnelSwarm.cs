using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 浮游炮齐射编队：展开为多瓣从佩戴者身边飞出，追踪目标目标连续脉冲命中，打完后自行消散。
    /// 纯表现与伤害结算实体，不参与寻路。
    /// </summary>
    public class TV_FunnelSwarm : ThingWithComps
    {
        private const int FlightTicks = 30;
        private const int PulseInterval = 8;

        private Pawn owner;
        private Thing target;
        private Vector3 originPos;
        private float damage = 12f;
        private float armorPenetration = 12f;
        private int petals = 3;
        private int pulsesFired;
        private int ticksElapsed;
        private bool launched;

        public void Launch(Pawn shooter, Thing victim, float dmg, float armorPen, int petalCount)
        {
            owner = shooter;
            target = victim;
            originPos = shooter != null ? shooter.DrawPos : base.DrawPos;
            damage = dmg;
            armorPenetration = armorPen;
            petals = petalCount > 0 ? petalCount : 3;
            pulsesFired = 0;
            ticksElapsed = 0;
            launched = true;
        }

        private Vector3 TargetPos
        {
            get
            {
                if (target != null && target.Spawned) return target.DrawPos + new Vector3(0f, 0.3f, 0f);
                return base.DrawPos;
            }
        }

        private bool TargetValid
        {
            get { return target != null && target.Spawned && !target.Destroyed && Map != null && target.Map == Map; }
        }

        public override Vector3 DrawPos
        {
            get
            {
                if (!launched) return base.DrawPos;
                if (ticksElapsed < FlightTicks)
                {
                    float t = Mathf.Clamp01((float)ticksElapsed / FlightTicks);
                    Vector3 pos = Vector3.Lerp(originPos, TargetPos, t);
                    pos.y = base.DrawPos.y + 0.35f + Mathf.Sin(t * Mathf.PI) * 0.5f;
                    return pos;
                }
                // 命中阶段在目标周围小幅环绕
                float orbit = ticksElapsed / 18f * Mathf.PI * 2f;
                return TargetPos + new Vector3(Mathf.Cos(orbit) * 0.22f, 0.12f + Mathf.Sin(orbit * 1.7f) * 0.08f, Mathf.Sin(orbit) * 0.16f);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!launched || !Spawned) return;
            ticksElapsed++;
            if (ticksElapsed < FlightTicks) return;

            int attackTick = ticksElapsed - FlightTicks;
            if (pulsesFired >= petals || !TargetValid)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }
            if (attackTick % PulseInterval != 0) return;

            pulsesFired++;
            Thing hitTarget = target;
            if (hitTarget != null)
            {
                DamageInfo info = new DamageInfo(
                    DamageDefOf.Bullet,
                    damage,
                    armorPenetration,
                    -1f,
                    owner,
                    null,
                    null,
                    DamageInfo.SourceCategory.ThingOrUnknown,
                    hitTarget);
                hitTarget.TakeDamage(info);
            }
            if (pulsesFired >= petals)
            {
                Destroy(DestroyMode.Vanish);
            }
        }

        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            if (phase != DrawPhase.Draw) return;
            if (!launched)
            {
                base.DynamicDrawPhaseAt(phase, drawLoc, flip);
                return;
            }
            Graphic graphic = def.graphic;
            if (graphic == null)
            {
                base.DynamicDrawPhaseAt(phase, drawLoc, flip);
                return;
            }
            float spread = 0.16f;
            float tick = ticksElapsed;
            for (int i = 0; i < petals; i++)
            {
                float angle = (float)i / petals * Mathf.PI * 2f + tick * 0.12f;
                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * spread,
                    Mathf.Sin(angle * 1.3f) * 0.10f,
                    Mathf.Sin(angle) * spread * 0.5f);
                graphic.DrawFromDef(drawLoc + offset, Rot4.North, def, 0f);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref owner, "owner");
            Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref originPos, "originPos");
            Scribe_Values.Look(ref damage, "damage", 12f);
            Scribe_Values.Look(ref armorPenetration, "armorPenetration", 12f);
            Scribe_Values.Look(ref petals, "petals", 3);
            Scribe_Values.Look(ref pulsesFired, "pulsesFired");
            Scribe_Values.Look(ref ticksElapsed, "ticksElapsed");
            Scribe_Values.Look(ref launched, "launched");
        }
    }
}
