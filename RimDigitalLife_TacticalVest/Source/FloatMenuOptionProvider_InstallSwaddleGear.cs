using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>选中一名殖民者后右键婴儿包被：由该小人从背包或身边取辅助悬浮装备装进包被。</summary>
    public class FloatMenuOptionProvider_TVInstallSwaddleGear : FloatMenuOptionProvider
    {
        protected override bool Drafted => false;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override bool RequiresManipulation => true;

        public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn, FloatMenuContext context)
        {
            if (clickedPawn == null || context == null) yield break;
            Pawn installer = context.FirstSelectedPawn;
            if (installer == null || installer == clickedPawn) yield break;
            if (installer.Faction != Faction.OfPlayer) yield break;
            if (!TVPawnUtility.IsBabyStage(clickedPawn)) yield break;
            if (!HasSwaddle(clickedPawn)) yield break;
            if (installer.Map == null || clickedPawn.Map == null || installer.Map != clickedPawn.Map) yield break;
            if (!installer.Spawned || !clickedPawn.Spawned) yield break;
            if (installer.Position.DistanceTo(clickedPawn.Position) > GearEquipUtility.NearbyEquipRadius) yield break;

            HediffComp_GearSlots targetComp = GearEquipUtility.FindGearSlots(clickedPawn);
            if (targetComp == null) yield break;
            targetComp.EnsureSlots();
            if (!targetComp.HasFreeSlot) yield break;

            foreach (KeyValuePair<ThingDef, HediffDef> pair in TVGearRegistry.ItemToHediff)
            {
                ThingDef itemDef = pair.Key;
                HediffDef hediffDef = pair.Value;
                if (itemDef == null || itemDef.IsApparel) continue;
                if (!targetComp.CategoryAllowed(hediffDef)) continue;
                if (HediffComp_GearSlots.IsFootOnly(hediffDef) && targetComp.HasFootOnlyGear()) continue;
                if (GearEquipUtility.FindInventoryItem(installer, itemDef) == null
                    && GearEquipUtility.FindNearbyItem(installer, itemDef, GearEquipUtility.NearbyEquipRadius) == null) continue;

                ThingDef captured = itemDef;
                string label = "TV_InstallGearToSwaddle".Translate(captured.LabelCap, clickedPawn.LabelShort).ToString();
                yield return new FloatMenuOption(label, delegate
                {
                    if (!GearEquipUtility.EquipFromProvider(installer, clickedPawn, captured))
                    {
                        Messages.Message("TV_InstallGearToSwaddleFailed".Translate(), clickedPawn, MessageTypeDefOf.RejectInput, false);
                    }
                });
            }
        }

        private static bool HasSwaddle(Pawn pawn)
        {
            if (pawn == null || pawn.apparel == null) return false;
            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return false;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel == null || apparel.def == null || apparel.def.defName == null) continue;
                if (!apparel.def.defName.StartsWith("TV_Swaddle")) continue;
                if (apparel.TryGetComp<ThingComp_GearVest>() != null) return true;
            }
            return false;
        }
    }
}
