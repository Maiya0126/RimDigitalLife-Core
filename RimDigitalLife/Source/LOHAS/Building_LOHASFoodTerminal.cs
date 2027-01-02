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

        public static string FormatPriceMultiplier(float multiplier)
        {
            return multiplier <= 0.0001f
                ? "LOHAS_Terminal_PriceGizmo_Free".Translate().ToString()
                : "×" + multiplier.ToString("0.0");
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
                new Vector2(1.9f, 1.9f),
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
                if (LOHASFoodUtility.IsMealExcluded(food))
                {
                    continue;
                }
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
            if (LOHASFoodUtility.IsMealExcluded(foodDef)) return false;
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
            Command_Action priceGizmo = new Command_Action
            {
                defaultLabel = "LOHAS_Terminal_PriceGizmo_GizmoLabel".Translate(FormatPriceMultiplier(priceMultiplier)),
                defaultDesc = "LOHAS_Terminal_PriceGizmo_Desc".Translate(),
                icon = ThingDefOf.Silver.uiIcon,
                action = OpenPriceWindow
            };
            yield return priceGizmo;
        }

        private void OpenPriceWindow()
        {
            foreach (Window window in Find.WindowStack.Windows)
            {
                if (window is Window_LOHASFoodTerminalPrice existing && existing.Terminal == this)
                {
                    return;
                }
            }
            Find.WindowStack.Add(new Window_LOHASFoodTerminalPrice(this));
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            float total = Building_LOHASFoodProcessor.NetworkNutrition(this);
            string line = "LOHAS_Terminal_NetworkNutrition".Translate(total.ToString("0.#"));
            string priceLine = "LOHAS_Terminal_VisitorPrice".Translate(FormatPriceMultiplier(priceMultiplier));
            string result = line + "\n" + priceLine;
            return string.IsNullOrEmpty(baseStr) ? result : baseStr + "\n" + result;
        }
    }

    /// <summary>出餐终端访客售价设置窗口：大号当前值、快速档位、微调按钮与自绘滑条，替代占用三格的小字滑条Gizmo。</summary>
    public class Window_LOHASFoodTerminalPrice : Window
    {
        private static readonly Color Accent = new Color(0.42f, 0.78f, 0.98f, 1f);
        private static readonly Color PanelBg = new Color(0.10f, 0.13f, 0.17f, 0.95f);
        private static readonly Color PanelLine = new Color(0.36f, 0.45f, 0.55f, 0.8f);
        private static readonly float[] Presets = { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f, 3f };

        private readonly Building_LOHASFoodTerminal terminal;

        public Building_LOHASFoodTerminal Terminal => terminal;

        public override Vector2 InitialSize => new Vector2(500f, 430f);

        public Window_LOHASFoodTerminalPrice(Building_LOHASFoodTerminal terminal)
        {
            this.terminal = terminal;
            doCloseX = true;
            doCloseButton = false;
            closeOnAccept = false;
            closeOnCancel = false;
            absorbInputAroundWindow = true;
            draggable = true;
            resizeable = false;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float x = inRect.x;
            float w = inRect.width;
            float y = inRect.y;

            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Color.white;
            Widgets.Label(new Rect(x, y, w, 32f), "LOHAS_Terminal_PriceGizmo_Label".Translate());
            y += 34f;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = new Color(0.78f, 0.84f, 0.90f, 1f);
            string desc = "LOHAS_Terminal_PriceGizmo_Desc".Translate();
            float descHeight = Text.CalcHeight(desc, w);
            Widgets.Label(new Rect(x, y, w, descHeight), desc);
            y += descHeight + 8f;

            Rect card = new Rect(x, y, w, 56f);
            Widgets.DrawBoxSolid(card, PanelBg);
            Widgets.DrawBoxSolid(new Rect(card.x, card.y, card.width, 1f), PanelLine);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = new Color(0.66f, 0.75f, 0.85f, 1f);
            Widgets.Label(new Rect(card.x + 14f, card.y, 150f, card.height), "LOHAS_Terminal_PriceGizmo_Current".Translate());
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = Accent;
            Widgets.Label(new Rect(card.x, card.y, card.width - 16f, card.height), Building_LOHASFoodTerminal.FormatPriceMultiplier(terminal.PriceMultiplier));
            y += card.height + 10f;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = new Color(0.66f, 0.75f, 0.85f, 1f);
            Widgets.Label(new Rect(x, y, w, 18f), "LOHAS_Terminal_PriceGizmo_Presets".Translate());
            y += 20f;

            const int cols = 4;
            const float gap = 6f;
            const float presetH = 32f;
            float presetW = (w - gap * (cols - 1)) / cols;
            Text.Font = GameFont.Small;
            for (int i = 0; i < Presets.Length; i++)
            {
                float preset = Presets[i];
                Rect btn = new Rect(x + (i % cols) * (presetW + gap), y + (i / cols) * (presetH + gap), presetW, presetH);
                bool selected = Mathf.Abs(terminal.PriceMultiplier - preset) < 0.05f;
                Color prev = GUI.color;
                GUI.color = selected ? new Color(0.72f, 0.89f, 1f, 1f) : Color.white;
                if (Widgets.ButtonText(btn, Building_LOHASFoodTerminal.FormatPriceMultiplier(preset)))
                {
                    terminal.SetPriceMultiplier(preset);
                }
                GUI.color = prev;
                if (selected)
                {
                    DrawOutline(btn, Accent, 2f);
                }
            }
            int rows = (Presets.Length + cols - 1) / cols;
            y += rows * presetH + (rows - 1) * gap + 12f;

            const float sideW = 54f;
            const float rowH = 32f;
            Rect minusRect = new Rect(x, y, sideW, rowH);
            if (Widgets.ButtonText(minusRect, "−"))
            {
                terminal.SetPriceMultiplier(SnapMultiplier(terminal.PriceMultiplier - 0.1f));
            }
            TooltipHandler.TipRegion(minusRect, "LOHAS_Terminal_PriceGizmo_Decrease".Translate());
            Rect plusRect = new Rect(x + w - sideW, y, sideW, rowH);
            if (Widgets.ButtonText(plusRect, "+"))
            {
                terminal.SetPriceMultiplier(SnapMultiplier(terminal.PriceMultiplier + 0.1f));
            }
            TooltipHandler.TipRegion(plusRect, "LOHAS_Terminal_PriceGizmo_Increase".Translate());

            Rect track = new Rect(minusRect.xMax + 12f, y + rowH * 0.5f - 4f, w - sideW * 2f - 24f, 8f);
            float sliderValue = terminal.PriceMultiplier;
            if (DrawPriceSlider(track, ref sliderValue, 0f, 3f, 0.1f))
            {
                terminal.SetPriceMultiplier(sliderValue);
            }
            y += rowH + 2f;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(0.58f, 0.66f, 0.74f, 1f);
            DrawSliderTick(new Rect(track.x, y, track.width, 16f), 0f, 0f, 3f, "LOHAS_Terminal_PriceGizmo_Free".Translate());
            DrawSliderTick(new Rect(track.x, y, track.width, 16f), 1f, 0f, 3f, "×1.0");
            DrawSliderTick(new Rect(track.x, y, track.width, 16f), 2f, 0f, 3f, "×2.0");
            DrawSliderTick(new Rect(track.x, y, track.width, 16f), 3f, 0f, 3f, "×3.0");
            y += 22f;

            Rect doneRect = new Rect(x + (w - 180f) * 0.5f, y, 180f, 32f);
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.MiddleCenter;
            if (Widgets.ButtonText(doneRect, "LOHAS_Terminal_PriceGizmo_Done".Translate()))
            {
                Close();
            }

            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private static float SnapMultiplier(float value)
        {
            return Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0f, 3f);
        }

        private static void DrawOutline(Rect r, Color color, float thickness)
        {
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, thickness), color);
            Widgets.DrawBoxSolid(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, thickness, r.height), color);
            Widgets.DrawBoxSolid(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }

        private static void DrawSliderTick(Rect tickRect, float value, float min, float max, string text)
        {
            float pct = Mathf.InverseLerp(min, max, value);
            float cx = tickRect.x + tickRect.width * pct;
            const float halfW = 34f;
            float tx = Mathf.Clamp(cx - halfW, tickRect.x - 8f, tickRect.xMax - halfW * 2f + 8f);
            Widgets.Label(new Rect(tx, tickRect.y, halfW * 2f, tickRect.height), text);
        }

        private static bool DrawPriceSlider(Rect track, ref float value, float min, float max, float step)
        {
            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            Rect hit = new Rect(track.x - 10f, track.y - 12f, track.width + 20f, track.height + 24f);
            bool changed = false;
            switch (e.GetTypeForControl(controlId))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && hit.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = controlId;
                        float next = SnapFromMouse(e.mousePosition.x, track, min, max, step);
                        if (Mathf.Abs(next - value) > 0.0001f)
                        {
                            value = next;
                            changed = true;
                        }
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlId)
                    {
                        float nextDrag = SnapFromMouse(e.mousePosition.x, track, min, max, step);
                        if (Mathf.Abs(nextDrag - value) > 0.0001f)
                        {
                            value = nextDrag;
                            changed = true;
                        }
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlId)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
            }

            float pct = Mathf.Clamp01((value - min) / (max - min));
            Widgets.DrawBoxSolid(track, new Color(0.05f, 0.07f, 0.10f, 0.95f));
            Widgets.DrawBoxSolid(new Rect(track.x, track.y, track.width * pct, track.height), Accent);
            float knobW = 14f;
            float knobH = 22f;
            Rect knob = new Rect(track.x + track.width * pct - knobW * 0.5f, track.y + track.height * 0.5f - knobH * 0.5f, knobW, knobH);
            Widgets.DrawBoxSolid(knob, Color.white);
            Widgets.DrawBoxSolid(new Rect(knob.x, knob.y, knob.width, 2f), new Color(0.80f, 0.95f, 1f, 1f));
            return changed;
        }

        private static float SnapFromMouse(float mouseX, Rect track, float min, float max, float step)
        {
            float pct = Mathf.Clamp01((mouseX - track.x) / track.width);
            float raw = Mathf.Lerp(min, max, pct);
            return Mathf.Clamp(Mathf.Round(raw / step) * step, min, max);
        }
    }
}
