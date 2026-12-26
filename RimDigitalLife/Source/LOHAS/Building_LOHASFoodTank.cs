using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>乐活膳坊营养储罐：纯float营养值，同电网共享（参考Replimat FeedTank，CC BY-SA 4.0）。</summary>
    public class Building_LOHASFoodTank : Building
    {
        private float storedNutrition;

        private CompPowerTrader powerComp;

        public float StoredNutrition => storedNutrition;

        public float StoredNutritionMax => def.GetModExtension<LOHASFoodTankExtension>()?.nutritionCapacity ?? 500f;

        public float StoredNutritionPct => StoredNutritionMax <= 0f ? 0f : storedNutrition / StoredNutritionMax;

        public float AmountCanAccept => StoredNutritionMax - storedNutrition;

        private CompPower GetPowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());

        public bool PoweredOn => GetPowerComp != null && GetPowerComp.PowerOn;

        public void AddNutrition(float amount)
        {
            storedNutrition = Math.Min(storedNutrition + amount, StoredNutritionMax);
        }

        public void DrawNutrition(float amount)
        {
            storedNutrition = Math.Max(storedNutrition - amount, 0f);
        }

        public static IEnumerable<Building_LOHASFoodTank> TanksOnNetwork(Building b)
        {
            var power = b.GetComp<CompPower>();
            var net = power?.PowerNet;
            if (net?.Map == null) yield break;
            foreach (var t in net.Map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingPlayerMade))
            {
                if (t is Building_LOHASFoodTank tank && tank.PoweredOn
                    && tank.GetComp<CompPower>()?.PowerNet == net)
                {
                    yield return tank;
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storedNutrition, "storedNutrition", 0f);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "LOHAS_FoodTank_NutritionStored".Translate(storedNutrition.ToString("0.#"), StoredNutritionMax.ToString("0"));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }

    /// <summary>储罐容量ModExtension。</summary>
    public class LOHASFoodTankExtension : DefModExtension
    {
        public float nutritionCapacity = 500f;
    }
}
