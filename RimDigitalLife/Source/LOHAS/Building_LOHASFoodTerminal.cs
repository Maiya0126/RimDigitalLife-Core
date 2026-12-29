using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Verse.Sound;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊出餐终端：Building_NutrientPasteDispenser子类（原版取餐管线免写JobDriver）。
    /// 出餐时按FoodUtility.FoodOptimality选小人最喜欢的餐（参考Replimat Terminal，CC BY-SA 4.0）。
    /// </summary>
    public class Building_LOHASFoodTerminal : Building_NutrientPasteDispenser
    {
        private const int DispenseGlowTicks = 120;
        private const int VisitorSaleInterval = 250;
        private const int VisitorRepeatSaleTicks = 600;
        private const float VisitorSaleRadius = 30f;
        private const float VisitorHungerThreshold = 0.65f;
        private const float MinPriceMultiplier = 0f;
        private const float MaxPriceMultiplier = 3f;

        private int dispenseTicks;
        private float priceMultiplier = 1f;
        private readonly Dictionary<int, int> lastVisitorSaleTick = new Dictionary<int, int>();

        public float PriceMultiplier => priceMultiplier;

        public void SetPriceMultiplier(float value)
        {
            priceMultiplier = Mathf.Clamp(value, MinPriceMultiplier, MaxPriceMultiplier);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref priceMultiplier, "LOHAS_priceMultiplier", 1f);
            priceMultiplier = Mathf.Clamp(priceMultiplier, MinPriceMultiplier, MaxPriceMultiplier);
        }

        private static class GlowGraphics
        {
            public static readonly Graphic Floor = GraphicDatabase.Get<Graphic_Multi>(
                "Things/Building/LOHAS/FX/LOHAS_FoodTerminalGlow",
                ShaderDatabase.MoteGlow,
                new Vector2(2f, 2f),
                Color.white);

            public static readonly Graphic Wall = GraphicDatabase.Get<Graphic_Multi>(
                "Things/Building/LOHAS/FX/LOHAS_FoodTerminalWallGlow",
                ShaderDatabase.MoteGlow,
                new Vector2(3f, 3f),
                Color.white);
        }

        private bool IsWallTerminal => def.building != null && def.building.isAttachment;

        public bool HasEnoughNutrition(float nutrition)
        {
            return Building_LOHASFoodProcessor.NetworkHasNutrition(this, nutrition);
        }

        public override bool HasEnoughFeedstockInHoppers()
        {
            return Building_LOHASFoodProcessor.NetworkHasNutrition(this, 0.01f);
        }

        public override Building AdjacentReachableHopper(Pawn reacher)
        {
            return null;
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
            return DispenseMeal(mealDef, eater);
        }

        private Thing DispenseMeal(ThingDef mealDef, Pawn eater)
        {
            if (mealDef == null || mealDef.ingestible == null) return null;
            if (!CanDispenseNow) return null;
            float cost = mealDef.ingestible.CachedNutrition;
            if (cost <= 0f || !HasEnoughNutrition(cost)) return null;
            Thing meal = ThingMaker.MakeThing(mealDef);
            meal.stackCount = 1;
            // 配料表随机填充（让餐有真实成分，参考Replimat GenerateIngredients简化版）
            LOHASFoodUtility.FillIngredients(meal, eater);
            Building_LOHASFoodProcessor.DrawNetworkNutrition(this, cost);
            if (def.building.soundDispense != null)
            {
                def.building.soundDispense.PlayOneShot(new TargetInfo(Position, Map));
            }
            dispenseTicks = DispenseGlowTicks;
            return meal;
        }

        private static List<ThingDef> cachedCookableFoods;

        /// <summary>可烹饪食物列表（烹饪配方产出的可食用食物，排除特殊配方），按营养值从低到高排序。</summary>
        private static List<ThingDef> CookableFoods()
        {
            if (cachedCookableFoods != null)
            {
                return cachedCookableFoods;
            }
            HashSet<ThingDef> seen = new HashSet<ThingDef>();
            foreach (RecipeDef recipe in DefDatabase<RecipeDef>.AllDefs)
            {
                if (recipe == null || recipe.modContentPack == null) continue;
                if (recipe.workSkill != SkillDefOf.Cooking) continue;
                if (recipe.recipeUsers == null || recipe.recipeUsers.Count == 0) continue;
                if (recipe.products == null || recipe.products.Count != 1) continue;
                if (recipe.isViolation) continue;
                if (recipe.specialProducts != null && recipe.specialProducts.Count > 0) continue;
                if (!recipe.memePrerequisitesAny.NullOrEmpty() || recipe.fromIdeoBuildingPreceptOnly) continue;
                if (!recipe.factionPrerequisiteTags.NullOrEmpty() || recipe.mechanitorOnlyRecipe) continue;
                ThingDef product = recipe.products[0].thingDef;
                if (product == null || product.ingestible == null) continue;
                if (!product.ingestible.HumanEdible || product.ingestible.CachedNutrition <= 0f) continue;
                if (product.IsDrug || product == ThingDefOf.BabyFood) continue;
                seen.Add(product);
            }
            cachedCookableFoods = new List<ThingDef>(seen);
            cachedCookableFoods.Sort(delegate (ThingDef a, ThingDef b)
            {
                int cmp = a.ingestible.CachedNutrition.CompareTo(b.ingestible.CachedNutrition);
                return cmp != 0 ? cmp : string.Compare(a.label, b.label, StringComparison.Ordinal);
            });
            return cachedCookableFoods;
        }

        private void OpenExtractFoodMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (ThingDef food in CookableFoods())
            {
                ThingDef localFood = food;
                float nutrition = localFood.ingestible.CachedNutrition;
                options.Add(new FloatMenuOption(
                    "LOHAS_Terminal_ExtractFoodOption".Translate(localFood.label, nutrition.ToString("0.#")),
                    delegate { TryExtractFood(localFood); }));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("LOHAS_Terminal_ExtractFoodNoFoods".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        /// <summary>按指定食物出餐：扣除匹配营养值，在终端旁生成一份对应食物。</summary>
        public bool TryExtractFood(ThingDef foodDef)
        {
            if (foodDef == null || foodDef.ingestible == null) return false;
            if (!CanDispenseNow)
            {
                Messages.Message("LOHAS_Terminal_ExtractFoodUnavailable".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            float cost = foodDef.ingestible.CachedNutrition;
            if (cost <= 0f) return false;
            if (!HasEnoughNutrition(cost))
            {
                float available = Building_LOHASFoodProcessor.NetworkNutrition(this);
                Messages.Message("LOHAS_Terminal_ExtractFoodNotEnough".Translate(cost.ToString("0.#"), available.ToString("0.#")), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            Thing meal = ThingMaker.MakeThing(foodDef);
            meal.stackCount = 1;
            LOHASFoodUtility.FillIngredients(meal, null);
            if (!GenPlace.TryPlaceThing(meal, Position, Map, ThingPlaceMode.Near))
            {
                meal.Destroy();
                Messages.Message("LOHAS_Terminal_ExtractFoodNoSpace".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            Building_LOHASFoodProcessor.DrawNetworkNutrition(this, cost);
            if (def.building.soundDispense != null)
            {
                def.building.soundDispense.PlayOneShot(new TargetInfo(Position, Map));
            }
            dispenseTicks = DispenseGlowTicks;
            return true;
        }

        private bool IsVisitorBuyer(Pawn p)
        {
            if (p == null || p.Dead || p.Downed || !p.Spawned || p.Map != Map) return false;
            if (p.RaceProps == null || !p.RaceProps.Humanlike) return false;
            if (p.Faction == null || p.Faction == Faction.OfPlayer) return false;
            if (p.Faction.HostileTo(Faction.OfPlayer)) return false;
            GuestStatus? status = p.GuestStatus;
            if (status == GuestStatus.Prisoner || status == GuestStatus.Slave) return false;
            if (p.Drafted) return false;
            if (p.needs == null || p.needs.food == null) return false;
            if (p.needs.food.CurLevelPercentage >= VisitorHungerThreshold) return false;
            if ((p.DrawPos - DrawPos).sqrMagnitude > VisitorSaleRadius * VisitorSaleRadius) return false;
            return p.CanReach(this, PathEndMode.Touch, Danger.Deadly);
        }

        private void TrySellToVisitors()
        {
            if (!CanDispenseNow) return;
            IReadOnlyList<Pawn> pawns = Map.mapPawns.AllPawnsSpawned;
            if (pawns == null) return;
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn buyer = pawns[i];
                if (!IsVisitorBuyer(buyer)) continue;

                int lastTick;
                if (lastVisitorSaleTick.TryGetValue(buyer.thingIDNumber, out lastTick)
                    && now - lastTick < VisitorRepeatSaleTicks)
                {
                    continue;
                }

                ThingDef mealDef = LOHASFoodUtility.PickBestMeal(buyer, buyer, this);
                if (mealDef == null) continue;

                int price = 0;
                if (priceMultiplier > 0.0001f)
                {
                    float marketValue = mealDef.GetStatValueAbstract(StatDefOf.MarketValue);
                    price = Mathf.Max(1, Mathf.CeilToInt(marketValue * priceMultiplier));
                }
                if (price > 0 && !TryTakeSilverPool(buyer, price)) continue;

                Thing meal = DispenseMeal(mealDef, buyer);
                if (meal == null)
                {
                    if (price > 0) PaySilverToPlayer(price);
                    continue;
                }
                lastVisitorSaleTick[buyer.thingIDNumber] = now;
                GiveMealToBuyer(buyer, meal);
            }
        }

        private static int CountSilver(Pawn p)
        {
            if (p == null || p.inventory == null || p.inventory.innerContainer == null) return 0;
            int total = 0;
            for (int i = 0; i < p.inventory.innerContainer.InnerListForReading.Count; i++)
            {
                Thing t = p.inventory.innerContainer.InnerListForReading[i];
                if (t != null && !t.Destroyed && t.def == ThingDefOf.Silver)
                {
                    total += t.stackCount;
                }
            }
            return total;
        }

        private static int CountSilverPool(Pawn buyer)
        {
            int total = CountSilver(buyer);
            Lord lord = buyer.GetLord();
            if (lord != null && lord.ownedPawns != null)
            {
                for (int i = 0; i < lord.ownedPawns.Count; i++)
                {
                    Pawn other = lord.ownedPawns[i];
                    if (other == null || other == buyer) continue;
                    total += CountSilver(other);
                }
            }
            return total;
        }

        private static int TakeSilverFrom(Pawn p, int amount)
        {
            if (amount <= 0 || p == null || p.inventory == null || p.inventory.innerContainer == null) return amount;
            List<Thing> stacks = new List<Thing>();
            for (int i = 0; i < p.inventory.innerContainer.InnerListForReading.Count; i++)
            {
                Thing t = p.inventory.innerContainer.InnerListForReading[i];
                if (t != null && !t.Destroyed && t.def == ThingDefOf.Silver)
                {
                    stacks.Add(t);
                }
            }
            for (int i = 0; i < stacks.Count && amount > 0; i++)
            {
                Thing t = stacks[i];
                if (t == null || t.Destroyed) continue;
                int take = Mathf.Min(amount, t.stackCount);
                if (take >= t.stackCount)
                {
                    p.inventory.innerContainer.Remove(t);
                    t.Destroy();
                }
                else
                {
                    t.stackCount -= take;
                }
                amount -= take;
            }
            return amount;
        }

        private static bool TryTakeSilverPool(Pawn buyer, int amount)
        {
            if (amount <= 0) return true;
            if (CountSilverPool(buyer) < amount) return false;
            int remaining = TakeSilverFrom(buyer, amount);
            Lord lord = buyer.GetLord();
            if (remaining > 0 && lord != null && lord.ownedPawns != null)
            {
                for (int i = 0; i < lord.ownedPawns.Count && remaining > 0; i++)
                {
                    Pawn other = lord.ownedPawns[i];
                    if (other == null || other == buyer) continue;
                    remaining = TakeSilverFrom(other, remaining);
                }
            }
            return remaining <= 0;
        }

        private void PaySilverToPlayer(int amount)
        {
            if (amount <= 0) return;
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = amount;
            if (GenPlace.TryPlaceThing(silver, Position, Map, ThingPlaceMode.Near)) return;
            IntVec3 dropCell = DropCellFinder.TradeDropSpot(Map);
            if (GenPlace.TryPlaceThing(silver, dropCell, Map, ThingPlaceMode.Near)) return;
            GenSpawn.Spawn(silver, dropCell, Map, Rot4.North);
        }

        private void GiveMealToBuyer(Pawn buyer, Thing meal)
        {
            if (buyer == null || meal == null || meal.Destroyed) return;
            if (!GenPlace.TryPlaceThing(meal, Position, Map, ThingPlaceMode.Near))
            {
                if (buyer.inventory != null && buyer.inventory.innerContainer.TryAdd(meal, true)) return;
                meal.Destroy();
                return;
            }
            if (buyer.jobs != null && buyer.Spawned && !buyer.Downed)
            {
                Job ingest = JobMaker.MakeJob(JobDefOf.Ingest, meal);
                ingest.count = 1;
                buyer.jobs.TryTakeOrderedJob(ingest);
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (dispenseTicks > 0)
            {
                dispenseTicks--;
            }
            if (Gen.IsHashIntervalTick(this, VisitorSaleInterval))
            {
                TrySellToVisitors();
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (powerComp == null || !powerComp.PowerOn)
            {
                return;
            }
            float alpha = 0.3f;
            if (dispenseTicks > 0)
            {
                float num = DispenseGlowTicks * 0.25f;
                float factor = (dispenseTicks < num)
                    ? Mathf.InverseLerp(0f, num, dispenseTicks)
                    : ((dispenseTicks > num * 3f)
                        ? Mathf.InverseLerp(DispenseGlowTicks, num * 3f, dispenseTicks)
                        : 1f);
                alpha = Mathf.Lerp(0.3f, 1f, factor);
            }
            Graphic glow = IsWallTerminal ? GlowGraphics.Wall : GlowGraphics.Floor;
            Vector3 pos = drawLoc + Graphic.DrawOffset(Rotation);
            pos.y = def.altitudeLayer.AltitudeFor() + def.graphicData.DrawOffsetForRot(Rotation).y + 0.03f;
            Material mat = FadedMaterialPool.FadedVersionOf(glow.MatAt(Rotation, null), alpha);
            UnityEngine.Graphics.DrawMesh(glow.MeshAt(Rotation), pos, Quaternion.identity, mat, 0);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                if (gizmo is Designator_Build designator && designator.PlacingDef == ThingDefOf.Hopper)
                {
                    continue;
                }
                yield return gizmo;
            }
            Command_Action extractGizmo = new Command_Action
            {
                defaultLabel = "LOHAS_Terminal_ExtractFood".Translate(),
                defaultDesc = "LOHAS_Terminal_ExtractFoodDesc".Translate(),
                icon = ThingDefOf.MealSimple.uiIcon,
                action = OpenExtractFoodMenu
            };
            if (!CanDispenseNow)
            {
                extractGizmo.Disable("LOHAS_Terminal_ExtractFoodUnavailable".Translate());
            }
            yield return extractGizmo;
            yield return new Gizmo_LOHASFoodTerminalPrice(this);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            float total = Building_LOHASFoodProcessor.NetworkNutrition(this);
            string line = "LOHAS_Terminal_NetworkNutrition".Translate(total.ToString("0.#"));
            string priceText = priceMultiplier <= 0.0001f
                ? "LOHAS_Terminal_PriceGizmo_Free".Translate().ToString()
                : "×" + priceMultiplier.ToString("0.0");
            string priceLine = "LOHAS_Terminal_VisitorPrice".Translate(priceText);
            string result = line + "\n" + priceLine;
            return string.IsNullOrEmpty(baseStr) ? result : baseStr + "\n" + result;
        }
    }

    /// <summary>出餐终端售价倍率滑条：0（免费）到3倍，影响非玩家访客自动购买。</summary>
    public class Gizmo_LOHASFoodTerminalPrice : Gizmo
    {
        private readonly Building_LOHASFoodTerminal terminal;

        public Gizmo_LOHASFoodTerminalPrice(Building_LOHASFoodTerminal terminal)
        {
            this.terminal = terminal;
            Order = -89f;
        }

        public override float GetWidth(float maxWidth)
        {
            return 232f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), Height);
            Widgets.DrawBoxSolid(rect, new Color(0.12f, 0.14f, 0.17f, 0.9f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), new Color(0.4f, 0.45f, 0.5f, 0.8f));
            TooltipHandler.TipRegion(new Rect(rect.x, rect.y, rect.width, rect.height - 24f), "LOHAS_Terminal_PriceGizmo_Desc".Translate());

            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            GameFont prevFont = Text.Font;
            try
            {
                float pad = 8f;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.78f, 0.86f, 0.95f, 1f);
                Widgets.Label(new Rect(rect.x + pad, rect.y + 3f, rect.width - pad * 2f, 14f), "LOHAS_Terminal_PriceGizmo_Label".Translate());
                Text.Anchor = TextAnchor.UpperRight;
                GUI.color = Color.white;
                string valueText = terminal.PriceMultiplier <= 0.0001f
                    ? "LOHAS_Terminal_PriceGizmo_Free".Translate().ToString()
                    : "×" + terminal.PriceMultiplier.ToString("0.0");
                Widgets.Label(new Rect(rect.x + pad, rect.y + 3f, rect.width - pad * 2f, 14f), valueText);

                float sliderY = rect.y + 21f;
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.Font = GameFont.Small;
                GUI.color = new Color(0.78f, 0.86f, 0.95f, 1f);
                Widgets.Label(new Rect(rect.x + pad, sliderY, 46f, 20f), "LOHAS_Terminal_PriceGizmo_Slider".Translate());
                float cur = terminal.PriceMultiplier;
                float next = Widgets.HorizontalSlider(
                    new Rect(rect.x + pad + 46f, sliderY, rect.width - pad * 2f - 46f - 20f, 20f),
                    cur, 0f, 3f, false, null, null, null, 0.1f);
                if (Mathf.Abs(next - cur) > 0.001f)
                {
                    terminal.SetPriceMultiplier(next);
                }
            }
            finally
            {
                GUI.color = prevColor;
                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
            }

            return new GizmoResult(GizmoState.Clear);
        }
    }
}
