using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊中央处理设备（2x2）：Building_Storage定时扫描格上营养材料，
    /// 按质量换算灌进同电网储罐（参考Replimat Hopper，CC BY-SA 4.0）。带放料转化特效。
    /// </summary>
    public class Building_LOHASFoodProcessor : Building_Storage
    {
        private const int ScanInterval = 15;
        private const int ConsumeInterval = 5;
        private const int DematerializeDuration = 120;

        private CompPowerTrader powerComp;

        private int dematerializingTicks;

        private CompPowerTrader PowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());

        public override void Tick()
        {
            base.Tick();
            if (PowerComp == null || !PowerComp.PowerOn)
            {
                return;
            }
            if (Gen.IsHashIntervalTick(this, ScanInterval))
            {
                Thing food = Map.thingGrid.ThingsListAtFast(Position)
                    .FirstOrDefault(x => x.def.ingestible != null && x.def.ingestible.nutrition > 0f && settings.AllowedToAccept(x));
                if (food != null)
                {
                    float nutrition = food.def.ingestible.nutrition;
                    if (TanksOnNetwork(this).Sum(t => t.AmountCanAccept) >= nutrition
                        && Gen.IsHashIntervalTick(this, ConsumeInterval))
                    {
                        dematerializingTicks = DematerializeDuration;
                        food.stackCount--;
                        if (food.stackCount == 0)
                        {
                            food.Destroy();
                        }
                        float remaining = nutrition;
                        foreach (var tank in TanksOnNetwork(this).InRandomOrder())
                        {
                            if (remaining <= 0f) break;
                            float take = Math.Min(remaining, tank.AmountCanAccept);
                            remaining -= take;
                            tank.AddNutrition(take);
                        }
                    }
                }
            }
            if (dematerializingTicks > 0)
            {
                dematerializingTicks--;
                if (dematerializingTicks % 30 == 0 && Map != null)
                {
                    // 放料转化特效：营养粒子光效
                    MoteMaker.MakeStaticMote(Position, Map, ThingDefOf.Mote_Glow, 1.5f);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref dematerializingTicks, "dematerializingTicks", 0);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            float total = TanksOnNetwork(this).Sum(t => t.StoredNutrition);
            float max = TanksOnNetwork(this).Sum(t => t.StoredNutritionMax);
            string line = "LOHAS_Processor_NetworkNutrition".Translate(total.ToString("0.#"), max.ToString("0"));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }
}
