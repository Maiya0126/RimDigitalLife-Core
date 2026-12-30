using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>开发测试用操作，仅 Dev Mode 可见。</summary>
    public static class TVDebugActions
    {
        [DebugAction("Rim Digital Life", "穿上基础战术背心 (Wear Basic Vest)", false, false, false, false, false, 100, false)]
        public static void WearBasicVest()
        {
            WearVest("TV_GearVest_Basic");
        }

        [DebugAction("Rim Digital Life", "穿上进阶战术背心 (Wear Advanced Vest)", false, false, false, false, false, 100, false)]
        public static void WearAdvancedVest()
        {
            WearVest("TV_GearVest_Advanced");
        }

        [DebugAction("Rim Digital Life", "穿上新生儿包被 (Wear Newborn Swaddle)", false, false, false, false, false, 100, false)]
        public static void WearNewbornSwaddle()
        {
            WearVest("TV_Swaddle_Newborn");
        }

        [DebugAction("Rim Digital Life", "穿上抑制背心 (Wear Suppress Vest)", false, false, false, false, false, 100, false)]
        public static void WearSuppressVest()
        {
            WearVest("TV_SuppressVest");
        }

        [DebugAction("Rim Digital Life", "发全部悬浮装备到背包 (Give All Gear)", false, false, false, false, false, 100, false)]
        public static void GiveAllGear()
        {
            GiveGearWithQuality(null);
        }

        [DebugAction("Rim Digital Life", "发全部传说悬浮装备到背包 (Give All Legendary Gear)", false, false, false, false, false, 100, false)]
        public static void GiveAllLegendaryGear()
        {
            GiveGearWithQuality(QualityCategory.Legendary);
        }

        private static void GiveGearWithQuality(QualityCategory? quality)
        {
            Pawn pawn = SelectedPawn();
            if (pawn == null) return;
            TVGearRegistry.Reset();
            foreach (KeyValuePair<ThingDef, HediffDef> pair in TVGearRegistry.ItemToHediff)
            {
                Thing thing = ThingMaker.MakeThing(pair.Key, GenStuff.DefaultStuffFor(pair.Key));
                if (thing == null) continue;
                if (quality.HasValue)
                {
                    CompQuality compQuality = thing.TryGetComp<CompQuality>();
                    if (compQuality != null) compQuality.SetQuality(quality.Value, null);
                }
                if (!pawn.inventory.innerContainer.TryAdd(thing, false))
                {
                    GenPlace.TryPlaceThing(thing, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                }
            }
        }

        [DebugAction("Rim Digital Life", "回收全部悬浮装备 (Recover All Gear)", false, false, false, false, false, 100, false)]
        public static void RecoverAllGear()
        {
            Pawn pawn = SelectedPawn();
            if (pawn == null) return;
            TVGearRecovery.RecoverAll(pawn, true);
        }

        private static Pawn SelectedPawn()
        {
            return Find.Selector != null ? Find.Selector.SingleSelectedThing as Pawn : null;
        }

        private static void WearVest(string defName)
        {
            Pawn pawn = SelectedPawn();
            if (pawn == null || pawn.apparel == null) return;
            ThingDef def = ThingDef.Named(defName);
            if (def == null) return;
            Apparel apparel = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)) as Apparel;
            if (apparel == null) return;
            pawn.apparel.Wear(apparel, true, false);
        }
    }
}
