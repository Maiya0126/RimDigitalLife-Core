using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备绘制层。所有悬浮件都在小人图层之下，按屏幕深度从远到近排序绘制。
    /// 飞行单元以脚下圆盘贴脚并跟随悬浮，货箱按朝向悬浮在背后，斩击臂在右、电磁打击臂在左，
    /// 悬浮炮箱在右后、掩体投射器箱在左后；三组辅助套件与力场投射器共四个单元在身后沿椭圆轨道绕圈。
    /// </summary>
    public class TV_GearSlotLayer : MapDrawLayer
    {
        private const int HoverPeriodTicks = 120;
        private const float HoverBobAmplitude = 0.03f;

        private const float BigArmScale = 1.30f;
        private const float BigBoxScale = 1.30f;
        private const float AuxScale = 0.50f;
        private const float ProjectorScale = 0.58f;
        private const float CarryScale = 0.62f;
        private const float FlightScale = 0.95f;
        // 小人立姿贴图1格高，脚底约在 DrawPos.z - 0.44；圆盘顶面略高于中心，中心放在 -0.70 让顶面对齐脚底
        private const float FlightZOffset = 0.70f;

        // 身后辅助环：四个单元沿椭圆轨道均匀绕圈，整圈都在小人身后
        private const float RingPeriodTicks = 600f;
        private const float RingCenterZ = 0.50f;
        private const float RingRadiusX = 0.90f;
        private const float RingRadiusZ = 0.30f;
        private const float RingPairHalfSpacing = 0.13867f;

        private const float FunnelBoxX = 0.60f;
        private const float CoverBoxX = -0.60f;
        private const float BigBoxY = 0.56f;
        private const float BigBoxZ = 0.36f;
        private const float BigArmX = 0.78f;
        private const float BigArmY = 0.58f;
        private const float BigArmZ = 0.06f;

        private static readonly Dictionary<string, Graphic> ScaledGraphics = new Dictionary<string, Graphic>();

        private enum AuxUnit
        {
            ResearchIndustry = 0,
            FarmingChores = 1,
            CareRecovery = 2,
            FieldProjector = 3,
        }

        private class RenderItem
        {
            public float depth;
            public int order;
            public Vector3 pos;
            public ThingDef itemDef;
            public float scale;
            public string customTexPath;
        }

        public TV_GearSlotLayer(Map map) : base(map)
        {
        }

        public override void Regenerate()
        {
        }

        public static Vector3 GetFunnelBoxPos(Pawn pawn)
        {
            Vector3 b = pawn != null ? pawn.DrawPos : Vector3.zero;
            return new Vector3(b.x + FunnelBoxX, b.y + BigBoxY, b.z + BigBoxZ);
        }

        public static Vector3 GetCoverBoxPos(Pawn pawn)
        {
            Vector3 b = pawn != null ? pawn.DrawPos : Vector3.zero;
            return new Vector3(b.x + CoverBoxX, b.y + BigBoxY, b.z + BigBoxZ);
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

            bool carryDrawn = false;
            bool fieldDrawn = false;
            bool coverDrawn = false;
            bool bladeDrawn = false;
            bool empDrawn = false;
            bool funnelDrawn = false;
            bool hasResearch = false, hasIndustry = false, hasFarming = false, hasChores = false;
            bool hasCare = false, hasRecovery = false;
            List<HediffDef> fallbackAux = null;

            List<RenderItem> items = new List<RenderItem>();
            int order = 0;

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
                    Vector3 pos = new Vector3(basePos.x, basePos.y, basePos.z - FlightZOffset);
                    AddItem(items, ref order, basePos.z - FlightZOffset, pos, itemDef, FlightScale, null);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_CarryRack)
                {
                    if (carryDrawn) continue;
                    carryDrawn = true;
                    // 朝南时货箱在小人身后（被身体自然遮挡），走本层；其余朝向由 PawnRenderer 渲染后补画，避免被身体盖住
                    if (pawn.Spawned && rot != Rot4.South) continue;
                    Vector3 carryPos = CarryPos(basePos, rot, bob);
                    string suffix = rot == Rot4.North ? "North" : rot == Rot4.West ? "West" : rot == Rot4.East ? "East" : "South";
                    AddItem(items, ref order, carryPos.z, carryPos, itemDef, CarryScale, "TV/TV_Equip_CarryRack_" + suffix);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_FieldProjector)
                {
                    fieldDrawn = true;
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_CoverProjector)
                {
                    if (coverDrawn) continue;
                    coverDrawn = true;
                    Vector3 coverPos = new Vector3(basePos.x + CoverBoxX, basePos.y + BigBoxY + bob * 0.6f, basePos.z + BigBoxZ);
                    AddItem(items, ref order, basePos.z + BigBoxZ, coverPos, itemDef, BigBoxScale, null);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_BladeArm)
                {
                    if (bladeDrawn) continue;
                    bladeDrawn = true;
                    Vector3 armPos = new Vector3(basePos.x + BigArmX, basePos.y + BigArmY + bob * 0.8f, basePos.z + BigArmZ);
                    AddItem(items, ref order, basePos.z + BigArmZ, armPos, itemDef, BigArmScale, null);
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_EMPArm)
                {
                    if (empDrawn) continue;
                    empDrawn = true;
                    Vector3 armPos = new Vector3(basePos.x - BigArmX, basePos.y + BigArmY + bob * 0.8f, basePos.z + BigArmZ);
                    AddItem(items, ref order, basePos.z + BigArmZ, armPos, itemDef, BigArmScale, null);
                    continue;
                }

                if (HediffComp_GearSlots.IsFunnelGear(equipped.def))
                {
                    if (funnelDrawn) continue;
                    funnelDrawn = true;
                    Vector3 funnelPos = new Vector3(basePos.x + FunnelBoxX, basePos.y + BigBoxY + bob * 0.6f, basePos.z + BigBoxZ);
                    AddItem(items, ref order, basePos.z + BigBoxZ, funnelPos, itemDef, BigBoxScale, null);
                    continue;
                }

                string defName = equipped.def.defName;
                if (defName == "TV_Hediff_SuiteResearch") hasResearch = true;
                else if (defName == "TV_Hediff_SuiteIndustry") hasIndustry = true;
                else if (defName == "TV_Hediff_SuiteFarming") hasFarming = true;
                else if (defName == "TV_Hediff_SuiteChores") hasChores = true;
                else if (defName == "TV_Hediff_CareKit") hasCare = true;
                else if (defName == "TV_Hediff_SuiteRecovery") hasRecovery = true;
                else
                {
                    if (fallbackAux == null) fallbackAux = new List<HediffDef>();
                    fallbackAux.Add(equipped.def);
                }
            }

            DrawRing(pawn, basePos, bob, ticks, items, ref order, hasResearch, hasIndustry, hasFarming, hasChores, hasCare, hasRecovery, fieldDrawn);

            if (fallbackAux != null)
            {
                for (int i = 0; i < fallbackAux.Count; i++)
                {
                    HediffDef def = fallbackAux[i];
                    if (def == null) continue;
                    ThingDef itemDef = TVGearRegistry.ItemFor(def);
                    if (itemDef == null || itemDef.graphic == null) continue;
                    Vector3 pos = new Vector3(basePos.x - 0.60f, basePos.y + bob, basePos.z + 1.27f);
                    AddItem(items, ref order, pos.z, pos, itemDef, AuxScale, null);
                }
            }

            // 深度大的先画（更靠屏幕上方/身后），让靠前的小件覆盖身后的大件
            items.Sort(delegate (RenderItem a, RenderItem b)
            {
                int cmp = b.depth.CompareTo(a.depth);
                return cmp != 0 ? cmp : a.order.CompareTo(b.order);
            });

            for (int i = 0; i < items.Count; i++)
            {
                RenderItem item = items[i];
                Graphic custom = null;
                if (!string.IsNullOrEmpty(item.customTexPath))
                {
                    custom = GetCustomGraphic(item.customTexPath, item.scale);
                }
                if (custom != null)
                {
                    custom.DrawFromDef(item.pos, Rot4.North, item.itemDef, 0f);
                }
                else
                {
                    DrawScaled(item.itemDef, item.pos, item.scale);
                }
            }
        }

        /// <summary>小人渲染完成后补画悬浮货箱（朝北、朝东、朝西时货箱在身体前方或侧面，需要画在小人上层）。</summary>
        public static void DrawCarryPodOverlay(Pawn pawn, Vector3 basePos)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || Find.CurrentMap != pawn.Map) return;
            Rot4 rot = pawn.Rotation;
            if (rot == Rot4.South) return;
            if (pawn.health == null || pawn.health.hediffSet == null || IsGearHidden(pawn)) return;

            HediffComp_GearSlots comp = null;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] == null || hediffs[i].def != TVDefOf.TV_Hediff_GearSlots) continue;
                comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                break;
            }
            if (comp == null || comp.slots == null) return;

            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null || equipped.def != TVDefOf.TV_Hediff_CarryRack) continue;

                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) return;

                float ticks = GenTicks.TicksAbs;
                float phase = (ticks + pawn.thingIDNumber * 71f) / HoverPeriodTicks * Mathf.PI * 2f;
                float bob = Mathf.Sin(phase) * HoverBobAmplitude;
                Vector3 carryPos = CarryPos(basePos, rot, bob);
                string suffix = rot == Rot4.North ? "North" : rot == Rot4.West ? "West" : rot == Rot4.East ? "East" : "South";
                Graphic custom = GetCustomGraphic("TV/TV_Equip_CarryRack_" + suffix, CarryScale);
                if (custom != null)
                {
                    custom.DrawFromDef(carryPos, Rot4.North, itemDef, 0f);
                }
                else
                {
                    DrawScaled(itemDef, carryPos, CarryScale);
                }
                return;
            }
        }

        private static void DrawRing(Pawn pawn, Vector3 basePos, float bob, float ticks, List<RenderItem> items, ref int order,
            bool hasResearch, bool hasIndustry, bool hasFarming, bool hasChores, bool hasCare, bool hasRecovery, bool fieldDrawn)
        {
            float baseAngle = (ticks / RingPeriodTicks + pawn.thingIDNumber * 0.137f) * Mathf.PI * 2f;
            ThingDef research = ItemForHediff(TVDefOf.TV_Hediff_SuiteResearch);
            ThingDef industry = ItemForHediff(TVDefOf.TV_Hediff_SuiteIndustry);
            ThingDef farming = ItemForHediff(TVDefOf.TV_Hediff_SuiteFarming);
            ThingDef chores = ItemForHediff(TVDefOf.TV_Hediff_SuiteChores);
            ThingDef care = ItemForHediff(TVDefOf.TV_Hediff_CareKit);
            ThingDef recovery = ItemForHediff(TVDefOf.TV_Hediff_SuiteRecovery);
            ThingDef field = ItemForHediff(TVDefOf.TV_Hediff_FieldProjector);

            for (int unit = 0; unit < 4; unit++)
            {
                float angle = baseAngle + unit * (Mathf.PI * 2f / 4f);
                float cx = basePos.x + Mathf.Cos(angle) * RingRadiusX;
                float cz = basePos.z + RingCenterZ + Mathf.Sin(angle) * RingRadiusZ;
                float cy = basePos.y + bob + Mathf.Sin(angle) * 0.04f;
                float depth = cz;

                if (unit == (int)AuxUnit.ResearchIndustry)
                {
                    AddPairRingItem(items, ref order, research, hasResearch, industry, hasIndustry, basePos, cx, cy, cz, depth);
                }
                else if (unit == (int)AuxUnit.FarmingChores)
                {
                    AddPairRingItem(items, ref order, farming, hasFarming, chores, hasChores, basePos, cx, cy, cz, depth);
                }
                else if (unit == (int)AuxUnit.CareRecovery)
                {
                    AddPairRingItem(items, ref order, care, hasCare, recovery, hasRecovery, basePos, cx, cy, cz, depth);
                }
                else if (fieldDrawn && field != null && field.graphic != null)
                {
                    Vector3 pos = new Vector3(cx, cy, cz);
                    AddItem(items, ref order, depth, pos, field, ProjectorScale, null);
                }
            }
        }

        private static void AddPairRingItem(List<RenderItem> items, ref int order,
            ThingDef leftDef, bool hasLeft, ThingDef rightDef, bool hasRight,
            Vector3 basePos, float cx, float cy, float cz, float depth)
        {
            if (hasLeft && leftDef != null && leftDef.graphic != null)
            {
                Vector3 pos = new Vector3(cx - RingPairHalfSpacing, cy, cz);
                AddItem(items, ref order, depth, pos, leftDef, AuxScale, null);
            }
            if (hasRight && rightDef != null && rightDef.graphic != null)
            {
                Vector3 pos = new Vector3(cx + RingPairHalfSpacing, cy, cz);
                AddItem(items, ref order, depth, pos, rightDef, AuxScale, null);
            }
        }

        private static ThingDef ItemForHediff(HediffDef def)
        {
            return def != null ? TVGearRegistry.ItemFor(def) : null;
        }

        private static void AddItem(List<RenderItem> items, ref int order, float depth, Vector3 pos, ThingDef itemDef, float scale, string customTexPath)
        {
            RenderItem item = new RenderItem();
            item.depth = depth;
            item.order = order++;
            item.pos = pos;
            item.itemDef = itemDef;
            item.scale = scale;
            item.customTexPath = customTexPath;
            items.Add(item);
        }

        /// <summary>货箱按朝向悬浮在背后，参考原版背包护具的四向偏移。</summary>
        private static Vector3 CarryPos(Vector3 basePos, Rot4 rot, float bob)
        {
            float xOffset;
            float zOffset;
            if (rot == Rot4.East)
            {
                xOffset = -0.10f;
                zOffset = 0.02f;
            }
            else if (rot == Rot4.West)
            {
                xOffset = 0.10f;
                zOffset = 0.02f;
            }
            else if (rot == Rot4.North)
            {
                xOffset = 0f;
                zOffset = -0.08f;
            }
            else
            {
                xOffset = 0f;
                zOffset = 0.06f;
            }
            return new Vector3(basePos.x + xOffset, basePos.y + 0.55f + bob * 0.4f, basePos.z + zOffset);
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

        private static Graphic GetCustomGraphic(string texPath, float scale)
        {
            if (string.IsNullOrEmpty(texPath)) return null;
            string key = texPath + "|" + scale.ToString("F2");
            Graphic cached;
            if (ScaledGraphics.TryGetValue(key, out cached) && cached != null) return cached;
            if (ContentFinder<Texture2D>.Get(texPath, false) == null) return null;
            Graphic baseGraphic = GraphicDatabase.Get<Graphic_Single>(texPath, ShaderDatabase.Transparent);
            if (baseGraphic == null) return null;
            Graphic graphic = baseGraphic.GetCopy(baseGraphic.drawSize * scale);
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
    }
}
