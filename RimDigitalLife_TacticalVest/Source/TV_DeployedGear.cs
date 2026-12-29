using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 掷出后落地的部署态悬浮装备。保留原装备的 HediffDef、品质、材质与耐久，
    /// 靠数码终端范围内的信号维持，可被佩戴者回收。
    /// </summary>
    public class TV_DeployedGear : ThingWithComps
    {
        private HediffDef gearHediff;
        private QualityCategory quality = QualityCategory.Normal;
        private ThingDef stuffDef;
        private float durability = 1f;

        public HediffDef GearHediff => gearHediff;
        public QualityCategory Quality => quality;
        public ThingDef StuffDef => stuffDef;
        public float Durability => durability;

        public override string LabelNoCount
        {
            get
            {
                string text = base.LabelNoCount;
                if (gearHediff == null) return text;
                string hex = TVGearColors.HexFor(TVGearRegistry.CategoryOf(gearHediff));
                if (hex == null) return text;
                return "<color=#" + hex + ">" + text + "</color>";
            }
        }

        public void Configure(HediffDef hediff, QualityCategory q, ThingDef stuff, float dur)
        {
            gearHediff = hediff;
            quality = q;
            stuffDef = stuff;
            durability = dur;
            // 部署态建筑默认没有派系，必须设为玩家派系，回收按钮才会出现在 Gizmo 中
            SetFaction(Faction.OfPlayer);
        }

        public void AddDurability(float delta)
        {
            durability += delta;
        }

        public override void DynamicDrawPhaseAt(DrawPhase phase, Vector3 drawLoc, bool flip = false)
        {
            if (phase != DrawPhase.Draw)
            {
                return;
            }
            ThingDef itemDef = TVGearRegistry.ItemFor(gearHediff);
            if (itemDef != null && itemDef.graphic != null)
            {
                itemDef.graphic.DrawFromDef(drawLoc, Rot4.North, itemDef);
                TVQualityGlow.DrawOverlay(itemDef.graphic, drawLoc, 0f, quality);
            }
            else
            {
                base.DynamicDrawPhaseAt(phase, drawLoc, flip);
            }
            // 手工补画护盾罩：本类重写了 DynamicDrawPhaseAt，若不补调用则 CompProjectileInterceptor 的范围光环不会显示
            CompProjectileInterceptor interceptor = GetComp<CompProjectileInterceptor>();
            if (interceptor != null) interceptor.PostDraw();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            // 旧存档里已部署的件 Faction 为空，也放开回收按钮；新部署的件会设为玩家派系
            if ((Faction == Faction.OfPlayer || Faction == null) && gearHediff != null)
            {
                Command_Action cmd = new Command_Action();
                cmd.defaultLabel = "TV_Command_RecallGear".Translate();
                cmd.defaultDesc = "TV_Command_RecallGearDesc".Translate();
                cmd.icon = TVIcons.Recall;
                cmd.action = BeginRecall;
                yield return cmd;
            }
        }

        private void BeginRecall()
        {
            Pawn target = FindRecallPawn();
            if (target == null)
            {
                Messages.Message("TV_RecallNoWearer".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map map = Map;
            if (map == null) return;
            TV_FlyingDeployer pod = ThingMaker.MakeThing(TVDefOf.TV_FlyingDeployerPod, null) as TV_FlyingDeployer;
            if (pod == null) return;
            GenSpawn.Spawn(pod, PositionHeld, map, WipeMode.Vanish);
            pod.LaunchRecall(this, target, DrawPos, TVMobilityUtility.RecallTicks(target, 40));
        }

        private Pawn FindRecallPawn()
        {
            Map map = Map;
            if (map == null) return null;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            Pawn best = null;
            int bestDist = int.MaxValue;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn p = colonists[i];
                if (p == null || p.Dead || p.Downed) continue;
                if (!CanAccept(p)) continue;
                int dist = (p.Position - Position).LengthHorizontalSquared;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = p;
                }
            }
            return best;
        }

        private bool CanAccept(Pawn p)
        {
            if (p.health == null || p.health.hediffSet == null) return false;
            List<Hediff> hediffs = p.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                if (comp == null) continue;
                if (!comp.CategoryAllowed(gearHediff)) continue;
                comp.EnsureSlots();
                if (comp.HasFreeSlot) return true;
            }
            return false;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref gearHediff, "gearHediff");
            Scribe_Values.Look(ref quality, "quality", QualityCategory.Normal);
            Scribe_Defs.Look(ref stuffDef, "stuffDef");
            Scribe_Values.Look(ref durability, "durability", 1f);
        }
    }
}
