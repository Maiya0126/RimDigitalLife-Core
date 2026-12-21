using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备绘制层。MapDrawer 会自动实例化所有 MapDrawLayer 的非 SectionLayer 子类，每帧调用 DrawLayer。
    /// 按装备功能分区绘制：飞行单元贴地，手臂武装贴身右侧，浮游炮成簇悬浮，辅助套件缩小后分布周身。
    /// </summary>
    public class TV_GearSlotLayer : MapDrawLayer
    {
        private const float BaseHeight = 1.35f;
        private const float FootHeight = 0.18f;
        private const float BobAmplitude = 0.03f;
        private const float SwayAmplitude = 0.035f;
        private const int BobPeriodTicks = 150;
        private const int SwayPeriodTicks = 210;

        private const float ArmScale = 0.9f;
        private const float FunnelScale = 0.38f;
        private const float AuxScale = 0.58f;

        private static readonly Dictionary<string, Graphic> ScaledGraphics = new Dictionary<string, Graphic>();

        // 辅助套件锚点：肩侧、头顶、腰侧与身体两侧，避开脚下与手臂区
        private static readonly Vector3[] AuxAnchors = new Vector3[]
        {
            new Vector3(0.42f, 1.40f, 0.04f),
            new Vector3(-0.42f, 1.44f, 0.04f),
            new Vector3(0.20f, 1.68f, 0.00f),
            new Vector3(-0.20f, 1.68f, 0.00f),
            new Vector3(0.54f, 1.02f, 0.10f),
            new Vector3(-0.60f, 0.68f, 0.14f),
            new Vector3(0.00f, 1.86f, 0.00f),
            new Vector3(0.44f, 0.64f, 0.16f),
        };

        public TV_GearSlotLayer(Map map) : base(map)
        {
        }

        public override void Regenerate()
        {
        }

        public override void DrawLayer()
        {
            if (!Visible) return;
            if (Find.CurrentMap != Map) return;

            IReadOnlyList<Pawn> pawns = Map.mapPawns.AllPawnsSpawned;
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++) DrawPawnGear(pawns[i], pawns[i].DrawPos);
            }

            // 飞行器内的 pawn 已不在 AllPawnsSpawned 中，这里补画以保持落地前后连续
            List<Thing> flyers = Map.listerThings.ThingsOfDef(ThingDefOf.PawnFlyer);
            if (flyers != null)
            {
                for (int i = 0; i < flyers.Count; i++)
                {
                    PawnFlyer flyer = flyers[i] as PawnFlyer;
                    Pawn flyingPawn = flyer != null ? flyer.FlyingPawn : null;
                    if (flyingPawn == null || flyingPawn.Spawned) continue;
                    DrawPawnGear(flyingPawn, flyer.DrawPos);
                }
            }
        }

        private static void DrawPawnGear(Pawn pawn, Vector3 basePos)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            if (IsGearHidden(pawn)) return;

            HediffComp_GearSlots comp = null;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] == null || hediffs[i].def != TVDefOf.TV_Hediff_GearSlots) continue;
                comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                break;
            }
            if (comp == null || comp.slots == null) return;

            int count = comp.slots.Count;
            if (count <= 0) return;

            float ticks = GenTicks.TicksAbs;

            // 脚下位装备贴地绘制，抵消飞行单元带来的整体上浮偏移
            Vector3 footBase = basePos;
            if (pawn.Spawned && TVHoverUtility.IsHovering(pawn)) footBase -= TVHoverUtility.OffsetFor(pawn);

            bool armDrawn = false;
            bool funnelDrawn = false;
            List<int> auxiliary = null;

            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) continue;
                float phase = i * 1.7f;

                if (HediffComp_GearSlots.IsFootOnly(equipped.def))
                {
                    Vector3 pos = new Vector3(footBase.x + SwayX(ticks, phase), FootHeight + Bob(ticks, phase), footBase.z + SwayZ(ticks, phase));
                    DrawScaled(itemDef, pos, 1f);
                    continue;
                }

                if (HediffComp_GearSlots.IsArmGear(equipped.def))
                {
                    // 斩击臂与电磁打击臂互斥，统一绘制在小人右手边
                    if (armDrawn) continue;
                    armDrawn = true;
                    Vector3 armPos = new Vector3(
                        basePos.x - 0.55f + SwayX(ticks, phase),
                        0.98f + Bob(ticks, phase),
                        basePos.z + 0.08f + SwayZ(ticks, phase));
                    DrawScaled(itemDef, armPos, ArmScale);
                    continue;
                }

                if (HediffComp_GearSlots.IsFunnelGear(equipped.def))
                {
                    if (funnelDrawn) continue;
                    funnelDrawn = true;
                    DrawFunnelCluster(itemDef, basePos, ticks);
                    continue;
                }

                if (auxiliary == null) auxiliary = new List<int>();
                auxiliary.Add(i);
            }

            if (auxiliary == null) return;
            for (int a = 0; a < auxiliary.Count; a++)
            {
                int index = auxiliary[a];
                GearSlot slot = comp.slots[index];
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) continue;
                Vector3 anchor = AuxAnchors[a % AuxAnchors.Length];
                float phase = index * 1.7f;
                Vector3 pos = new Vector3(
                    basePos.x + anchor.x + SwayX(ticks, phase),
                    anchor.y + Bob(ticks, phase),
                    basePos.z + anchor.z + SwayZ(ticks, phase));
                DrawScaled(itemDef, pos, AuxScale);
            }
        }

        /// <summary>浮游炮平时收拢成三瓣，在小人右侧上方环绕悬浮。</summary>
        private static void DrawFunnelCluster(ThingDef itemDef, Vector3 basePos, float ticks)
        {
            Vector3 center = new Vector3(
                basePos.x - 0.46f + SwayX(ticks, 2.3f),
                BaseHeight + 0.18f + Bob(ticks, 2.3f),
                basePos.z + 0.10f + SwayZ(ticks, 2.3f));
            float orbit = ticks / 190f * Mathf.PI * 2f;
            Graphic graphic = ScaledGraphic(itemDef, FunnelScale);
            if (graphic == null) return;
            for (int p = 0; p < 3; p++)
            {
                float angle = orbit + p * (Mathf.PI * 2f / 3f);
                Vector3 pos = center + new Vector3(
                    Mathf.Cos(angle) * 0.10f,
                    Mathf.Sin(angle) * 0.07f,
                    Mathf.Sin(angle) * 0.04f);
                graphic.DrawFromDef(pos, Rot4.North, itemDef, 0f);
            }
        }

        private static void DrawScaled(ThingDef itemDef, Vector3 pos, float scale)
        {
            Graphic graphic = ScaledGraphic(itemDef, scale);
            if (graphic == null) return;
            graphic.DrawFromDef(pos, Rot4.North, itemDef, 0f);
        }

        private static Graphic ScaledGraphic(ThingDef itemDef, float scale)
        {
            if (itemDef == null || itemDef.graphic == null) return null;
            string key = itemDef.defName + "|" + scale.ToString("F2");
            Graphic cached;
            if (ScaledGraphics.TryGetValue(key, out cached) && cached != null) return cached;
            Graphic graphic = scale == 1f
                ? itemDef.graphic
                : itemDef.graphic.GetCopy(itemDef.graphic.drawSize * scale);
            ScaledGraphics[key] = graphic;
            return graphic;
        }

        /// <summary>睡觉、倒地、被搬运、游泳或洗澡等状态时隐藏悬浮装备。</summary>
        private static bool IsGearHidden(Pawn pawn)
        {
            if (pawn.Dead || pawn.Downed || pawn.CarriedBy != null) return true;
            if (pawn.Swimming) return true;
            if (PawnUtility.GetPosture(pawn) != PawnPosture.Standing) return true;
            if (pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep) return true;
            JobDef jobDef = pawn.CurJobDef;
            if (jobDef != null && !string.IsNullOrEmpty(jobDef.defName))
            {
                string name = jobDef.defName.ToLowerInvariant();
                if (name.Contains("bath") || name.Contains("shower") || name.Contains("wash")) return true;
            }
            return false;
        }

        private static float Bob(float ticks, float phase)
        {
            return Mathf.Sin(ticks / BobPeriodTicks * Mathf.PI * 2f + phase) * BobAmplitude;
        }

        private static float SwayX(float ticks, float phase)
        {
            return Mathf.Cos(ticks / SwayPeriodTicks * Mathf.PI * 2f + phase * 1.3f) * SwayAmplitude;
        }

        private static float SwayZ(float ticks, float phase)
        {
            return Mathf.Sin(ticks / SwayPeriodTicks * Mathf.PI * 2f + phase * 0.8f) * SwayAmplitude;
        }
    }
}
