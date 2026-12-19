using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>装备分类对应的显示颜色，物品标签用富文本十六进制，Hediff 用 XML defaultLabelColor 保持一致。</summary>
    public static class TVGearColors
    {
        public static string HexFor(string category)
        {
            switch (category)
            {
                case "combat": return "FF7A59";
                case "defense": return "4FC3F7";
                case "mobility": return "FFD54F";
                case "work": return "66BB6A";
                case "care": return "E08CE8";
                default: return null;
            }
        }
    }

    public class ThingCompProperties_TVLabelColor : CompProperties
    {
        public ThingCompProperties_TVLabelColor()
        {
            compClass = typeof(ThingComp_TVLabelColor);
        }
    }

    /// <summary>按所属装备分类给物品名称着色。</summary>
    public class ThingComp_TVLabelColor : ThingComp
    {
        public override string TransformLabel(string label)
        {
            if (string.IsNullOrEmpty(label) || parent == null || parent.def == null) return label;
            HediffDef hediffDef;
            if (!TVGearRegistry.TryGetHediff(parent.def, out hediffDef)) return label;
            string hex = TVGearColors.HexFor(TVGearRegistry.CategoryOf(hediffDef));
            if (hex == null) return label;
            return "<color=#" + hex + ">" + label + "</color>";
        }
    }
}
