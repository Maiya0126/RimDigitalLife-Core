using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 掩体投射器掷出的飞行投影舱：从佩戴者飞向落点，落地后在落点生成数码掩体。
    /// 只负责飞行绘制与落地生成，不参与战斗判定。
    /// </summary>
    public class TV_FlyingDeployer : ThingWithComps
    {
        private const float ArcHeight = 1.4f;

        private IntVec3 targetCell;
        private ThingDef payloadDef;
        private Vector3 origin;
        private int ticksToLand = 40;
        private int ticksElapsed;
        private bool launched;

        /// <summary>刚生成后调用：设定落点、起飞位置、落地生成的物品与飞行时长。</summary>
        public void Launch(IntVec3 target, Vector3 startPos, ThingDef payload, int ticks)
        {
            targetCell = target;
            origin = startPos;
            payloadDef = payload;
            ticksToLand = ticks > 0 ? ticks : 40;
            ticksElapsed = 0;
            launched = true;
        }

        public override Vector3 DrawPos
        {
            get
            {
                if (!launched || ticksToLand <= 0)
                {
                    return base.DrawPos;
                }
                float t = Mathf.Clamp01((float)ticksElapsed / ticksToLand);
                Vector3 pos = Vector3.Lerp(origin, targetCell.ToVector3Shifted(), t);
                pos.y = def.Altitude;
                pos.z += Mathf.Sin(t * Mathf.PI) * ArcHeight;
                return pos;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (!launched || !Spawned)
            {
                return;
            }
            ticksElapsed++;
            if (ticksElapsed >= ticksToLand)
            {
                Land();
            }
        }

        private void Land()
        {
            Map map = Map;
            if (map == null || payloadDef == null || !targetCell.InBounds(map))
            {
                Destroy();
                return;
            }
            GenSpawn.Spawn(payloadDef, targetCell, map, WipeMode.Vanish);
            FleckMaker.ThrowDustPuffThick(targetCell.ToVector3Shifted(), map, 2.2f, new Color(0.60f, 0.66f, 0.74f));
            SoundDefOf.Building_Complete.PlayOneShot(new TargetInfo(targetCell, map));
            Destroy();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref targetCell, "targetCell");
            Scribe_Defs.Look(ref payloadDef, "payloadDef");
            Scribe_Values.Look(ref origin, "origin");
            Scribe_Values.Look(ref ticksToLand, "ticksToLand", 40);
            Scribe_Values.Look(ref ticksElapsed, "ticksElapsed");
            Scribe_Values.Look(ref launched, "launched");
        }
    }
}
