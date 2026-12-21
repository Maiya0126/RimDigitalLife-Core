using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备绘制层。MapDrawer 会自动实例化所有 MapDrawLayer 的非 SectionLayer 子类，每帧调用 DrawLayer。
    /// </summary>
    public class TV_GearSlotLayer : MapDrawLayer
    {
        private const float BaseHeight = 1.35f;
        private const float FootHeight = 0.18f;
        private const float BobAmplitude = 0.03f;
        private const float SwayAmplitude = 0.035f;
        private const int BobPeriodTicks = 150;
        private const int SwayPeriodTicks = 210;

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

            // 先画脚下位装备
            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null || !HediffComp_GearSlots.IsFootOnly(equipped.def)) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) continue;
                float phase = i * 1.7f;
                float bob = Bob(ticks, phase);
                Vector3 pos = new Vector3(footBase.x + SwayX(ticks, phase), FootHeight + bob, footBase.z + SwayZ(ticks, phase));
                itemDef.graphic.DrawFromDef(pos, Rot4.North, itemDef, 0f);
            }

            List<int> order = null;
            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped != null && HediffComp_GearSlots.IsFootOnly(equipped.def)) continue;
                if (order == null) order = new List<int>();
                order.Add(i);
            }
            if (order == null) return;

            float radius = count >= 7 ? 0.95f : 0.85f;

            // 按环上前后位置排序，靠后的先画
            order.Sort(delegate (int a, int b) { return SlotDepth(a, count).CompareTo(SlotDepth(b, count)); });

            for (int i = 0; i < order.Count; i++)
            {
                int index = order[i];
                GearSlot slot = comp.slots[index];
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) continue;

                float angle = 360f / count * index - 90f;
                float rad = angle * Mathf.Deg2Rad;
                float phase = index * 1.7f;
                Vector3 pos = new Vector3(
                    basePos.x + Mathf.Cos(rad) * radius + SwayX(ticks, phase),
                    BaseHeight + Bob(ticks, phase),
                    basePos.z + Mathf.Sin(rad) * radius + SwayZ(ticks, phase));
                itemDef.graphic.DrawFromDef(pos, Rot4.North, itemDef, 0f);
            }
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

        private static float SlotDepth(int index, int count)
        {
            return Mathf.Sin((360f / count * index - 90f) * Mathf.Deg2Rad);
        }
    }
}
