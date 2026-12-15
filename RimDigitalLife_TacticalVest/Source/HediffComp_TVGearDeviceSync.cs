using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_TVGearDeviceSync : HediffCompProperties
    {
        public int checkIntervalTicks = 200;

        /// <summary>数码设备 apparel 的 tags，命中即计入协同件数。</summary>
        public List<string> deviceTags = new List<string>();

        public HediffCompProperties_TVGearDeviceSync()
        {
            compClass = typeof(HediffComp_TVGearDeviceSync);
        }
    }

    /// <summary>
    /// 数码设备协同：按穿戴的 Core 数码设备件数，把 Hediff 推到第 1/2/3 个 stage 区间。
    /// </summary>
    public class HediffComp_TVGearDeviceSync : HediffComp
    {
        private int accum;

        public HediffCompProperties_TVGearDeviceSync Props => (HediffCompProperties_TVGearDeviceSync)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            int interval = Props != null && Props.checkIntervalTicks > 0 ? Props.checkIntervalTicks : 200;
            accum++;
            if (accum < interval) return;
            accum = 0;

            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null) return;

            float want = CountDeviceTier(pawn) + 1f;
            if (!Mathf.Approximately(parent.Severity, want)) parent.Severity = want;
        }

        /// <summary>穿戴的数码设备件数。</summary>
        private int CountDevices(Pawn pawn)
        {
            if (pawn.apparel == null || Props == null || Props.deviceTags == null) return 0;
            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return 0;

            int count = 0;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel == null || apparel.def == null || apparel.def.apparel == null) continue;
                List<string> tags = apparel.def.apparel.tags;
                if (tags == null) continue;
                for (int j = 0; j < tags.Count; j++)
                {
                    if (Props.deviceTags.Contains(tags[j]))
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        /// <summary>返回 0 / 1 / 2 三档索引：0 件、1-2 件、3 件及以上。</summary>
        private int CountDeviceTier(Pawn pawn)
        {
            int count = CountDevices(pawn);
            if (count <= 0) return 0;
            if (count < 3) return 1;
            return 2;
        }

        /// <summary>健康状态提示里显示当前协同件数与研究速度加成，让玩家一眼看到三档效果。</summary>
        public override string CompTipStringExtra
        {
            get
            {
                Pawn pawn = parent != null ? parent.pawn : null;
                if (pawn == null) return null;
                int tier = CountDeviceTier(pawn);
                int percent = tier == 0 ? 0 : (tier == 1 ? 10 : 20);
                return "TV_Tip_DeviceSync".Translate(CountDevices(pawn).ToString(), percent.ToString());
            }
        }
    }
}
