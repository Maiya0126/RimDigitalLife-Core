using System.Collections.Generic;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮装备物品与 HediffDef 的双向查找表，懒构建。</summary>
    public static class TVGearRegistry
    {
        private static Dictionary<ThingDef, HediffDef> itemToHediff;
        private static Dictionary<HediffDef, ThingDef> hediffToItem;
        private static Dictionary<HediffDef, string> hediffToCategory;

        private static void Build()
        {
            if (itemToHediff != null) return;
            itemToHediff = new Dictionary<ThingDef, HediffDef>();
            hediffToItem = new Dictionary<HediffDef, ThingDef>();
            hediffToCategory = new Dictionary<HediffDef, string>();

            List<HediffDef> all = DefDatabase<HediffDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                HediffDef def = all[i];
                TVGearItemExtension ext = def.GetModExtension<TVGearItemExtension>();
                if (ext == null || ext.itemDef == null) continue;
                // 娱乐悬浮套件已移除：保留 Def 仅用于旧存档兼容，不参与装备与制作入口
                if (def == TVDefOf.TV_Hediff_GameSuite || ext.itemDef == TVDefOf.TV_Equip_GameSuite) continue;
                itemToHediff[ext.itemDef] = def;
                hediffToItem[def] = ext.itemDef;
                hediffToCategory[def] = ext.gearCategory;
            }
        }

        /// <summary>Def 重载后调用，丢弃旧缓存。</summary>
        public static void Reset()
        {
            itemToHediff = null;
            hediffToItem = null;
            hediffToCategory = null;
        }

        /// <summary>装备分类，未标注时返回 null。</summary>
        public static string CategoryOf(HediffDef hediffDef)
        {
            Build();
            if (hediffDef == null) return null;
            string result;
            return hediffToCategory.TryGetValue(hediffDef, out result) ? result : null;
        }

        public static Dictionary<ThingDef, HediffDef> ItemToHediff
        {
            get
            {
                Build();
                return itemToHediff;
            }
        }

        public static bool TryGetHediff(ThingDef itemDef, out HediffDef hediffDef)
        {
            Build();
            hediffDef = null;
            if (itemDef == null) return false;
            return itemToHediff.TryGetValue(itemDef, out hediffDef);
        }

        public static ThingDef ItemFor(HediffDef hediffDef)
        {
            Build();
            if (hediffDef == null) return null;
            ThingDef result;
            return hediffToItem.TryGetValue(hediffDef, out result) ? result : null;
        }

        public static bool IsGearHediff(HediffDef def)
        {
            Build();
            return def != null && hediffToItem.ContainsKey(def);
        }
    }
}
