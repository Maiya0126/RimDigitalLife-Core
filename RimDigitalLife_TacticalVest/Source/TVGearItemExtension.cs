using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 装备 Hediff 与地面物品 ThingDef 的映射。挂在 HediffDef 的 modExtensions 上。
    /// gearCategory 用于槽位限制（例如新生儿包被只接受 care 类套件）。
    /// </summary>
    public class TVGearItemExtension : DefModExtension
    {
        public ThingDef itemDef;

        /// <summary>装备分类：combat / defense / mobility / work / care。</summary>
        public string gearCategory;
    }
}
