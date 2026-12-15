using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class ThingCompProperties_GearVest : CompProperties
    {
        public int slotCount = 4;

        /// <summary>允许装入的装备分类，留空表示不限制。新生儿包被只允许 care。</summary>
        public List<string> allowedCategories = new List<string>();

        public ThingCompProperties_GearVest()
        {
            compClass = typeof(ThingComp_GearVest);
        }
    }

    /// <summary>
    /// 数码战术背心：穿脱时挂载或移除小人身上的槽位 Hediff。
    /// </summary>
    public class ThingComp_GearVest : ThingComp
    {
        public ThingCompProperties_GearVest Props => (ThingCompProperties_GearVest)props;

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            AttachSlots(pawn);
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            DetachSlots(pawn);
        }

        private void AttachSlots(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;

            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_GearSlots, false);
            if (hediff == null)
            {
                hediff = HediffMaker.MakeHediff(TVDefOf.TV_Hediff_GearSlots, pawn, null);
                hediff.Severity = 1f;
                pawn.health.AddHediff(hediff, null, null, null);
            }

            HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff);
            if (comp == null) return;
            comp.slotCount = Props.slotCount;
            ApplyCategories(comp);
            comp.EnsureSlots();
        }

        /// <summary>把背心的分类白名单写进槽位容器，穿另一件背心时以当前这件为准。</summary>
        private void ApplyCategories(HediffComp_GearSlots comp)
        {
            if (comp == null) return;
            if (comp.allowedCategories == null) comp.allowedCategories = new List<string>();
            comp.allowedCategories.Clear();
            if (Props != null && Props.allowedCategories != null) comp.allowedCategories.AddRange(Props.allowedCategories);
        }

        private void DetachSlots(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;

            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_GearSlots, false);
            if (hediff == null) return;

            HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff);

            // 还穿着另一件战术背心：按新背心的槽位数改造，不回收装备
            ThingComp_GearVest other = FindOtherWornVest(pawn);
            if (other != null)
            {
                if (comp != null)
                {
                    comp.slotCount = other.Props.slotCount;
                    ApplyCategories(comp);
                    comp.EnsureSlots();
                }
                return;
            }

            if (comp != null) comp.RecoverAllEquips(true);
            pawn.health.RemoveHediff(hediff);
        }

        private ThingComp_GearVest FindOtherWornVest(Pawn pawn)
        {
            if (pawn.apparel == null) return null;
            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return null;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel == null) continue;
                ThingComp_GearVest vest = apparel.TryGetComp<ThingComp_GearVest>();
                if (vest != null && vest != this) return vest;
            }
            return null;
        }
    }
}
