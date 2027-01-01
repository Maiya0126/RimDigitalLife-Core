using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// FoodFab决策核心：最喜欢的餐选择（FoodOptimality含口味/思想权重）+ 配料填充 + 静态缓存。
    /// 参考Replimat ReplimatUtility（CC BY-SA 4.0）。
    /// </summary>
    public static class LOHASFoodUtility
    {
        /// <summary>BestFoodSourceOnMap patch期间的eater/getter缓存。</summary>
        public static Pawn CurrentEater;

        public static Pawn CurrentGetter;

        public static bool InBestFoodSourceSearch;

        /// <summary>
        /// 选小人最喜欢的可出餐食物：Foods类别后代→WillEat/食物政策过滤→按FoodOptimality取最高。
        /// FoodOptimality自带taste（思乡症/爱吃同文化餐）与心情权重，天然实现"一定是最喜欢的"。
        /// </summary>
        /// <summary>FoodOptimality探针：原版1.7的FoodOptimality会读取foodSource.def与CompRottable，传null会NRE，这里缓存未生成的小人食物实例仅供评估。</summary>
        private static readonly Dictionary<ThingDef, Thing> optimalityProbes = new Dictionary<ThingDef, Thing>();

        private static Thing OptimalityProbeFor(ThingDef food)
        {
            lock (optimalityProbes)
            {
                Thing probe;
                if (!optimalityProbes.TryGetValue(food, out probe) || probe == null || probe.Destroyed)
                {
                    probe = ThingMaker.MakeThing(food);
                    probe.stackCount = 1;
                    optimalityProbes[food] = probe;
                }
                return probe;
            }
        }

        public static ThingDef PickBestMeal(Pawn eater, Pawn getter, Building_LOHASFoodTerminal terminal)
        {
            if (eater == null)
            {
                return null;
            }
            float available = Building_LOHASFoodProcessor.NetworkNutrition(terminal);
            if (available <= 0f)
            {
                return null;
            }
            ThingDef best = null;
            float bestScore = float.MinValue;
            foreach (ThingDef food in ThingCategoryDefOf.Foods.DescendantThingDefs)
            {
                if (food.ingestible == null || food.ingestible.CachedNutrition <= 0f)
                {
                    continue;
                }
                // 排除婴儿食品与劣质餐
                if (food == ThingDefOf.BabyFood
                    || (food == ThingDefOf.MealSimple && !ModsConfig.BiotechActive))
                {
                    continue;
                }
                if (eater.foodRestriction != null
                    && eater.foodRestriction.CurrentFoodPolicy != null
                    && !eater.foodRestriction.CurrentFoodPolicy.Allows(food))
                {
                    continue;
                }
                if (!FoodUtility.WillEat(eater, food, getter))
                {
                    continue;
                }
                float cost = food.GetStatValueAbstract(StatDefOf.Nutrition);
                if (cost <= 0f) cost = 0.85f;
                if (cost > available)
                {
                    continue;
                }
                float score = ScoreMeal(eater, food, 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = food;
                }
            }
            return best;
        }

        public static float ScoreMeal(Pawn eater, ThingDef meal, float dist)
        {
            return FoodUtility.FoodOptimality(eater, OptimalityProbeFor(meal), meal, dist);
        }

        /// <summary>给CompIngredients餐随机填配料（简化版GenerateIngredients）。</summary>
        public static void FillIngredients(Thing meal, Pawn eater)
        {
            var comp = meal.TryGetComp<CompIngredients>();
            if (comp == null)
            {
                return;
            }
            var candidates = ThingCategoryDefOf.PlantFoodRaw.DescendantThingDefs
                .Where(x => !x.thingCategories.Contains(ThingCategoryDefOf.EggsFertilized)
                            && FoodUtility.GetMeatSourceCategory(x) != MeatSourceCategory.Humanlike
                            && (eater?.foodRestriction?.CurrentFoodPolicy?.Allows(x) ?? true))
                .ToList();
            for (int i = 0; i < 3 && candidates.Count > 0; i++)
            {
                comp.ingredients.Add(candidates.RandomElement());
            }
        }

        /// <summary>同电网营养输送触发阈值与目标饱食度（医疗舱/育婴舱共用）。</summary>
        public const float FeedHungerThreshold = 0.45f;
        public const float FeedTargetLevel = 0.92f;

        /// <summary>
        /// 从同电网膳坊处理核心取营养补到目标饱食度：饥饿低于阈值时取营养补到92%。
        /// 返回实际补给的营养值；无机网或未达阈值返回0。
        /// </summary>
        public static float TryFeedFromGrid(Pawn pawn, Thing consumer)
        {
            if (pawn == null || pawn.Dead || pawn.needs?.food == null)
            {
                return 0f;
            }
            Building building = consumer as Building;
            if (building == null || !building.Spawned)
            {
                return 0f;
            }
            Need_Food food = pawn.needs.food;
            if (food.CurLevel >= FeedHungerThreshold)
            {
                return 0f;
            }
            float need = food.MaxLevel * FeedTargetLevel - food.CurLevel;
            if (need <= 0f)
            {
                return 0f;
            }
            float avail = Building_LOHASFoodProcessor.NetworkNutrition(building);
            float give = Mathf.Min(need, avail);
            if (give <= 0.0001f)
            {
                return 0f;
            }
            Building_LOHASFoodProcessor.DrawNetworkNutrition(building, give);
            food.CurLevel += give;
            pawn.records?.AddTo(RecordDefOf.NutritionEaten, give);
            return give;
        }
    }

    /// <summary>
    /// Harmony桥（参考Replimat Harmony patches，CC BY-SA 4.0）：
    /// 1) BestFoodSourceOnMap前缀缓存eater/getter（否则终端"没有实物"被原版选源跳过）；
    /// 2) TakeMealFromDispenser前缀拦截我们的终端走自定义取餐；
    /// 3) isFoodDispenser已由原版building.isMealSource覆盖，无需patch。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patches_LOHASFoodFab
    {
        static Patches_LOHASFoodFab()
        {
            new Harmony("com.rimdigitallife.mod").PatchAll(typeof(Patches_LOHASFoodFab).Assembly);
        }

        [HarmonyPatch(typeof(ThingListGroupHelper), nameof(ThingListGroupHelper.Includes))]
        public static class Harmony_ThingListGroupHelper_Includes
        {
            // 原版用 def.thingClass == typeof(Building_NutrientPasteDispenser) 精确比较，
            // 导致子类出餐终端进不了食物来源分组，小人选餐时完全扫不到它。
            public static void Postfix(ThingRequestGroup group, ThingDef def, ref bool __result)
            {
                if (__result || def == null || def.thingClass != typeof(Building_LOHASFoodTerminal))
                {
                    return;
                }
                if (group == ThingRequestGroup.FoodSource || group == ThingRequestGroup.FoodSourceNotPlantOrTree)
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.BestFoodSourceOnMap))]
        public static class Harmony_FoodUtility_BestFoodSourceOnMap
        {
            public static void Prefix(ref Pawn getter, ref Pawn eater, ref bool allowDispenserFull)
            {
                LOHASFoodUtility.InBestFoodSourceSearch = true;
                LOHASFoodUtility.CurrentGetter = getter;
                LOHASFoodUtility.CurrentEater = eater;
                // 允许满的出餐终端参与选源
                allowDispenserFull = true;
            }

            public static void Postfix(ref Thing __result, ref ThingDef foodDef, Pawn getter, Pawn eater,
                bool allowForbidden, bool allowSociallyImproper)
            {
                try
                {
                    if (getter != null && eater != null && getter.Spawned && getter.Map != null)
                    {
                        TryCompareTerminals(ref __result, ref foodDef, getter, eater, allowForbidden, allowSociallyImproper);
                    }
                }
                catch (System.Exception ex)
                {
                    Log.ErrorOnce("[RimDigitalLife] LOHAS 出餐终端选餐评分失败: " + ex, 1917345211);
                }
                finally
                {
                    LOHASFoodUtility.InBestFoodSourceSearch = false;
                }
            }

            // 原版对营养膏机硬编码按 MealNutrientPaste 评分与校验：
            // 1) 终端实际按喜好出餐，却只按难吃的营养膏计分；
            // 2) 禁营养膏或意识形态排斥营养膏时整台终端被直接拒绝。
            // 这里按终端实际会出的餐评分，与现有食物和原版结果放在同一把尺子上比较。
            private static void TryCompareTerminals(ref Thing result, ref ThingDef foodDef, Pawn getter, Pawn eater,
                bool allowForbidden, bool allowSociallyImproper)
            {
                if (!getter.RaceProps.ToolUser || !getter.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                {
                    return;
                }
                Building_LOHASFoodTerminal bestTerminal = null;
                ThingDef bestMeal = null;
                float bestScore = float.MinValue;
                foreach (Thing t in getter.Map.listerThings.ThingsInGroup(ThingRequestGroup.FoodSource))
                {
                    Building_LOHASFoodTerminal terminal = t as Building_LOHASFoodTerminal;
                    if (terminal == null || terminal.Destroyed || !terminal.Spawned || terminal.Map != getter.Map || !terminal.CanDispenseNow)
                    {
                        continue;
                    }
                    if (terminal.Faction != getter.Faction && terminal.Faction != getter.HostFaction)
                    {
                        continue;
                    }
                    if (!allowForbidden && terminal.IsForbidden(getter))
                    {
                        continue;
                    }
                    IntVec3 cell = terminal.InteractionCell;
                    if (!cell.Standable(terminal.Map))
                    {
                        continue;
                    }
                    if (!allowSociallyImproper)
                    {
                        bool animalsCare = !getter.IsAnimal;
                        if (!terminal.IsSociallyProper(getter) && !terminal.IsSociallyProper(eater, eater.IsPrisonerOfColony, animalsCare))
                        {
                            continue;
                        }
                    }
                    if (getter.roping.IsRoped && !cell.InHorDistOf(getter.roping.RopedTo.Cell, 8f))
                    {
                        continue;
                    }
                    if (!getter.Map.reachability.CanReachNonLocal(getter.Position, new TargetInfo(cell, terminal.Map),
                        PathEndMode.OnCell, TraverseParms.For(getter, Danger.Some)))
                    {
                        continue;
                    }
                    ThingDef meal = LOHASFoodUtility.PickBestMeal(eater, getter, terminal);
                    if (meal == null)
                    {
                        continue;
                    }
                    float dist = (getter.Position - terminal.Position).LengthManhattan;
                    float score = LOHASFoodUtility.ScoreMeal(eater, meal, dist);
                    if (score > bestScore)
                    {
                        bestTerminal = terminal;
                        bestMeal = meal;
                        bestScore = score;
                    }
                }
                if (bestTerminal == null)
                {
                    return;
                }
                if (result == null || result is Building_LOHASFoodTerminal)
                {
                    result = bestTerminal;
                    foodDef = bestMeal;
                    return;
                }
                float existingDist = (getter.Position - result.Position).LengthManhattan;
                ThingDef existingDef = foodDef ?? FoodUtility.GetFinalIngestibleDef(result);
                float existingScore = FoodUtility.FoodOptimality(eater, result, existingDef, existingDist);
                if (bestScore > existingScore + 0.001f)
                {
                    result = bestTerminal;
                    foodDef = bestMeal;
                }
            }
        }

        [HarmonyPatch(typeof(Toils_Ingest), nameof(Toils_Ingest.TakeMealFromDispenser))]
        public static class Harmony_Toils_Ingest_TakeMealFromDispenser
        {
            public static bool Prefix(ref TargetIndex ind, ref Pawn eater, ref Toil __result)
            {
                var job = eater.jobs.curJob;
                var target = job.GetTarget(ind).Thing as Building_LOHASFoodTerminal;
                if (target == null)
                {
                    return true; // 非我们的终端走原版
                }
                var toil = new Toil();
                TargetIndex windex = ind;
                Pawn eaterLocal = eater;
                toil.initAction = delegate
                {
                    Pawn actor = toil.actor;
                    Job curJob = actor.jobs.curJob;
                    var terminal = (Building_LOHASFoodTerminal)curJob.GetTarget(windex).Thing;
                    Pawn actualEater = eaterLocal;
                    var target2 = curJob.GetTarget(TargetIndex.A);
                    if (target2.Thing is Pawn feeder)
                    {
                        actualEater = feeder;
                    }
                    LOHASFoodUtility.CurrentEater = actualEater;
                    LOHASFoodUtility.CurrentGetter = actor;
                    Thing meal = terminal.TryDispenseFood();
                    if (meal == null)
                    {
                        actor.jobs.curDriver.EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                    actor.carryTracker.TryStartCarry(meal);
                    actor.CurJob.SetTarget(windex, meal);
                    actor.CurJob.count = 1;
                };
                toil.defaultCompleteMode = ToilCompleteMode.Instant;
                __result = toil;
                return false;
            }
        }
    }
}
