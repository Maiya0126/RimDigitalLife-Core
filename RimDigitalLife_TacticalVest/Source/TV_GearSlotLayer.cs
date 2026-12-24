using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备绘制层。MapDrawer 会自动实例化所有 MapDrawLayer 的非 SectionLayer 子类，每帧调用 DrawLayer。
    /// 飞行单元以脚下圆盘贴脚并跟随佩戴者悬浮，货箱按朝向放在身后近地面位置，手臂武装在右手侧，
    /// 悬浮炮在右上方，力场与掩体投射器悬浮在身体左侧；六件辅助套件在头顶左上方按屏幕水平接缝拼成
    /// 2 列 3 行，不随朝向翻折，任何视角都保持整齐。
    /// </summary>
    public class TV_GearSlotLayer : MapDrawLayer
    {
        private const int HoverPeriodTicks = 120;
        private const float HoverBobAmplitude = 0.03f;

        private const float ArmScale = 0.9f;
        private const float FunnelScale = 0.38f;
        private const float AuxScale = 0.50f;
        private const float ProjectorScale = 0.58f;
        private const float CarryScale = 0.72f;
        private const float FlightScale = 0.95f;
        // 小人立姿贴图1格高，脚底约在 DrawPos.z - 0.44；圆盘顶面略高于中心，中心放在 -0.70 让顶面对齐脚底
        private const float FlightZOffset = 0.70f;

        private static readonly Dictionary<string, Graphic> ScaledGraphics = new Dictionary<string, Graphic>();

        // 辅助套件头顶左上方组合区：屏幕对齐的 2 列 3 行，每行是一对贴图接缝正对的相邻套件。
        // 偏移量：x=屏幕横向，y=沿世界z的屏幕纵向；列间距0.27734与0.50缩放下的双联贴图接缝对齐。
        private static readonly string[] AuxSlotDefNames = new string[]
        {
            "TV_Hediff_SuiteResearch",
            "TV_Hediff_SuiteIndustry",
            "TV_Hediff_SuiteFarming",
            "TV_Hediff_SuiteChores",
            "TV_Hediff_CareKit",
            "TV_Hediff_SuiteRecovery",
        };

        private static readonly Vector2[] AuxSlotOffsets = new Vector2[]
        {
            new Vector2(-0.73867f, 1.74f),
            new Vector2(-0.46133f, 1.74f),
            new Vector2(-0.73867f, 1.27f),
            new Vector2(-0.46133f, 1.27f),
            new Vector2(-0.73867f, 0.80f),
            new Vector2(-0.46133f, 0.80f),
        };

        private static readonly Vector2 AuxFallbackOffset = new Vector2(-0.60f, 1.27f);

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
            float phase = (ticks + pawn.thingIDNumber * 71f) / HoverPeriodTicks * Mathf.PI * 2f;
            float bob = Mathf.Sin(phase) * HoverBobAmplitude;

            Rot4 rot = pawn.Rotation;
            Vector3 backward = BackwardVector(rot);
            Vector3 right = RightVector(rot);
            Vector3 forward = new Vector3(-backward.x, 0f, -backward.z);

            bool armDrawn = false;
            bool funnelDrawn = false;
            bool carryDrawn = false;
            bool fieldDrawn = false;
            bool coverDrawn = false;
            List<int> auxiliary = null;

            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) continue;

                if (HediffComp_GearSlots.IsFootOnly(equipped.def))
                {
                    // 飞行单元贴在脚底：精灵平面沿世界z铺开，脚底在 DrawPos.z 下方约0.44，
                    // 直接沿用 basePos 的高度与悬浮偏移，圆盘便随小人一起上下浮动。
                    Vector3 pos = new Vector3(basePos.x, basePos.y, basePos.z - FlightZOffset);
                    DrawScaled(itemDef, pos, FlightScale);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_CarryRack)
                {
                    if (carryDrawn) continue;
                    carryDrawn = true;
                    // 货箱按朝向放在屏幕空间的身后近地面位置，朝南时居中藏在背后被小人图层遮住
                    Vector3 carryPos = CarryPos(basePos, rot, bob);
                    DrawScaled(itemDef, carryPos, CarryScale);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_FieldProjector)
                {
                    // 力场投射器不属于头顶辅助组合区，悬浮在身体左侧肩旁
                    if (fieldDrawn) continue;
                    fieldDrawn = true;
                    Vector3 fieldPos = LocalPos(basePos, right, forward, -0.86f, 0.12f, 1.02f, bob);
                    DrawScaled(itemDef, fieldPos, ProjectorScale);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_CoverProjector)
                {
                    // 掩体投射器悬浮在身体左后腰旁，与力场投射器错开
                    if (coverDrawn) continue;
                    coverDrawn = true;
                    Vector3 coverPos = LocalPos(basePos, right, forward, -0.82f, -0.18f, 0.78f, bob);
                    DrawScaled(itemDef, coverPos, ProjectorScale);
                    continue;
                }

                if (HediffComp_GearSlots.IsArmGear(equipped.def))
                {
                    // 斩击臂与电磁打击臂互斥，统一绘制在小人右手边
                    if (armDrawn) continue;
                    armDrawn = true;
                    Vector3 armPos = LocalPos(basePos, right, forward, 0.85f, 0.06f, 1.02f, bob);
                    DrawScaled(itemDef, armPos, ArmScale);
                    continue;
                }

                if (HediffComp_GearSlots.IsFunnelGear(equipped.def))
                {
                    if (funnelDrawn) continue;
                    funnelDrawn = true;
                    Vector3 funnelPos = LocalPos(basePos, right, forward, 0.72f, 0.05f, 1.62f, bob);
                    DrawFunnelCluster(itemDef, funnelPos, phase);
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
                Vector2 offset = AuxOffsetFor(equipped.def);
                // 屏幕对齐：横向直接用世界x，纵向用世界z，不随小人朝向旋转翻折
                Vector3 pos = new Vector3(basePos.x + offset.x, basePos.y + bob, basePos.z + offset.y);
                DrawScaled(itemDef, pos, AuxScale);
            }
        }

        /// <summary>查找辅助装备在头顶左上方组合区里的固定小分区。</summary>
        private static Vector2 AuxOffsetFor(HediffDef hediffDef)
        {
            string defName = hediffDef != null ? hediffDef.defName : null;
            if (!string.IsNullOrEmpty(defName))
            {
                // 旧存档兼容：早先直装的掌机归入辅助组合区中央兜底位置
                if (defName.StartsWith("TV_Hediff_Handheld_") || defName == "TV_Hediff_GameSuite") return AuxFallbackOffset;
                for (int i = 0; i < AuxSlotDefNames.Length; i++)
                {
                    if (AuxSlotDefNames[i] == defName) return AuxSlotOffsets[i];
                }
            }
            return AuxFallbackOffset;
        }

        /// <summary>货箱按朝向放在屏幕空间的身后近地面位置。</summary>
        private static Vector3 CarryPos(Vector3 basePos, Rot4 rot, float bob)
        {
            float xOffset;
            float zOffset;
            if (rot == Rot4.East)
            {
                // 面向右：身后在屏幕左侧，贴地
                xOffset = -0.70f;
                zOffset = -0.40f;
            }
            else if (rot == Rot4.West)
            {
                // 面向左：身后在屏幕右侧，同样贴地，不能沿世界z抬到后脑勺
                xOffset = 0.70f;
                zOffset = -0.40f;
            }
            else if (rot == Rot4.North)
            {
                // 面向北：身后在屏幕下方偏右
                xOffset = 0.40f;
                zOffset = -0.70f;
            }
            else
            {
                // 面向南（朝屏幕）：货箱放到小人北侧身后，z大于小人与脚下圆盘，深度上位于它们后面
                float bobScale = 0.2f;
                return new Vector3(basePos.x, basePos.y + 0.01f + bob * bobScale, basePos.z + 0.14f);
            }
            return new Vector3(basePos.x + xOffset, basePos.y + 0.30f + bob, basePos.z + zOffset);
        }

        /// <summary>按佩戴者当前朝向把局部坐标（右侧、前方、高度）换算成世界位置。</summary>
        private static Vector3 LocalPos(Vector3 basePos, Vector3 right, Vector3 forward, float side, float forwardOffset, float height, float bob)
        {
            return new Vector3(
                basePos.x + right.x * side + forward.x * forwardOffset,
                basePos.y + height + bob,
                basePos.z + right.z * side + forward.z * forwardOffset);
        }

        /// <summary>悬浮炮平时收拢成三瓣，在佩戴者右上方环绕悬浮。</summary>
        private static void DrawFunnelCluster(ThingDef itemDef, Vector3 center, float phase)
        {
            float orbit = phase + GenTicks.TicksAbs / 190f * Mathf.PI * 2f;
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
            Graphic graphic;
            if (scale == 1f)
            {
                graphic = itemDef.graphic;
            }
            else
            {
                // Graphic_RandomRotated 的 GetCopy 会触发泛型约束异常，先解包内层主图再复制
                Graphic source = itemDef.graphic;
                while (source is Graphic_RandomRotated rotated && rotated.SubGraphic != null)
                {
                    source = rotated.SubGraphic;
                }
                graphic = source.GetCopy(source.drawSize * scale);
            }
            ScaledGraphics[key] = graphic;
            return graphic;
        }

        private static Vector3 BackwardVector(Rot4 rot)
        {
            if (rot == Rot4.North) return new Vector3(0f, 0f, -1f);
            if (rot == Rot4.South) return new Vector3(0f, 0f, 1f);
            if (rot == Rot4.East) return new Vector3(-1f, 0f, 0f);
            if (rot == Rot4.West) return new Vector3(1f, 0f, 0f);
            return new Vector3(0f, 0f, 1f);
        }

        private static Vector3 RightVector(Rot4 rot)
        {
            if (rot == Rot4.North) return new Vector3(1f, 0f, 0f);
            if (rot == Rot4.South) return new Vector3(-1f, 0f, 0f);
            if (rot == Rot4.East) return new Vector3(0f, 0f, -1f);
            if (rot == Rot4.West) return new Vector3(0f, 0f, 1f);
            return new Vector3(1f, 0f, 0f);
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
    }
}
