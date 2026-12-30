using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>耐久换算：Hediff severity 与物品 HitPoints 双向映射。</summary>
    public static class GearDurability
    {
        public static float BaseOf(HediffDef def)
        {
            if (def == null) return 100f;
            HediffCompProperties_TVGearQuality props = def.CompProps<HediffCompProperties_TVGearQuality>();
            if (props != null && props.baseDurability > 0f) return props.baseDurability;
            if (def.maxSeverity > 0f && def.maxSeverity < 1000000f) return def.maxSeverity;
            return 100f;
        }

        public static float MultiplierFor(QualityCategory quality)
        {
            switch (quality)
            {
                case QualityCategory.Awful: return 0.8f;
                case QualityCategory.Poor: return 0.9f;
                case QualityCategory.Normal: return 1.0f;
                case QualityCategory.Good: return 1.1f;
                case QualityCategory.Excellent: return 1.2f;
                case QualityCategory.Masterwork: return 1.45f;
                case QualityCategory.Legendary: return 1.65f;
                default: return 1.0f;
            }
        }

        public static float CeilingOf(HediffDef def, QualityCategory quality, ThingDef stuff)
        {
            return BaseOf(def) * MultiplierFor(quality) * StuffMultiplier(stuff);
        }

        public static float CeilingOf(Hediff hediff)
        {
            if (hediff == null) return 100f;
            HediffComp_TVGearQuality comp = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
            if (comp != null) return comp.Ceiling;
            return BaseOf(hediff.def);
        }

        public static float ItemMaxHp(ThingDef itemDef, ThingDef stuff)
        {
            if (itemDef == null) return 100f;
            float value = itemDef.GetStatValueAbstract(StatDefOf.MaxHitPoints, stuff);
            return value > 0f ? value : 100f;
        }

        public static float ItemHpToSeverity(float itemHp, ThingDef itemDef, HediffDef hediffDef, QualityCategory quality, ThingDef stuff)
        {
            float maxHp = ItemMaxHp(itemDef, stuff);
            float percent = Mathf.Clamp01(itemHp / maxHp);
            float severity = percent * CeilingOf(hediffDef, quality, stuff);
            // severity 必须大于 0，否则 Hediff 会被健康系统自动移除
            if (severity <= GearRepairUtility.BrokenSeverity) severity = GearRepairUtility.BrokenSeverity;
            return severity;
        }

        public static int SeverityToItemHp(float severity, ThingDef itemDef, HediffDef hediffDef, QualityCategory quality, ThingDef stuff)
        {
            float maxHp = ItemMaxHp(itemDef, stuff);
            float ceiling = CeilingOf(hediffDef, quality, stuff);
            int maxInt = Mathf.RoundToInt(maxHp);
            if (ceiling <= 0f) return maxInt;
            int hp = Mathf.RoundToInt(Mathf.Clamp01(severity / ceiling) * maxInt);
            if (hp < 1) hp = 1;
            return hp > maxInt ? maxInt : hp;
        }

        public static float StuffMultiplier(ThingDef stuff)
        {
            // 装备物品现为材料制作（Metallic/Fabric/Leathery），材质影响耐久上限
            if (stuff == null) return 1f;
            float hp = stuff.GetStatValueAbstract(StatDefOf.MaxHitPoints, null);
            return hp > 0f ? Mathf.Clamp(hp / 100f, 0.5f, 2f) : 1f;
        }
    }
}
