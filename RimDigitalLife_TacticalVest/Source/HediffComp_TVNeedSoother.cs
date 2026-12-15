using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_TVNeedSoother : HediffCompProperties
    {
        /// <summary>要维持的 NeedDef 名（如 Play、Food、Learning）。</summary>
        public List<string> needDefNames = new List<string>();

        /// <summary>维持到的需求比例下限。</summary>
        public float floorLevel = 0.85f;

        /// <summary>每次检查最多补多少比例，避免瞬间拉满。</summary>
        public float raisePerInterval = 0.08f;

        public int checkIntervalTicks = 250;

        /// <summary>只对婴儿期生效（婴儿安抚、喂食套件用）。</summary>
        public bool babyStagesOnly;

        public HediffCompProperties_TVNeedSoother()
        {
            compClass = typeof(HediffComp_TVNeedSoother);
        }
    }

    /// <summary>
    /// 需求维持：定期把指定需求抬到下限之上。用于婴儿安抚（Play）与喂食（Food）套件。
    /// </summary>
    public class HediffComp_TVNeedSoother : HediffComp
    {
        private int accum;

        public HediffCompProperties_TVNeedSoother Props => (HediffCompProperties_TVNeedSoother)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Props == null || Props.needDefNames == null || Props.needDefNames.Count == 0) return;

            int interval = Props.checkIntervalTicks > 0 ? Props.checkIntervalTicks : 250;
            accum++;
            if (accum < interval) return;
            accum = 0;

            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || pawn.needs == null) return;
            if (Props.babyStagesOnly && !TVPawnUtility.IsBabyStage(pawn)) return;

            for (int i = 0; i < Props.needDefNames.Count; i++)
            {
                Need need = FindNeed(pawn, Props.needDefNames[i]);
                if (need == null) continue;
                float current = need.CurLevelPercentage;
                if (current >= Props.floorLevel) continue;
                need.CurLevelPercentage = Mathf.Min(Props.floorLevel, current + Props.raisePerInterval);
            }
        }

        private static Need FindNeed(Pawn pawn, string defName)
        {
            if (defName.NullOrEmpty() || pawn.needs == null) return null;
            List<Need> all = pawn.needs.AllNeeds;
            if (all == null) return null;
            for (int i = 0; i < all.Count; i++)
            {
                Need need = all[i];
                if (need != null && need.def != null && need.def.defName == defName) return need;
            }
            return null;
        }

        /// <summary>健康状态提示里显示维持的需求与当前水平。</summary>
        public override string CompTipStringExtra
        {
            get
            {
                Pawn pawn = parent != null ? parent.pawn : null;
                if (pawn == null || pawn.needs == null || Props == null || Props.needDefNames == null) return null;

                string parts = null;
                for (int i = 0; i < Props.needDefNames.Count; i++)
                {
                    Need need = FindNeed(pawn, Props.needDefNames[i]);
                    if (need == null) continue;
                    string one = need.LabelCap + " " + (need.CurLevelPercentage * 100f).ToString("F0") + "%";
                    parts = parts == null ? one : parts + " / " + one;
                }
                if (parts == null) return null;
                return "TV_Tip_NeedSoother".Translate(parts);
            }
        }
    }
}
