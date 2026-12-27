using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊中央处理设备（2x2）：Building_Storage定时扫描格上营养材料，
    /// 转化为本机内置营养值存储（大容量），同电网出餐终端共享取用。
    /// 参考Replimat Hopper/FeedTank合并简化（CC BY-SA 4.0）。
    /// </summary>
    public class Building_LOHASFoodProcessor : Building_Storage
    {
        private const int ScanInterval = 15;
        private const int ConsumeInterval = 5;
        private const int DematerializeDuration = 120;

        private float storedNutrition;

        private CompPowerTrader powerComp;

        private int dematerializingTicks;

        public float StoredNutrition => storedNutrition;

        public float StoredNutritionMax => 2000f;

        public float StoredNutritionPct => storedNutrition / StoredNutritionMax;

        public float AmountCanAccept => StoredNutritionMax - storedNutrition;

        public void AddNutrition(float amount)
        {
            storedNutrition = Math.Min(storedNutrition + amount, StoredNutritionMax);
        }

        public void DrawNutrition(float amount)
        {
            storedNutrition = Math.Max(storedNutrition - amount, 0f);
        }

        private CompPowerTrader PowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());

        public bool PoweredOn => PowerComp != null && PowerComp.PowerOn;

        /// <summary>枚举同电网在线的处理核心（仿Replimat GetTanks，CC BY-SA 4.0）。</summary>
        public static IEnumerable<Building_LOHASFoodProcessor> ProcessorsOnNetwork(Building b)
        {
            var net = b.GetComp<CompPower>()?.PowerNet;
            if (net?.Map == null)
            {
                yield break;
            }
            foreach (var t in net.Map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial))
            {
                if (t is Building_LOHASFoodProcessor p && p.PoweredOn
                    && p.GetComp<CompPower>()?.PowerNet == net)
                {
                    yield return p;
                }
            }
        }

        public static float NetworkNutrition(Building b)
        {
            return ProcessorsOnNetwork(b).Sum(p => p.StoredNutrition);
        }

        public static bool NetworkHasNutrition(Building b, float amount)
        {
            return NetworkNutrition(b) >= amount;
        }

        /// <summary>从同电网核心逐个扣营养（出餐终端调用）。</summary>
        public static void DrawNetworkNutrition(Building b, float amount)
        {
            foreach (var p in ProcessorsOnNetwork(b))
            {
                if (amount <= 0f)
                {
                    break;
                }
                float take = Math.Min(amount, p.StoredNutrition);
                p.DrawNutrition(take);
                amount -= take;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (PowerComp == null || !PowerComp.PowerOn)
            {
                return;
            }
            if (Gen.IsHashIntervalTick(this, ScanInterval))
            {
                Thing food = Map.thingGrid.ThingsListAtFast(Position)
                    .FirstOrDefault(x => x.def.ingestible != null && x.def.ingestible.CachedNutrition > 0f && settings.AllowedToAccept(x));
                if (food != null)
                {
                    float nutrition = food.def.ingestible.CachedNutrition;
                    if (AmountCanAccept >= nutrition && Gen.IsHashIntervalTick(this, ConsumeInterval))
                    {
                        dematerializingTicks = DematerializeDuration;
                        food.stackCount--;
                        if (food.stackCount == 0)
                        {
                            food.Destroy();
                        }
                        AddNutrition(nutrition);
                    }
                }
            }
            if (dematerializingTicks > 0)
            {
                dematerializingTicks--;
                if (dematerializingTicks % 30 == 0 && Map != null)
                {
                    // 放料转化特效：电火花效果器（原版Power_Cell_Sparks）
                    EffecterDef effecterDef = DefDatabase<EffecterDef>.GetNamed("Power_Cell_Sparks", errorOnFail: false);
                    if (effecterDef != null)
                    {
                        Effecter effecter = effecterDef.Spawn(Position, Map);
                        effecter.Cleanup();
                    }
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storedNutrition, "storedNutrition", 0f);
            Scribe_Values.Look(ref dematerializingTicks, "dematerializingTicks", 0);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "LOHAS_Processor_NutritionStored".Translate(storedNutrition.ToString("0.#"), StoredNutritionMax.ToString("0"));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }
}
