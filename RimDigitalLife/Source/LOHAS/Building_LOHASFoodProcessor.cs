using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊中央处理设备（2x2）：Building_Storage扫描全部占格上的营养材料，
    /// 收入机内（物品立即消失、不腐坏）并按固定速率缓慢转化为营养值储存，
    /// 同电网出餐终端与医疗舱共享取用。gizmo显示营养储存条并调节自动转化阈值。
    /// 参考Replimat Hopper/FeedTank合并简化（CC BY-SA 4.0）。
    /// </summary>
    public class Building_LOHASFoodProcessor : Building_Storage
    {
        private const int ScanInterval = 15;
        private const float ConversionPerSecond = 1f; // 每游戏秒转化1点营养（慢转化）
        private const float StoredNutritionMaxConst = 2000f;

        private float storedNutrition;
        private float pendingNutrition;
        private float autoConvertThreshold = StoredNutritionMaxConst;

        private CompPowerTrader powerComp;

        public float StoredNutrition => storedNutrition;

        public float PendingNutrition => pendingNutrition;

        public float StoredNutritionMax => StoredNutritionMaxConst;

        public float StoredNutritionPct => storedNutrition / StoredNutritionMax;

        public float AutoConvertThreshold => autoConvertThreshold;

        public float ThresholdPct => autoConvertThreshold / StoredNutritionMax;

        public float AmountCanAccept => StoredNutritionMax - storedNutrition - pendingNutrition;

        /// <summary>是否正在转化（有待转化量、已通电且未达阈值）：驱动蓝色呼吸光环。</summary>
        public bool IsConverting => pendingNutrition > 0.004f && PoweredOn && storedNutrition < Mathf.Min(autoConvertThreshold, StoredNutritionMax) - 0.001f;

        public void AddNutrition(float amount)
        {
            storedNutrition = Math.Min(storedNutrition + amount, StoredNutritionMax);
        }

        public void DrawNutrition(float amount)
        {
            storedNutrition = Math.Max(storedNutrition - amount, 0f);
        }

        public void SetAutoConvertThreshold(float value)
        {
            autoConvertThreshold = Mathf.Clamp(value, 0f, StoredNutritionMax);
        }

        private CompPowerTrader TraderPowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());

        public bool PoweredOn => TraderPowerComp != null && TraderPowerComp.PowerOn;

        /// <summary>枚举同电网在线的处理核心（仿Replimat GetTanks，CC BY-SA 4.0）。</summary>
        public static IEnumerable<Building_LOHASFoodProcessor> ProcessorsOnNetwork(Building b)
        {
            var net = b.GetComp<CompPower>()?.PowerNet;
            if (net?.Map == null)
            {
                yield break;
            }
            foreach (var t in net.Map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial))
            {
                if (t is Building_LOHASFoodProcessor p && p.PoweredOn
                    && p.GetComp<CompPower>()?.PowerNet == net)
                {
                    yield return p;
                }
            }
        }

        public static float NetworkNutrition(Building b)
        {
            return ProcessorsOnNetwork(b).Sum(p => p.StoredNutrition);
        }

        public static bool NetworkHasNutrition(Building b, float amount)
        {
            return NetworkNutrition(b) >= amount;
        }

        /// <summary>从同电网核心逐个扣营养（出餐终端/医疗舱/育婴舱调用）。</summary>
        public static void DrawNetworkNutrition(Building b, float amount)
        {
            foreach (var p in ProcessorsOnNetwork(b))
            {
                if (amount <= 0f)
                {
                    break;
                }
                float take = Math.Min(amount, p.StoredNutrition);
                p.DrawNutrition(take);
                amount -= take;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (TraderPowerComp == null || !TraderPowerComp.PowerOn)
            {
                return;
            }

            // 渐进转化：待转化营养按固定速率进入储存（慢转化，不瞬间完成），达到阈值后停止
            float limit = Mathf.Min(autoConvertThreshold, StoredNutritionMax);
            if (pendingNutrition > 0f && storedNutrition < limit)
            {
                float step = Mathf.Min(pendingNutrition, ConversionPerSecond / 60f);
                step = Mathf.Min(step, limit - storedNutrition);
                storedNutrition += step;
                pendingNutrition -= step;
                if (pendingNutrition < 0.0001f)
                {
                    pendingNutrition = 0f;
                }
            }

            if (Gen.IsHashIntervalTick(this, ScanInterval))
            {
                TryAbsorbItems();
            }
        }

        /// <summary>扫描建筑全部占格：把允许入储的营养材料收入机内变为待转化营养。</summary>
        private void TryAbsorbItems()
        {
            float limit = Mathf.Min(autoConvertThreshold, StoredNutritionMax);
            float space = limit - (storedNutrition + pendingNutrition);
            if (space <= 0.0001f)
            {
                return;
            }

            List<Thing> items = new List<Thing>();
            foreach (IntVec3 cell in GenAdj.OccupiedRect(this))
            {
                items.AddRange(Map.thingGrid.ThingsListAtFast(cell));
            }
            foreach (Thing x in items)
            {
                if (space <= 0.0001f)
                {
                    break;
                }
                if (x == null || x.Destroyed || !x.Spawned)
                {
                    continue;
                }
                if (x.def.ingestible == null || x.def.ingestible.CachedNutrition <= 0f)
                {
                    continue;
                }
                if (!settings.AllowedToAccept(x))
                {
                    continue;
                }
                float per = x.def.ingestible.CachedNutrition;
                int take = Mathf.Min(x.stackCount, Mathf.FloorToInt(space / per));
                if (take <= 0)
                {
                    continue;
                }
                pendingNutrition += take * per;
                space -= take * per;
                if (take >= x.stackCount)
                {
                    x.Destroy();
                }
                else
                {
                    x.SplitOff(take).Destroy();
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storedNutrition, "storedNutrition", 0f);
            Scribe_Values.Look(ref pendingNutrition, "pendingNutrition", 0f);
            Scribe_Values.Look(ref autoConvertThreshold, "autoConvertThreshold", StoredNutritionMaxConst);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            yield return new Gizmo_LOHASNutritionBar(this);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "LOHAS_Processor_NutritionStored".Translate(storedNutrition.ToString("0.#"), StoredNutritionMax.ToString("0"));
            string pendingLine = "LOHAS_Processor_Pending".Translate(pendingNutrition.ToString("0.#"));
            string thresholdLine = "LOHAS_Processor_Threshold".Translate(Mathf.RoundToInt(ThresholdPct * 100f).ToString());
            string result = line + "\n" + pendingLine + "\n" + thresholdLine;
            return string.IsNullOrEmpty(baseStr) ? result : baseStr + "\n" + result;
        }
    }

    /// <summary>
    /// 膳坊营养储存条gizmo：显示储存量/上限、待转化量与阈值刻度，点击弹出阈值滑条。
    /// </summary>
    public class Gizmo_LOHASNutritionBar : Gizmo
    {
        private readonly Building_LOHASFoodProcessor processor;

        public Gizmo_LOHASNutritionBar(Building_LOHASFoodProcessor processor)
        {
            this.processor = processor;
            Order = -90f;
        }

        public override float GetWidth(float maxWidth)
        {
            return 200f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), Height);
            Widgets.DrawBoxSolid(rect, new Color(0.12f, 0.14f, 0.17f, 0.9f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), new Color(0.4f, 0.45f, 0.5f, 0.8f));
            TooltipHandler.TipRegion(rect, "LOHAS_Processor_Gizmo_Desc".Translate());

            bool clicked = Widgets.ButtonInvisible(rect);
            if (clicked)
            {
                OpenThresholdDialog();
            }

            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            GameFont prevFont = Text.Font;
            try
            {
                float pad = 8f;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.78f, 0.86f, 0.95f, 1f);
                Widgets.Label(new Rect(rect.x + pad, rect.y + 4f, rect.width - pad * 2f, 16f), "LOHAS_Processor_Gizmo_Label".Translate());
                Text.Anchor = TextAnchor.UpperRight;
                GUI.color = Color.white;
                Widgets.Label(new Rect(rect.x + pad, rect.y + 4f, rect.width - pad * 2f, 16f),
                    processor.StoredNutrition.ToString("0") + " / " + processor.StoredNutritionMax.ToString("0"));

                // 储存条
                float barY = rect.y + 24f;
                Rect barRect = new Rect(rect.x + pad, barY, rect.width - pad * 2f, 14f);
                Widgets.DrawBoxSolid(barRect, new Color(0.28f, 0.31f, 0.35f, 1f));
                float fillPct = Mathf.Clamp01(processor.StoredNutritionPct);
                if (fillPct > 0f)
                {
                    Widgets.DrawBoxSolid(new Rect(barRect.x + 1f, barRect.y + 1f, (barRect.width - 2f) * fillPct, barRect.height - 2f), new Color(0.35f, 0.65f, 1f, 1f));
                }
                // 待转化覆盖段（青色）
                float pendEnd = Mathf.Clamp01((processor.StoredNutrition + processor.PendingNutrition) / processor.StoredNutritionMax);
                float pendStart = fillPct;
                if (pendEnd > pendStart)
                {
                    Widgets.DrawBoxSolid(new Rect(barRect.x + 1f + (barRect.width - 2f) * pendStart, barRect.y + 1f, (barRect.width - 2f) * (pendEnd - pendStart), barRect.height - 2f), new Color(0.25f, 0.85f, 0.75f, 0.9f));
                }
                // 阈值刻度线
                float thX = barRect.x + 1f + (barRect.width - 2f) * Mathf.Clamp01(processor.ThresholdPct);
                Widgets.DrawBoxSolid(new Rect(thX, barRect.y - 1f, 2f, barRect.height + 2f), new Color(1f, 0.85f, 0.3f, 1f));

                // 底部文字：待转化 + 阈值
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.7f, 0.78f, 0.86f, 1f);
                Widgets.Label(new Rect(rect.x + pad, barY + 18f, rect.width - pad * 2f, 16f),
                    "LOHAS_Processor_Gizmo_PendingShort".Translate(processor.PendingNutrition.ToString("0.#")));
                Text.Anchor = TextAnchor.UpperRight;
                GUI.color = new Color(1f, 0.85f, 0.3f, 1f);
                Widgets.Label(new Rect(rect.x + pad, barY + 18f, rect.width - pad * 2f, 16f),
                    "LOHAS_Processor_Threshold".Translate(Mathf.RoundToInt(processor.ThresholdPct * 100f).ToString()));
            }
            finally
            {
                GUI.color = prevColor;
                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
            }

            if (clicked)
            {
                return new GizmoResult(GizmoState.Interacted, Event.current);
            }
            return new GizmoResult(GizmoState.Clear);
        }

        private void OpenThresholdDialog()
        {
            int startPct = Mathf.RoundToInt(processor.ThresholdPct * 100f);
            Find.WindowStack.Add(new Dialog_Slider("LOHAS_Processor_ThresholdDialog".Translate(), 0, 100,
                delegate (int v)
                {
                    processor.SetAutoConvertThreshold(v / 100f * processor.StoredNutritionMax);
                }, startPct, 5f));
        }
    }
}
