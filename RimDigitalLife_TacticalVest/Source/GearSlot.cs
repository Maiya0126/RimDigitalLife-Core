using Verse;

namespace RimDigitalLife.TacticalVest
{
    public enum GearSlotState
    {
        Empty,
        Equipped
    }

    /// <summary>
    /// 单个悬浮装备槽的状态。装备本体是 Pawn 身上的 Hediff，槽位只负责持有引用与存档同步。
    /// </summary>
    public class GearSlot : IExposable
    {
        public GearSlotState state = GearSlotState.Empty;
        public int equipHediffLoadId = -1;

        /// <summary>本轮低耐久已经提示过，修复或耐久回升后重置，避免反复刷屏。</summary>
        public bool lowDurabilityWarned;

        /// <summary>是否显示该槽位的悬浮装备，仅影响绘制。</summary>
        public bool showFloating = true;

        private Hediff equipHediff;

        public Hediff EquipHediff => equipHediff;

        public bool IsEmpty => equipHediff == null;

        public void SetEquip(Hediff hediff)
        {
            equipHediff = hediff;
            equipHediffLoadId = hediff != null ? hediff.loadID : -1;
            state = hediff != null ? GearSlotState.Equipped : GearSlotState.Empty;
        }

        public void ClearEquip()
        {
            equipHediff = null;
            equipHediffLoadId = -1;
            state = GearSlotState.Empty;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref state, "TV_slotState", GearSlotState.Empty);
            Scribe_Values.Look(ref equipHediffLoadId, "TV_slotHediffLoadId", -1);
            Scribe_Values.Look(ref showFloating, "TV_slotShowFloating", true);
        }
    }
}
