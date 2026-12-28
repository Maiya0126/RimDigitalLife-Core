using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活睡眠舱：Building_Bed单铺位+原版CompTempControl温控gizmo+能源双模式+舱内环境模拟。
    /// 温控：接电网直供；未接电网或断电时消耗CompRefuelable营养燃料继续工作。
    /// 温度执行用GenTemperature.PushHeat（原版加热器/冷却器同款能量模型）。
    /// </summary>
    public class Building_LOHASDreamPod : Building_Bed
    {
        private CompTempControl tempControl;
        private CompPowerTrader powerTrader;
        private CompRefuelable refuelable;
        private Graphic closedLidGraphic;
        private bool lidClosed;

        private const string CLOSED_LID_TEX_PATH = "Things/Building/LOHAS/LOHAS_DreamPod_Closed";
        private const int CHECK_INTERVAL = 30;          // 每30tick执行一次温控
        private const float MAX_DEGREE_PER_CHECK = 1.5f; // 单次最多变化1.5℃，与原版空调效率同级
        // 每改变1℃对应的PushHeat能量（参考原版加热器 energyPerSecond 换算）
        private const float HEAT_PER_DEGREE = 21f;

        private static HediffDef podLifeSupportDef;
        private static HediffDef PodLifeSupportDef => podLifeSupportDef ?? (podLifeSupportDef = DefDatabase<HediffDef>.GetNamed("LOHAS_PodLifeSupport"));

        public CompTempControl TempControl => tempControl;

        /// <summary>空舱显示原透明舱盖图；有人入睡时切换为不透明闭合舱盖图。</summary>
        public override Graphic Graphic
        {
            get
            {
                if (Spawned && AnyOccupants)
                {
                    if (closedLidGraphic == null)
                    {
                        GraphicData data = def.graphicData;
                        Shader shader = data.shaderType?.Shader ?? ShaderDatabase.Cutout;
                        closedLidGraphic = GraphicDatabase.Get<Graphic_Multi>(CLOSED_LID_TEX_PATH, shader, data.drawSize, data.color, data.colorTwo, data);
                    }
                    return closedLidGraphic;
                }
                return base.Graphic;
            }
        }

        /// <summary>是否具备可用能源（电网或营养燃料），用于外圈呼吸灯。</summary>
        public bool HasEnergy => (powerTrader != null && powerTrader.PowerOn) || (refuelable != null && refuelable.HasFuel);

        /// <summary>舱内真空保护是否生效：奥德赛DLC真空环境，殖民者睡在通电的睡眠舱内。</summary>
        public static bool VacuumProtectionActive(Pawn pawn)
        {
            if (!ModsConfig.OdysseyActive || pawn == null || pawn.Dead || !pawn.Spawned)
            {
                return false;
            }
            if (!(pawn.CurrentBed() is Building_LOHASDreamPod pod) || !pod.HasEnergy)
            {
                return false;
            }
            return pawn.Position.GetVacuum(pawn.Map) >= 0.5f;
        }

        private void SyncVacuumProtection()
        {
            if (!ModsConfig.OdysseyActive)
            {
                return;
            }
            HediffDef def = PodLifeSupportDef;
            if (def == null)
            {
                return;
            }
            for (int i = 0; i < SleepingSlotsCount; i++)
            {
                Pawn occupant = GetCurOccupant(i);
                if (occupant == null)
                {
                    continue;
                }
                Hediff existing = occupant.health.hediffSet.GetFirstHediffOfDef(def);
                if (VacuumProtectionActive(occupant))
                {
                    if (existing == null)
                    {
                        occupant.health.AddHediff(def);
                    }
                }
                else if (existing != null)
                {
                    occupant.health.RemoveHediff(existing);
                }
            }
        }

        /// <summary>睡眠舱是否运行中（有能源且有人在内，或正在调节舱温），用于外圈呼吸灯。</summary>
        public bool IsOperating
        {
            get
            {
                bool hasEnergy = HasEnergy;
                if (!hasEnergy || !Spawned || Map == null)
                {
                    return false;
                }
                if (AnyOccupants)
                {
                    return true;
                }
                return tempControl != null && Mathf.Abs(tempControl.TargetTemperature - Position.GetTemperature(Map)) >= 0.5f;
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            tempControl = GetComp<CompTempControl>();
            powerTrader = GetComp<CompPowerTrader>();
            refuelable = GetComp<CompRefuelable>();
            lidClosed = AnyOccupants;
        }

        protected override void Tick()
        {
            base.Tick();
            bool closedNow = Spawned && AnyOccupants;
            if (closedNow != lidClosed)
            {
                lidClosed = closedNow;
                if (Spawned && Map != null)
                {
                    DirtyMapMesh(Map);
                }
            }
            if (!this.IsHashIntervalTick(CHECK_INTERVAL))
            {
                return;
            }
            SyncVacuumProtection();

            bool powered = powerTrader != null && powerTrader.PowerOn;
            if (!powered && refuelable != null && refuelable.HasFuel)
            {
                // 电网模式外的营养燃料模式：按温控工作量消耗营养
                float work = Mathf.Abs(tempControl.TargetTemperature - Position.GetTemperature(Map));
                if (work > 0.5f)
                {
                    refuelable.ConsumeFuel(CHECK_INTERVAL * 0.0002f);
                }
                powered = true;
            }

            if (powered && tempControl != null && PowerOnToWork())
            {
                ApplyTemperature();
            }
        }

        private bool PowerOnToWork()
        {
            if (powerTrader != null && !powerTrader.PowerOn && (refuelable == null || !refuelable.HasFuel))
            {
                return false;
            }
            return true;
        }

        private void ApplyTemperature()
        {
            float target = tempControl.TargetTemperature;
            float current = Position.GetTemperature(Map);
            float delta = target - current;
            if (Mathf.Abs(delta) < 0.05f)
            {
                return;
            }
            float change = Mathf.Clamp(delta, -MAX_DEGREE_PER_CHECK, MAX_DEGREE_PER_CHECK);
            GenTemperature.PushHeat(Position, Map, change * HEAT_PER_DEGREE);
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (tempControl != null)
            {
                text += "\n" + "TargetTemperature".Translate() + ": " + tempControl.TargetTemperature.ToStringTemperature("F0");
            }
            if (powerTrader == null || !powerTrader.PowerOn)
            {
                if (refuelable != null && refuelable.HasFuel)
                {
                    text += "\n" + "LOHAS_DreamPod_NutrientMode".Translate();
                }
                else if (refuelable != null)
                {
                    text += "\n" + "LOHAS_DreamPod_NoEnergy".Translate();
                }
            }
            return text;
        }
    }

    /// <summary>
    /// 舱体环境护理：居住者睡在舱内时，tick提供微弱疗养外的环境收益：
    /// 美观/空间/舒适类需求直改、装备护理（耐久恢复+劣化清除）。
    /// </summary>
    public class Comp_LOHASDreamPodCare : ThingComp
    {
        private const int CARE_INTERVAL = 250;
        private const float BEAUTY_NEED_PER_TICK = 0.02f;
        private const float SPACE_NEED_PER_TICK = 0.02f;
        private const float EQUIP_REPAIR_PER_TICK = 0.5f; // 每次恢复耐久点数

        private static NeedDef beautyDef;
        private static NeedDef roomSizeDef;
        private static NeedDef BeautyDef => beautyDef ?? (beautyDef = DefDatabase<NeedDef>.GetNamed("Beauty"));
        private static NeedDef RoomSizeDef => roomSizeDef ?? (roomSizeDef = DefDatabase<NeedDef>.GetNamed("RoomSize"));

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(CARE_INTERVAL))
            {
                return;
            }

            Building_Bed pod = parent as Building_Bed;
            if (pod == null)
            {
                return;
            }

            for (int i = 0; i < pod.SleepingSlotsCount; i++)
            {
                Pawn occupant = pod.GetCurOccupant(i);
                if (occupant != null)
                {
                    ApplyCare(occupant);
                }
            }
        }

        private void ApplyCare(Pawn pawn)
        {
            if (pawn.needs == null)
            {
                return;
            }

            // 环境需求直补（美观/空间，模拟虚拟房间的洁净环境收益）
            Need beauty = pawn.needs.TryGetNeed(BeautyDef);
            if (beauty != null)
            {
                beauty.CurLevel = Mathf.Min(beauty.MaxLevel, beauty.CurLevel + BEAUTY_NEED_PER_TICK);
            }
            Need space = pawn.needs.TryGetNeed(RoomSizeDef);
            if (space != null)
            {
                space.CurLevel = Mathf.Min(space.MaxLevel, space.CurLevel + SPACE_NEED_PER_TICK);
            }

            // 装备护理：穿戴装备恢复耐久
            if (pawn.apparel != null && pawn.apparel.WornApparel != null)
            {
                foreach (Apparel apparel in pawn.apparel.WornApparel)
                {
                    if (apparel.HitPoints < apparel.MaxHitPoints)
                    {
                        apparel.HitPoints = Mathf.Min(apparel.MaxHitPoints, apparel.HitPoints + (int)EQUIP_REPAIR_PER_TICK);
                    }                }
            }
        }
    }

    public class CompProperties_LOHASDreamPodCare : CompProperties
    {
        public CompProperties_LOHASDreamPodCare()
        {
            compClass = typeof(Comp_LOHASDreamPodCare);
        }
    }
}
