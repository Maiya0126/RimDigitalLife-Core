using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 移动设备协同：脚部穿着带 RimDigital_MobilityItem 标签的 Core 移动装备时，
    /// 投掷与掩体部署距离提升 25%，部署态装备回收速度提升 50%。
    /// </summary>
    public static class TVMobilityUtility
    {
        public const string MobilityTag = "RimDigital_MobilityItem";
        public const string KangarooSuitDefName = "Apparel_KangarooPowerSuit";

        public static bool HasMobilityGear(Pawn pawn)
        {
            if (pawn == null || pawn.apparel == null) return false;
            IReadOnlyList<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return false;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                ThingDef def = apparel != null ? apparel.def : null;
                if (def == null) continue;
                if (def.defName == KangarooSuitDefName) return true;
                if (def.apparel != null && def.apparel.tags != null && def.apparel.tags.Contains(MobilityTag)) return true;
            }
            return false;
        }

        public static float RangeFactor(Pawn pawn)
        {
            return HasMobilityGear(pawn) ? 1.25f : 1f;
        }

        public static int RecallTicks(Pawn pawn, int baseTicks)
        {
            if (baseTicks <= 0) return baseTicks;
            if (!HasMobilityGear(pawn)) return baseTicks;
            return Mathf.Max(1, Mathf.RoundToInt(baseTicks / 1.5f));
        }
    }
}
