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

        /// <summary>是否显示这件背心环绕的悬浮装备。仅影响绘制，不影响任何功能。</summary>
        public bool showFloatingGear = true;

        /// <summary>每个槽位各自的显示开关，随背心存档保存。</summary>
        public List<bool> slotShowFloating = new List<bool>();

        public bool FloatingGearVisible => showFloatingGear;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref showFloatingGear, "TV_showFloatingGear", true);
            Scribe_Collections.Look(ref slotShowFloating, "TV_slotVisibility", LookMode.Value);
            if (slotShowFloating == null) slotShowFloating = new List<bool>();
        }

        public void ToggleFloatingGear()
        {
            showFloatingGear = !showFloatingGear;
        }

        public bool GetSlotVisible(int index)
        {
            if (slotShowFloating == null || index < 0 || index >= slotShowFloating.Count) return true;
            return slotShowFloating[index];
        }

        public void SetSlotVisible(int index, bool visible)
        {
            if (index < 0) return;
            if (slotShowFloating == null) slotShowFloating = new List<bool>();
            while (slotShowFloating.Count <= index) slotShowFloating.Add(true);
            slotShowFloating[index] = visible;
        }

        private void ApplySlotVisibility(HediffComp_GearSlots comp)
        {
            if (comp == null || comp.slots == null) return;
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                if (slot != null) slot.showFloating = GetSlotVisible(i);
            }
        }

        /// <summary>当前穿戴的背心是否允许显示悬浮装备；未穿背心时默认显示。</summary>
        public static bool IsPawnGearVisible(Pawn pawn)
        {
            if (pawn == null || pawn.apparel == null || pawn.apparel.WornApparel == null) return true;
            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel == null) continue;
                ThingComp_GearVest vest = apparel.TryGetComp<ThingComp_GearVest>();
                if (vest != null) return vest.showFloatingGear;
            }
            return true;
        }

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
            ApplySlotVisibility(comp);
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
                    other.ApplyCategories(comp);
                    comp.EnsureSlots();
                    other.ApplySlotVisibility(comp);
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
