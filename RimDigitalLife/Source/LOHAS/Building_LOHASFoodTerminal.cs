using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊出餐终端：Building_NutrientPasteDispenser子类（原版取餐管线免写JobDriver）。
    /// 出餐时按FoodUtility.FoodOptimality选小人最喜欢的餐（参考Replimat Terminal，CC BY-SA 4.0）。
    /// </summary>
    public class Building_LOHASFoodTerminal : Building_NutrientPasteDispenser
    {
        private CompPowerTrader powerComp;

        private CompPowerTrader PowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());

        public new bool CanDispenseNow => powerComp?.PowerOn ?? false;

        public bool HasEnoughNutrition(float nutrition)
        {
            return Building_LOHASFoodProcessor.NetworkHasNutrition(this, nutrition);
        }

        public override Thing TryDispenseFood()
        {
            if (!CanDispenseNow)
            {
                return null;
            }
            Pawn eater = LOHASFoodUtility.CurrentEater;
            Pawn getter = LOHASFoodUtility.CurrentGetter ?? eater;
            ThingDef mealDef = LOHASFoodUtility.PickBestMeal(eater, getter, this);
            if (mealDef == null)
            {
                return null;
            }
            float cost = mealDef.ingestible?.CachedNutrition ?? 0.85f;
            if (!HasEnoughNutrition(cost))
            {
                return null;
            }
            Thing meal = ThingMaker.MakeThing(mealDef);
            meal.stackCount = 1;
            // 配料表随机填充（让餐有真实成分，参考Replimat GenerateIngredients简化版）
            LOHASFoodUtility.FillIngredients(meal, eater);
            Building_LOHASFoodProcessor.DrawNetworkNutrition(this, cost);
            if (def.building.soundDispense != null)
            {
                def.building.soundDispense.PlayOneShot(new TargetInfo(Position, Map));
            }
            return meal;
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            float total = Building_LOHASFoodProcessor.NetworkNutrition(this);
            string line = "LOHAS_Terminal_NetworkNutrition".Translate(total.ToString("0.#"));
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }
}
