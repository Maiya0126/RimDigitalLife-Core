using System.Collections.Generic;
using RimWorld;
using UnityEngine;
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
        private const int DispenseGlowTicks = 120;

        private int dispenseTicks;

        private static class GlowGraphics
        {
            public static readonly Graphic Floor = GraphicDatabase.Get<Graphic_Multi>(
                "Things/Building/LOHAS/FX/LOHAS_FoodTerminalGlow",
                ShaderDatabase.MoteGlow,
                new Vector2(2.2f, 2.2f),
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
            dispenseTicks = DispenseGlowTicks;
            return meal;
        }

        protected override void Tick()
        {
            base.Tick();
            if (dispenseTicks > 0)
            {
                dispenseTicks--;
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
