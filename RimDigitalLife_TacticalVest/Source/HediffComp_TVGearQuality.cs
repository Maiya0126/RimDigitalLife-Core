using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_TVGearQuality : HediffCompProperties
    {
        public float baseDurability = 100f;

        public HediffCompProperties_TVGearQuality()
        {
            compClass = typeof(HediffComp_TVGearQuality);
        }
    }

    /// <summary>
    /// 记录悬浮装备的品质与材质，并据此推导耐久上限。severity 即当前耐久。
    /// </summary>
    public class HediffComp_TVGearQuality : HediffComp
    {
        public QualityCategory quality = QualityCategory.Normal;
        public ThingDef stuff;

        public HediffCompProperties_TVGearQuality Props => (HediffCompProperties_TVGearQuality)props;

        public float Ceiling => GearDurability.CeilingOf(parent.def, quality, stuff);

        public string QualityLabel => QualityUtility.GetLabel(quality);

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref quality, "TV_gearQuality", QualityCategory.Normal);
            Scribe_Defs.Look(ref stuff, "TV_gearStuff");
        }

        public override string CompLabelInBracketsExtra
        {
            get
            {
                string text = QualityLabel;
                if (stuff != null) text = stuff.LabelCap + " " + text;
                return text;
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                // 设备协同类套件把 severity 当档位使用，没有耐久概念
                if (parent != null && parent.def != null && parent.def.CompProps<HediffCompProperties_TVGearDeviceSync>() != null) return null;
                float current = parent != null ? parent.Severity : 0f;
                return "TV_Tip_Durability".Translate(current.ToString("F0"), Ceiling.ToString("F0"));
            }
        }
    }
}
