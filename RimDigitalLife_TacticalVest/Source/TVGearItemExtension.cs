using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 装备 Hediff 与地面物品 ThingDef 的映射。挂在 HediffDef 的 modExtensions 上。
    /// </summary>
    public class TVGearItemExtension : DefModExtension
    {
        public ThingDef itemDef;
    }
}
