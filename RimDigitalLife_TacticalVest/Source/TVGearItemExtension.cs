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

        /// <summary>是否允许通过槽位的部署按钮掷到地面部署。</summary>
        public bool deployable;

        /// <summary>是否为脚下位装备：固定绘制在小人脚下，且同一个人身上只允许装备一件。</summary>
        public bool footOnly;

        /// <summary>是否为背部翅膀飞行装备：绘制在小人背部，且与脚下推进单元互斥（同人限装一件飞行核心）。</summary>
        public bool wingGear;
    }
}
