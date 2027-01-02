using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备绘制层。常驻悬浮件都在小人图层之下，睡眠、卧床或倒地时护理与康复套件改由 RenderPawnAt 后置补画在小人图层之前。
    /// 悬浮推进单元以脚下圆盘贴脚并跟随悬浮，货箱按朝向悬浮在背后，电磁打击臂在右手、斩击臂在左手，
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
        private const float WingZOffset = 0.08f;
        private const float WingSideXOffset = 0.32f;
        // 小人立姿贴图1格高，脚底约在 DrawPos.z - 0.44；圆盘顶面略高于中心，中心放在 -0.70 让顶面对齐脚底
        private const float FlightZOffset = 0.70f;

        // 身后辅助环：四个单元沿椭圆轨道均匀绕圈，整圈都在小人身后
        private const float RingPeriodTicks = 600f;
        private const float RingCenterZ = 0.50f;
        private const float RingRadiusX = 0.90f;
        private const float RingRadiusZ = 0.30f;
        private const float RingPairHalfSpacing = 0.13867f;

        private const float FunnelBoxX = 0.46f;
        private const float CoverBoxX = -0.46f;
        private const float BigBoxY = 0.56f;
        private const float BigBoxZ = 0.20f;
        private const float BigArmX = 0.95f;
        private const float BigArmY = 0.58f;
        private const float BigArmZ = 0.06f;
        private const float ArmAngle = 7f;
        private const float BoxAngle = 5f;
        // 侧面视角：只显示朝向镜头一侧的战斗臂，位置在身侧略靠后；两根柱子都收到身后并前后错开
        private const float SideArmRearOffset = 0.42f;
        private const float SideArmNearOffset = -0.10f;
        private const float SideColumnNearBack = 0.78f;
        private const float SideColumnFarBack = 1.28f;

        private static readonly List<RenderItem> RenderItems = new List<RenderItem>(16);
        private static readonly Dictionary<ThingDef, Dictionary<int, Graphic>> ScaledDefGraphics = new Dictionary<ThingDef, Dictionary<int, Graphic>>();
        private static readonly Dictionary<CustomGraphicKey, Graphic> CustomGraphics = new Dictionary<CustomGraphicKey, Graphic>();
        private static Material fxGlowMat;

        private enum AuxUnit
        {
            ResearchIndustry = 0,
            FarmingChores = 1,
            CareRecovery = 2,
            FieldProjector = 3,
        }

        private struct CustomGraphicKey : IEquatable<CustomGraphicKey>
        {
            public string texPath;
            public int scale;
            public string shaderName;

            public bool Equals(CustomGraphicKey other)
            {
                return scale == other.scale
                    && string.Equals(texPath, other.texPath, StringComparison.Ordinal)
                    && string.Equals(shaderName, other.shaderName, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is CustomGraphicKey && Equals((CustomGraphicKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = texPath != null ? StringComparer.Ordinal.GetHashCode(texPath) : 0;
                    hash = hash * 397 ^ scale;
                    hash = hash * 397 ^ (shaderName != null ? StringComparer.Ordinal.GetHashCode(shaderName) : 0);
                    return hash;
                }
            }
        }

        private struct RenderItem
        {
            public float depth;
            public int order;
            public Vector3 pos;
            public ThingDef itemDef;
            public float scale;
            public string customTexPath;
            public float rotation;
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
            if (pawn != null && pawn.health != null && pawn.health.hediffSet != null
                && pawn.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_RailPistol) == null
                && pawn.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_StrikeFreedom) != null)
            {
                return new Vector3(b.x, b.y + BigBoxY, b.z + 0.16f);
            }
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
            HediffComp_GearSlots comp = FindGearSlotsComp(pawn);
            if (comp == null || comp.slots == null) return;
            if (IsGearHidden(pawn)) return;
            // 睡眠、卧床或倒地时只保留护理与康复套件，并由 RenderPawnAt 后置补画到小人图层之前
            if (IsRestingOrSleeping(pawn)) return;

            int count = comp.slots.Count;
            if (count <= 0) return;

            float ticks = GenTicks.TicksAbs;
            float bob = BobFor(pawn, ticks, 0, HoverPeriodTicks, HoverBobAmplitude);
            Rot4 rot = pawn.Rotation;

            bool carryDrawn = false;
            bool fieldDrawn = false;
            bool hasResearch = false, hasIndustry = false, hasFarming = false, hasChores = false;
            bool hasCare = false, hasRecovery = false;
            List<HediffDef> fallbackAux = null;

            List<RenderItem> items = RenderItems;
            items.Clear();
            int order = 0;

            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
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

                if (HediffComp_GearSlots.IsWingGear(equipped.def))
                {
                    // 朝北（背面）且在地图上时由 RenderPawnAt 后置补画在小人图层之上；其余朝向与飞行中画在小人图层之下
                    if (rot == Rot4.North && pawn.Spawned) continue;
                    Vector3 wingPos = WingPos(basePos, rot, bob);
                    // depth 加大以保证正面与侧面在底层列表中最先绘制，严格处于最底层
                    AddItem(items, ref order, wingPos.z + 10f, wingPos, itemDef, TacticalVestSettings.WingScale, WingTexPath(itemDef, rot));
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_CarryRack)
                {
                    if (carryDrawn) continue;
                    carryDrawn = true;
                    // 正面不显示货箱，避免挡住小人头部；侧面与朝北货箱改由 RenderPawnAt 后置补画，未落地时保留基础层兜底
                    if (rot == Rot4.South) continue;
                    if ((rot == Rot4.North || rot == Rot4.East || rot == Rot4.West) && pawn.Spawned) continue;
                    Vector3 carryPos = CarryPos(basePos, rot, BobFor(pawn, ticks, 0, HoverPeriodTicks, HoverBobAmplitude));
                    AddItem(items, ref order, carryPos.z, carryPos, itemDef, CarryScale, CarryTexPath(rot));
                    continue;
                }

                if (equipped.def == TVDefOf.TV_Hediff_FieldProjector)
                {
                    fieldDrawn = true;
                    continue;
                }

                // 两根柱子和两只战斗臂改由 RenderPawnAt 后置补画，按朝向控制前后层级
                if (equipped.def == TVDefOf.TV_Hediff_CoverProjector) continue;
                if (equipped.def == TVDefOf.TV_Hediff_BladeArm || equipped.def == TVDefOf.TV_Hediff_EMPArm) continue;
                if (HediffComp_GearSlots.IsFunnelGear(equipped.def)) continue;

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
                    custom = GetCustomGraphic(item.customTexPath, item.scale, item.itemDef != null && item.itemDef.graphic != null ? item.itemDef.graphic.Shader : null);
                }
                QualityCategory quality = QualityFor(pawn, item.itemDef);
                if (custom != null)
                {
                    custom.DrawFromDef(item.pos, Rot4.North, item.itemDef, item.rotation);
                    TVQualityGlow.DrawOverlay(custom, item.pos, item.rotation, quality);
                }
                else
                {
                    DrawScaled(item.itemDef, item.pos, item.scale, item.rotation, quality);
                }
            }
        }

        private static QualityCategory QualityFor(Pawn pawn, ThingDef itemDef)
        {
            if (pawn == null || itemDef == null) return QualityCategory.Normal;
            HediffComp_GearSlots comp = FindGearSlotsComp(pawn);
            if (comp == null || comp.slots == null) return QualityCategory.Normal;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || !slot.showFloating) continue;
                Hediff hediff = slot.EquipHediff;
                if (hediff == null) continue;
                if (TVGearRegistry.ItemFor(hediff.def) != itemDef) continue;
                HediffComp_TVGearQuality quality = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
                if (quality != null) return quality.quality;
            }
            return QualityCategory.Normal;
        }

        /// <summary>小人渲染完成后补画主要悬浮件：朝北时柱子最高并遮住货箱，侧面货箱处于最底层，所有朝向两臂最前；休息时改画护理与康复套件。</summary>
        public static void DrawCarryPodOverlay(Pawn pawn, Vector3 basePos)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || Find.CurrentMap != pawn.Map) return;
            if (pawn.health == null || pawn.health.hediffSet == null) return;
            HediffComp_GearSlots comp = FindGearSlotsComp(pawn);
            if (comp == null || comp.slots == null) return;
            if (IsGearHidden(pawn)) return;
            if (IsRestingOrSleeping(pawn))
            {
                DrawRestingCareOverlay(pawn, basePos);
                return;
            }

            Rot4 rot = pawn.Rotation;
            if (rot == Rot4.North)
            {
                // 背面：两臂、货箱、两根柱子依次绘制，翅膀最后绘制处于最顶层遮住其他悬浮件
                DrawArmsOverlay(pawn, basePos, comp);
                DrawCarryOverlay(pawn, basePos, comp, rot);
                DrawColumnsOverlay(pawn, basePos, comp);
                DrawWingsOverlay(pawn, basePos, comp, rot);
            }
            else
            {
                // 侧面：货箱先画处于最底层，不会遮住柱子和两臂；正面与侧面两臂仍然最后画
                if (rot == Rot4.East || rot == Rot4.West)
                {
                    DrawCarryOverlay(pawn, basePos, comp, rot);
                }
                DrawColumnsOverlay(pawn, basePos, comp);
                DrawArmsOverlay(pawn, basePos, comp);
            }
        }

        private static void DrawArmsOverlay(Pawn pawn, Vector3 basePos, HediffComp_GearSlots comp)
        {
            float ticks = GenTicks.TicksAbs;
            Rot4 rot = pawn.Rotation;
            bool bladeDrawn = false;
            bool empDrawn = false;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;

                if (equipped.def == TVDefOf.TV_Hediff_BladeArm && !bladeDrawn)
                {
                    bladeDrawn = true;
                    // 斩击臂是左手：朝东时镜头看到右侧（电磁打击臂），左侧斩击臂藏在背后不绘制
                    if (rot == Rot4.East) continue;
                    HediffComp_ArmWeapon armComp = FindArmComp(pawn, TVDefOf.TV_Hediff_BladeArm);
                    if (armComp != null && armComp.Swinging)
                    {
                        DrawArmSwing(pawn, basePos, armComp, true);
                    }
                    else
                    {
                        ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                        if (itemDef == null || itemDef.graphic == null) continue;
                        float bob = BobFor(pawn, ticks, 0, 112f, 0.05f);
                        float sway = Mathf.Sin((ticks + pawn.thingIDNumber * 31f) / 96f * Mathf.PI * 2f) * 2.5f;
                        Vector3 armPos = ArmPosition(pawn, basePos, true, bob);
                        DrawArmGraphic(pawn, itemDef, true, armPos, BigArmScale, ArmAngle + sway);
                    }
                }
                else if (equipped.def == TVDefOf.TV_Hediff_EMPArm && !empDrawn)
                {
                    empDrawn = true;
                    // 电磁打击臂是右手：朝西时镜头看到左侧（斩击臂），右侧电磁打击臂藏在背后不绘制
                    if (rot == Rot4.West) continue;
                    HediffComp_ArmWeapon armComp = FindArmComp(pawn, TVDefOf.TV_Hediff_EMPArm);
                    if (armComp != null && armComp.Swinging)
                    {
                        DrawArmSwing(pawn, basePos, armComp, false);
                    }
                    else
                    {
                        ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                        if (itemDef == null || itemDef.graphic == null) continue;
                        float bob = BobFor(pawn, ticks, 47, 134f, 0.055f);
                        float sway = Mathf.Sin((ticks + pawn.thingIDNumber * 67f) / 118f * Mathf.PI * 2f) * 2.5f;
                        Vector3 armPos = ArmPosition(pawn, basePos, false, bob);
                        DrawArmGraphic(pawn, itemDef, false, armPos, BigArmScale, -ArmAngle - sway);
                    }
                }
            }
        }

        /// <summary>侧面与背面绘制专用贴图：朝东看见右手电磁打击臂，朝西看见左手斩击臂，朝北使用左右镜像的背面贴图。</summary>
        private static void DrawArmGraphic(Pawn pawn, ThingDef itemDef, bool isBlade, Vector3 pos, float scale, float rotation)
        {
            Rot4 rot = pawn != null ? pawn.Rotation : Rot4.South;
            string sideTex = null;
            bool northMirror = rot == Rot4.North;
            if (rot == Rot4.East && !isBlade) sideTex = "TV/TV_Equip_EMPArm_East";
            else if (rot == Rot4.West && isBlade) sideTex = "TV/TV_Equip_BladeArm_West";
            else if (northMirror) sideTex = isBlade ? "TV/TV_Equip_BladeArm_North" : "TV/TV_Equip_EMPArm_North";
            float drawRotation = northMirror ? -rotation : rotation;
            if (sideTex != null)
            {
                Graphic custom = GetCustomGraphic(sideTex, scale, itemDef != null && itemDef.graphic != null ? itemDef.graphic.Shader : null);
                QualityCategory quality = QualityFor(pawn, itemDef);
                if (custom != null)
                {
                    custom.DrawFromDef(pos, Rot4.North, itemDef, drawRotation);
                    TVQualityGlow.DrawOverlay(custom, pos, drawRotation, quality);
                    return;
                }
            }
            DrawScaled(itemDef, pos, scale, drawRotation, QualityFor(pawn, itemDef));
        }

        private static Vector3 ArmPosition(Pawn pawn, Vector3 basePos, bool isBlade, float bob)
        {
            Rot4 rot = pawn != null ? pawn.Rotation : Rot4.South;
            if (rot == Rot4.East)
            {
                return new Vector3(basePos.x - SideArmRearOffset, basePos.y + BigArmY + bob, basePos.z + SideArmNearOffset);
            }
            if (rot == Rot4.West)
            {
                return new Vector3(basePos.x + SideArmRearOffset, basePos.y + BigArmY + bob, basePos.z + SideArmNearOffset);
            }
            // 正面朝南时镜头看到小人正面，斩击臂（左手）在屏幕右侧；朝北从背后看，电磁打击臂（右手）在屏幕右侧
            bool bladeOnRight = rot != Rot4.North;
            return new Vector3(basePos.x + ((isBlade == bladeOnRight) ? BigArmX : -BigArmX), basePos.y + BigArmY + bob, basePos.z + BigArmZ);
        }

        private static void DrawColumnsOverlay(Pawn pawn, Vector3 basePos, HediffComp_GearSlots comp)
        {
            float ticks = GenTicks.TicksAbs;
            bool coverDrawn = false;
            bool funnelDrawn = false;
            bool sideView = pawn.Rotation == Rot4.East || pawn.Rotation == Rot4.West;
            // 侧面时两根柱子都在身后，共用同一浮沉、同一摆动与同一倾角，只靠水平位置分开
            float sideBob = BobFor(pawn, ticks, 128, 136f, 0.05f);
            float sideSway = Mathf.Sin((ticks + pawn.thingIDNumber * 53f) / 150f * Mathf.PI * 2f) * 2f;
            float sideRotation = BoxAngle + sideSway;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;

                if (equipped.def == TVDefOf.TV_Hediff_CoverProjector && !coverDrawn)
                {
                    coverDrawn = true;
                    ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                    if (itemDef == null || itemDef.graphic == null) continue;
                    float bob = sideView ? sideBob : BobFor(pawn, ticks, 160, 128f, 0.05f);
                    float sway = sideView ? sideSway : Mathf.Sin((ticks + pawn.thingIDNumber * 53f) / 150f * Mathf.PI * 2f) * 2f;
                    Vector3 pos = ColumnPosition(pawn, basePos, true, bob);
                    DrawScaled(itemDef, pos, BigBoxScale, sideView ? sideRotation : -BoxAngle - sway, QualityFor(pawn, itemDef));
                }
                else if (HediffComp_GearSlots.IsFunnelGear(equipped.def) && !funnelDrawn)
                {
                    funnelDrawn = true;
                    ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                    if (itemDef == null || itemDef.graphic == null) continue;
                    float bob = sideView ? sideBob : BobFor(pawn, ticks, 95, 140f, 0.05f);
                    float sway = sideView ? sideSway : Mathf.Sin((ticks + pawn.thingIDNumber * 43f) / 132f * Mathf.PI * 2f) * 2f;
                    Vector3 pos = ColumnPosition(pawn, basePos, false, bob);
                    DrawScaled(itemDef, pos, BigBoxScale, sideView ? sideRotation : BoxAngle + sway, QualityFor(pawn, itemDef));
                }
            }
        }

        private static Vector3 ColumnPosition(Pawn pawn, Vector3 basePos, bool isCover, float bob)
        {
            Rot4 rot = pawn != null ? pawn.Rotation : Rot4.South;
            if (rot == Rot4.East || rot == Rot4.West)
            {
                // 侧面时两根柱子都移到身后，只沿水平前后错开，纵向高度完全一致
                float dir = rot == Rot4.East ? -1f : 1f;
                float rearX = dir * (isCover ? SideColumnNearBack : SideColumnFarBack);
                return new Vector3(basePos.x + rearX, basePos.y + BigBoxY + bob, basePos.z);
            }
            return new Vector3(basePos.x + (isCover ? CoverBoxX : FunnelBoxX), basePos.y + BigBoxY + bob, basePos.z + BigBoxZ);
        }

        private static Vector3 WingPos(Vector3 basePos, Rot4 rot, float bob)
        {
            float xOff = 0f;
            if (rot == Rot4.East) xOff = -WingSideXOffset;
            else if (rot == Rot4.West) xOff = WingSideXOffset;
            // 朝北（背面）时 y 轴抬高到所有悬浮件（货箱、柱子、双臂、小人）之上，确保翅膀在最顶层压住其余图层
            float yOff = rot == Rot4.North ? 0.90f : 0f;
            return new Vector3(basePos.x + xOff, basePos.y + yOff + bob * 0.4f, basePos.z + WingZOffset);
        }

        private static string WingTexPath(ThingDef itemDef, Rot4 rot)
        {
            if (itemDef == null || itemDef.graphicData == null) return null;
            string baseTex = itemDef.graphicData.texPath;
            if (string.IsNullOrEmpty(baseTex)) return null;
            if (rot == Rot4.East) return baseTex + "_East";
            if (rot == Rot4.West) return baseTex + "_West";
            return baseTex;
        }

        private static void DrawWingsOverlay(Pawn pawn, Vector3 basePos, HediffComp_GearSlots comp, Rot4 rot)
        {
            float ticks = GenTicks.TicksAbs;
            float bob = BobFor(pawn, ticks, 0, HoverPeriodTicks, HoverBobAmplitude);
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null || !HediffComp_GearSlots.IsWingGear(equipped.def)) continue;

                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) return;
                Vector3 wingPos = WingPos(basePos, rot, bob);
                string texPath = WingTexPath(itemDef, rot);
                float wingScale = TacticalVestSettings.WingScale;
                Graphic custom = !string.IsNullOrEmpty(texPath)
                    ? GetCustomGraphic(texPath, wingScale, itemDef.graphic.Shader)
                    : null;
                QualityCategory wingQuality = QualityFor(pawn, itemDef);
                if (custom != null)
                {
                    custom.DrawFromDef(wingPos, Rot4.North, itemDef, 0f);
                    TVQualityGlow.DrawOverlay(custom, wingPos, 0f, wingQuality);
                }
                else
                {
                    DrawScaled(itemDef, wingPos, wingScale, 0f, wingQuality);
                }
                return;
            }
        }

        private static void DrawCarryOverlay(Pawn pawn, Vector3 basePos, HediffComp_GearSlots comp, Rot4 rot)
        {
            float ticks = GenTicks.TicksAbs;
            float bob = BobFor(pawn, ticks, 0, HoverPeriodTicks, HoverBobAmplitude);
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null || equipped.def != TVDefOf.TV_Hediff_CarryRack) continue;

                ThingDef itemDef = TVGearRegistry.ItemFor(equipped.def);
                if (itemDef == null || itemDef.graphic == null) return;
                Vector3 carryPos = CarryPos(basePos, rot, bob);
                Graphic custom = GetCustomGraphic(CarryTexPath(rot), CarryScale, itemDef.graphic.Shader);
                QualityCategory carryQuality = QualityFor(pawn, itemDef);
                if (custom != null)
                {
                    custom.DrawFromDef(carryPos, Rot4.North, itemDef, 0f);
                    TVQualityGlow.DrawOverlay(custom, carryPos, 0f, carryQuality);
                }
                else
                {
                    DrawScaled(itemDef, carryPos, CarryScale, 0f, carryQuality);
                }
                return;
            }
        }

        /// <summary>睡眠、卧床或倒地时，在小人图层之前绘制仍持续生效的护理与康复套件。</summary>
        private static void DrawRestingCareOverlay(Pawn pawn, Vector3 basePos)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || Find.CurrentMap != pawn.Map) return;
            if (pawn.health == null || pawn.health.hediffSet == null || IsGearHidden(pawn)) return;

            HediffComp_GearSlots comp = FindGearSlotsComp(pawn);
            if (comp == null || comp.slots == null) return;

            bool hasCare = false;
            bool hasRecovery = false;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot == null || slot.IsEmpty || !slot.showFloating) continue;
                Hediff equipped = slot.EquipHediff;
                if (equipped == null) continue;
                if (equipped.def == TVDefOf.TV_Hediff_CareKit) hasCare = true;
                else if (equipped.def == TVDefOf.TV_Hediff_SuiteRecovery) hasRecovery = true;
            }
            if (!hasCare && !hasRecovery) return;

            float ticks = GenTicks.TicksAbs;
            float bob = BobFor(pawn, ticks, 0, HoverPeriodTicks, HoverBobAmplitude);
            float baseAngle = (ticks / RingPeriodTicks + pawn.thingIDNumber * 0.137f) * Mathf.PI * 2f;
            float angle = baseAngle + (int)AuxUnit.CareRecovery * (Mathf.PI * 2f / 4f);
            float cx = basePos.x + Mathf.Cos(angle) * RingRadiusX;
            float cz = basePos.z + RingCenterZ + Mathf.Sin(angle) * RingRadiusZ;
            float cy = basePos.y + bob + Mathf.Sin(angle) * 0.04f;

            if (hasCare)
            {
                ThingDef care = ItemForHediff(TVDefOf.TV_Hediff_CareKit);
                if (care != null && care.graphic != null)
                {
                    DrawScaled(care, new Vector3(cx - RingPairHalfSpacing, cy, cz), AuxScale, 0f, QualityFor(pawn, care));
                }
            }
            if (hasRecovery)
            {
                ThingDef recovery = ItemForHediff(TVDefOf.TV_Hediff_SuiteRecovery);
                if (recovery != null && recovery.graphic != null)
                {
                    DrawScaled(recovery, new Vector3(cx + RingPairHalfSpacing, cy, cz), AuxScale, 0f, QualityFor(pawn, recovery));
                }
            }
        }

        private static HediffComp_GearSlots FindGearSlotsComp(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return null;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff == null || hediff.def != TVDefOf.TV_Hediff_GearSlots) continue;
                return HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff);
            }
            return null;
        }

        private static HediffComp_ArmWeapon FindArmComp(Pawn pawn, HediffDef def)
        {
            if (pawn == null || def == null || pawn.health == null || pawn.health.hediffSet == null) return null;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null || h.def != def) continue;
                return HediffUtility.TryGetComp<HediffComp_ArmWeapon>(h);
            }
            return null;
        }

        private static void DrawArmSwing(Pawn pawn, Vector3 basePos, HediffComp_ArmWeapon comp, bool isBlade)
        {
            float p = Mathf.Clamp01(comp.SwingProgress);
            float fly = ArmFlyCurve(p);
            float fx = Mathf.Clamp01(fly);
            float ticks = GenTicks.TicksAbs;
            float bob = isBlade ? BobFor(pawn, ticks, 0, 112f, 0.05f) : BobFor(pawn, ticks, 47, 134f, 0.055f);
            Vector3 armPos = ArmPosition(pawn, basePos, isBlade, bob);
            Vector3 target = comp.swingTarget + new Vector3(0f, 0.42f, 0f);

            Vector3 flat = new Vector3(target.x - armPos.x, 0f, target.z - armPos.z);
            Vector3 dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : new Vector3(0f, 0f, 1f);
            // 战斗臂沿目标方向飞出攻击再收回，飞行距离略短于目标距离，避免整臂盖住目标中心
            float flyDist = Mathf.Max(0f, flat.magnitude - 0.35f);
            Vector3 flight = dir * (fly * flyDist);
            float flyHeight = Mathf.Clamp01(fly);
            Vector3 drawPos = new Vector3(
                armPos.x + flight.x,
                Mathf.Lerp(armPos.y, target.y, flyHeight),
                armPos.z + flight.z);
            float baseAngle = isBlade ? ArmAngle : -ArmAngle;
            float rotation = baseAngle + fly * (isBlade ? -64f : 34f);
            float armScale = BigArmScale * (1f + (isBlade ? 0.04f : 0.07f) * fx);
            ThingDef armDef = TVGearRegistry.ItemFor(isBlade ? TVDefOf.TV_Hediff_BladeArm : TVDefOf.TV_Hediff_EMPArm);
            if (armDef != null && armDef.graphic != null)
            {
                DrawArmGraphic(pawn, armDef, isBlade, drawPos, armScale, rotation);
            }

            Vector3 targetWorld = target;
            if (isBlade)
            {
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
                float half = 0.42f + 0.14f * fx;
                float width = 0.035f + 0.045f * fx;
                Vector3 from = targetWorld - perp * half - dir * 0.08f;
                Vector3 to = targetWorld + perp * half + dir * 0.02f;
                DrawFxLine(from, to, width * 2.6f, new Color(0.18f, 0.88f, 1f, 0.55f * fx));
                DrawFxLine(from, to, width, new Color(0.88f, 1f, 1f, 0.95f * fx));
                Vector3 from2 = targetWorld - perp * half * 0.6f + dir * 0.16f;
                Vector3 to2 = targetWorld + perp * half * 0.6f + dir * 0.24f;
                DrawFxLine(from2, to2, width * 0.7f, new Color(0.88f, 1f, 1f, 0.75f * fx));
            }
            else
            {
                float size = 0.18f + 0.32f * fx;
                Vector3[] dirs = new[]
                {
                    new Vector3(1f, 0f, 1f).normalized,
                    new Vector3(1f, 0f, -1f).normalized,
                };
                for (int i = 0; i < dirs.Length; i++)
                {
                    Vector3 a = targetWorld - dirs[i] * size;
                    Vector3 b = targetWorld + dirs[i] * size;
                    DrawFxLine(a, b, 0.10f * fx + 0.025f, new Color(0.20f, 0.88f, 1f, 0.55f * fx));
                    DrawFxLine(a, b, 0.035f * fx + 0.01f, new Color(0.88f, 1f, 1f, 0.90f * fx));
                }
                float ringSize = size * 1.1f;
                Vector3 top = targetWorld + new Vector3(0f, ringSize, 0f);
                Vector3 bottom = targetWorld + new Vector3(0f, -ringSize, 0f);
                DrawFxLine(top, bottom, 0.07f * fx + 0.02f, new Color(0.20f, 0.80f, 1f, 0.5f * fx));
            }

            // 命中瞬间在目标处叠加一次白芯爆闪，强化打击感
            float impact = p > 0.40f && p < 0.68f ? Mathf.Sin((p - 0.40f) / 0.28f * Mathf.PI) : 0f;
            if (impact > 0.01f)
            {
                float flash = 0.12f + 0.22f * impact;
                Vector3 d1 = new Vector3(1f, 0f, 1f).normalized;
                Vector3 d2 = new Vector3(1f, 0f, -1f).normalized;
                DrawFxLine(targetWorld - d1 * flash, targetWorld + d1 * flash, 0.06f * impact + 0.02f, new Color(0.88f, 1f, 1f, 0.9f * impact));
                DrawFxLine(targetWorld - d2 * flash, targetWorld + d2 * flash, 0.06f * impact + 0.02f, new Color(0.88f, 1f, 1f, 0.9f * impact));
            }
        }

        /// <summary>飞行曲线：先略微后收蓄力，再加速飞向目标，命中后平滑飞回原位。</summary>
        private static float ArmFlyCurve(float p)
        {
            p = Mathf.Clamp01(p);
            if (p < 0.14f)
            {
                float k = p / 0.14f;
                return -0.06f * (1f - (1f - k) * (1f - k));
            }
            if (p < 0.46f)
            {
                float k = (p - 0.14f) / 0.32f;
                return Mathf.Lerp(-0.06f, 1f, k * k);
            }
            float r = (p - 0.46f) / 0.54f;
            float s = r * r * (3f - 2f * r);
            return Mathf.Lerp(1f, 0f, s);
        }

        private static Material EnsureFxMaterial(ref Material mat, Color color)
        {
            if (mat == null)
            {
                mat = new Material(ShaderDatabase.Transparent);
                mat.color = color;
            }
            return mat;
        }

        private static void DrawFxLine(Vector3 from, Vector3 to, float width, Color color)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.01f || width <= 0.001f || color.a <= 0.001f) return;
            Vector3 center = (from + to) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            Material mat = EnsureFxMaterial(ref fxGlowMat, color);
            mat.color = color;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, rot, new Vector3(width, 1f, length)), mat, 0);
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

        private static void AddItem(List<RenderItem> items, ref int order, float depth, Vector3 pos, ThingDef itemDef, float scale, string customTexPath, float rotation = 0f)
        {
            items.Add(new RenderItem
            {
                depth = depth,
                order = order++,
                pos = pos,
                itemDef = itemDef,
                scale = scale,
                customTexPath = customTexPath,
                rotation = rotation
            });
        }

        private static string CarryTexPath(Rot4 rot)
        {
            if (rot == Rot4.North) return "TV/TV_Equip_CarryRack_North";
            if (rot == Rot4.West) return "TV/TV_Equip_CarryRack_West";
            if (rot == Rot4.East) return "TV/TV_Equip_CarryRack_East";
            return "TV/TV_Equip_CarryRack_South";
        }

        private static float BobFor(Pawn pawn, float ticks, int seed, float period, float amplitude)
        {
            float p = (ticks + pawn.thingIDNumber * 71f + seed) / period * Mathf.PI * 2f;
            return Mathf.Sin(p) * amplitude;
        }

        /// <summary>货箱按朝向贴在背后：四个朝向统一使用背面高度，正面不绘制，侧面与北面由后置 overlay 补画，未落地时保留基础层兜底。</summary>
        private static Vector3 CarryPos(Vector3 basePos, Rot4 rot, float bob)
        {
            float xOffset = 0f;
            float zOffset = -0.08f;
            float yOffset = 0.55f;
            if (rot == Rot4.East)
            {
                xOffset = -0.42f;
            }
            else if (rot == Rot4.West)
            {
                xOffset = 0.42f;
            }
            return new Vector3(basePos.x + xOffset, basePos.y + yOffset + bob * 0.4f, basePos.z + zOffset);
        }

        private static void DrawScaled(ThingDef itemDef, Vector3 pos, float scale, float rotation = 0f, QualityCategory quality = QualityCategory.Normal)
        {
            Graphic graphic = ScaledGraphic(itemDef, scale);
            if (graphic == null) return;
            graphic.DrawFromDef(pos, Rot4.North, itemDef, rotation);
            TVQualityGlow.DrawOverlay(graphic, pos, rotation, quality);
        }

        private static Graphic ScaledGraphic(ThingDef itemDef, float scale)
        {
            if (itemDef == null || itemDef.graphic == null) return null;
            int scaleKey = Mathf.RoundToInt(scale * 100f);
            Dictionary<int, Graphic> perDef;
            if (!ScaledDefGraphics.TryGetValue(itemDef, out perDef))
            {
                perDef = new Dictionary<int, Graphic>();
                ScaledDefGraphics[itemDef] = perDef;
            }
            Graphic cached;
            if (perDef.TryGetValue(scaleKey, out cached) && cached != null) return cached;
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
            perDef[scaleKey] = graphic;
            return graphic;
        }

        private static Graphic GetCustomGraphic(string texPath, float scale, Shader shader = null)
        {
            if (string.IsNullOrEmpty(texPath)) return null;
            Shader useShader = shader != null ? shader : ShaderDatabase.Cutout;
            CustomGraphicKey key = new CustomGraphicKey
            {
                texPath = texPath,
                scale = Mathf.RoundToInt(scale * 100f),
                shaderName = useShader.name
            };
            Graphic cached;
            if (CustomGraphics.TryGetValue(key, out cached) && cached != null) return cached;
            if (ContentFinder<Texture2D>.Get(texPath, false) == null) return null;
            Graphic baseGraphic = GraphicDatabase.Get<Graphic_Single>(texPath, useShader);
            if (baseGraphic == null) return null;
            Graphic graphic = baseGraphic.GetCopy(baseGraphic.drawSize * scale);
            CustomGraphics[key] = graphic;
            return graphic;
        }

        /// <summary>死亡、被搬运、游泳或洗澡等状态时隐藏悬浮装备。</summary>
        private static bool IsGearHidden(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.Dead || pawn.CarriedBy != null) return true;
            if (pawn.Swimming) return true;
            if (!ThingComp_GearVest.IsPawnGearVisible(pawn)) return true;
            return JobDefNameContains(pawn.CurJobDef, "bath", "shower", "wash");
        }

        /// <summary>倒地、卧床、睡觉或休息中。此时只显示仍持续生效的护理与康复套件。</summary>
        public static bool IsRestingOrSleeping(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.Downed) return true;
            if (PawnUtility.GetPosture(pawn) != PawnPosture.Standing) return true;
            if (pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep) return true;
            return JobDefNameContains(pawn.CurJobDef, "sleep", "rest", "laydown", "bed");
        }

        private static bool JobDefNameContains(JobDef jobDef, string a, string b = null, string c = null, string d = null)
        {
            if (jobDef == null || string.IsNullOrEmpty(jobDef.defName)) return false;
            string name = jobDef.defName;
            if (name.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (b != null && name.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (c != null && name.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (d != null && name.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
