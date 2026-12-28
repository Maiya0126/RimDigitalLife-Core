using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 掷出物飞行件：从起点飞向目标，落地后按载荷种类生成对应结果。
    /// 三种用途：直接生成指定 ThingDef（掩体）、生成部署态装备、把部署态装备回收给佩戴者。
    /// 只负责飞行绘制与落地生成，不参与战斗判定。
    /// </summary>
    public class TV_FlyingDeployer : ThingWithComps
    {
        private const float ArcHeight = 1.4f;

        private IntVec3 targetCell;
        private ThingDef payloadDef;
        private HediffDef gearHediff;
        private QualityCategory gearQuality = QualityCategory.Normal;
        private ThingDef gearStuff;
        private float gearDurability;
        private TV_DeployedGear recallGear;
        private Pawn recallPawn;
        private Vector3 origin;
        private int ticksToLand = 40;
        private int ticksElapsed;
        private bool launched;

        /// <summary>投射器用法：飞向落点后生成指定 ThingDef。</summary>
        public void LaunchToCell(IntVec3 target, Vector3 startPos, ThingDef def, int ticks)
        {
            Reset(startPos, target, ticks);
            payloadDef = def;
        }

        /// <summary>投掷装备用法：飞向落点后生成一件部署态装备，继承耐久、品质与材质。</summary>
        public void LaunchGear(IntVec3 target, Vector3 startPos, HediffDef hediff, QualityCategory quality, ThingDef stuff, float durability, int ticks)
        {
            Reset(startPos, target, ticks);
            gearHediff = hediff;
            gearQuality = quality;
            gearStuff = stuff;
            gearDurability = durability;
        }

        /// <summary>回收用法：从部署态装备飞回佩戴者，落地时把装备塞回空槽。</summary>
        public void LaunchRecall(TV_DeployedGear gear, Pawn target, Vector3 startPos, int ticks)
        {
            Reset(startPos, gear != null ? gear.PositionHeld : IntVec3.Zero, ticks);
            recallGear = gear;
            recallPawn = target;
        }

        private void Reset(Vector3 startPos, IntVec3 target, int ticks)
        {
            origin = startPos;
            targetCell = target;
            ticksToLand = ticks > 0 ? ticks : 40;
            ticksElapsed = 0;
            launched = true;
        }

        private Vector3 CurrentTargetPos()
        {
            if (recallGear != null)
            {
                if (recallPawn != null && recallPawn.Spawned) return recallPawn.DrawPos;
                return recallGear.DrawPos;
            }
            return targetCell.ToVector3Shifted();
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
                Vector3 pos = Vector3.Lerp(origin, CurrentTargetPos(), t);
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
            if (map == null)
            {
                Destroy();
                return;
            }
            if (recallGear != null)
            {
                LandRecall(map);
                return;
            }

            Thing spawned = null;
            if (gearHediff != null)
            {
                ThingDef deployedDef = gearHediff == TVDefOf.TV_Hediff_FieldProjector
                    ? TVDefOf.TV_DeployedFieldProjector
                    : TVDefOf.TV_DeployedGear;
                TV_DeployedGear gear = ThingMaker.MakeThing(deployedDef, null) as TV_DeployedGear;
                if (gear != null)
                {
                    gear.Configure(gearHediff, gearQuality, gearStuff, gearDurability);
                    spawned = gear;
                }
            }
            else if (payloadDef != null)
            {
                spawned = ThingMaker.MakeThing(payloadDef, null);
            }

            if (spawned == null || !targetCell.InBounds(map))
            {
                Destroy();
                return;
            }
            GenSpawn.Spawn(spawned, targetCell, map, WipeMode.Vanish);
            FleckMaker.ThrowDustPuffThick(targetCell.ToVector3Shifted(), map, 2.2f, new Color(0.60f, 0.66f, 0.74f));
            SoundDefOf.Building_Complete.PlayOneShot(new TargetInfo(targetCell, map));
            Destroy();
        }

        private void LandRecall(Map map)
        {
            TV_DeployedGear gear = recallGear;
            Pawn target = recallPawn;
            HediffDef hediff = gear != null ? gear.GearHediff : null;
            QualityCategory quality = gear != null ? gear.Quality : QualityCategory.Normal;
            ThingDef stuff = gear != null ? gear.StuffDef : null;
            float durability = gear != null ? gear.Durability : 0f;
            IntVec3 cell = targetCell.InBounds(map) ? targetCell : PositionHeld;

            if (gear != null) gear.Destroy(DestroyMode.Vanish);

            bool delivered = false;
            if (hediff != null && target != null && target.Spawned && !target.Dead)
            {
                delivered = GearEquipUtility.DeliverToPawn(target, hediff, quality, stuff, durability);
            }
            if (delivered)
            {
                Messages.Message("TV_RecallSuccess".Translate(hediff.LabelCap), MessageTypeDefOf.PositiveEvent, false);
            }
            if (!delivered && hediff != null)
            {
                ThingDef itemDef = TVGearRegistry.ItemFor(hediff);
                if (itemDef != null)
                {
                    ThingDef useStuff = stuff;
                    if (itemDef.MadeFromStuff && useStuff == null) useStuff = GenStuff.DefaultStuffFor(itemDef);
                    Thing thing = ThingMaker.MakeThing(itemDef, useStuff);
                    if (thing != null)
                    {
                        CompQuality compQuality = thing.TryGetComp<CompQuality>();
                        if (compQuality != null) compQuality.SetQuality(quality, null);
                        thing.HitPoints = GearDurability.SeverityToItemHp(durability, itemDef, hediff, quality, stuff);
                        GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near);
                    }
                }
            }

            SoundDefOf.Building_Complete.PlayOneShot(new TargetInfo(cell, map));
            Destroy();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref targetCell, "targetCell");
            Scribe_Defs.Look(ref payloadDef, "payloadDef");
            Scribe_Defs.Look(ref gearHediff, "gearHediff");
            Scribe_Values.Look(ref gearQuality, "gearQuality", QualityCategory.Normal);
            Scribe_Defs.Look(ref gearStuff, "gearStuff");
            Scribe_Values.Look(ref gearDurability, "gearDurability");
            Scribe_References.Look(ref recallGear, "recallGear");
            Scribe_References.Look(ref recallPawn, "recallPawn");
            Scribe_Values.Look(ref origin, "origin");
            Scribe_Values.Look(ref ticksToLand, "ticksToLand", 40);
            Scribe_Values.Look(ref ticksElapsed, "ticksElapsed");
            Scribe_Values.Look(ref launched, "launched");
        }
    }
}
