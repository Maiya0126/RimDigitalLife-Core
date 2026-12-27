using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 医疗舱「体检报告」页签：纸质体检报告样式。
    /// 左栏为各次体检列表，右栏为报告正文（受检者、时间、异常清单、判定、建议、结论），
    /// 底部可一键预约送舱治疗。空状态显示「尚未体检」。
    /// </summary>
    public class ITab_LOHASHealthReport : ITab
    {
        private const float Pad = 12f;
        private const float ListWidth = 150f;
        private const float RowHeight = 42f;

        private int selectedIndex;
        private Vector2 listScroll;
        private Vector2 bodyScroll;

        private static readonly Color PaperColor = new Color(0.96f, 0.94f, 0.87f);
        private static readonly Color InkColor = new Color(0.16f, 0.14f, 0.12f);
        private static readonly Color FrameColor = new Color(0.45f, 0.4f, 0.33f);
        private static readonly Color SelectColor = new Color(0.86f, 0.82f, 0.72f);
        private static readonly Color TreatableColor = new Color(0.13f, 0.45f, 0.2f);
        private static readonly Color SurgeryColor = new Color(0.62f, 0.36f, 0.04f);
        private static readonly Color UntreatableColor = new Color(0.55f, 0.15f, 0.15f);

        public ITab_LOHASHealthReport()
        {
            labelKey = "LOHAS_HealthTab_Label";
            tutorTag = "LOHASHealthReport";
            size = new Vector2(660f, 480f);
        }

        public override bool IsVisible => SelObject is Building_LOHASMedPod;

        private Building_LOHASMedPod SelPod => SelObject as Building_LOHASMedPod;

        protected override void FillTab()
        {
            Building_LOHASMedPod pod = SelPod;
            if (pod == null)
            {
                return;
            }

            Rect full = new Rect(0f, 0f, size.x, size.y);
            Widgets.DrawBoxSolid(full, FrameColor);
            Rect paper = full.ContractedBy(3f);
            Widgets.DrawBoxSolid(paper, PaperColor);

            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            GameFont prevFont = Text.Font;
            try
            {
                IReadOnlyList<LOHASHealthReport> reports = pod.Reports;
                if (reports == null || reports.Count == 0)
                {
                    DrawEmpty(paper);
                    return;
                }
                selectedIndex = Mathf.Clamp(selectedIndex, 0, reports.Count - 1);

                Rect listRect = new Rect(paper.x + Pad, paper.y + Pad, ListWidth, paper.height - Pad * 2f);
                DrawReportList(reports, listRect);
                Widgets.DrawBoxSolid(new Rect(listRect.xMax + Pad * 0.5f, paper.y + Pad, 1f, paper.height - Pad * 2f), FrameColor);

                Rect body = new Rect(listRect.xMax + Pad, paper.y + Pad, paper.xMax - listRect.xMax - Pad * 2f, paper.height - Pad * 2f);
                DrawReportBody(pod, reports[selectedIndex], body);
            }
            finally
            {
                GUI.color = prevColor;
                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
            }
        }

        private void DrawEmpty(Rect paper)
        {
            Text.Anchor = TextAnchor.UpperCenter;
            GUI.color = InkColor;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(paper.x, paper.y + 30f, paper.width, 34f), "LOHAS_HealthReport_Title".Translate());
            Text.Font = GameFont.Tiny;
            GUI.color = FrameColor;
            Widgets.Label(new Rect(paper.x, paper.y + 64f, paper.width, 20f), "LOHAS_HealthReport_Subtitle".Translate());
            Widgets.DrawBoxSolid(new Rect(paper.x + 60f, paper.y + 90f, paper.width - 120f, 1f), FrameColor);
            Text.Font = GameFont.Small;
            GUI.color = InkColor;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(paper.x + 40f, paper.y + paper.height * 0.5f - 30f, paper.width - 80f, 60f), "LOHAS_HealthReport_Empty".Translate());
            Text.Font = GameFont.Tiny;
            GUI.color = FrameColor;
            Text.Anchor = TextAnchor.LowerCenter;
            Widgets.Label(new Rect(paper.x, paper.yMax - 26f, paper.width, 20f), "LOHAS_HealthReport_Footer".Translate());
        }

        private void DrawReportList(IReadOnlyList<LOHASHealthReport> reports, Rect rect)
        {
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Tiny;
            GUI.color = FrameColor;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 18f), "LOHAS_HealthReport_ListHeader".Translate());

            Rect view = new Rect(rect.x, rect.y + 20f, rect.width, rect.height - 20f);
            Rect content = new Rect(0f, 0f, view.width - 16f, reports.Count * 48f);
            Widgets.BeginScrollView(view, ref listScroll, content);
            for (int i = 0; i < reports.Count; i++)
            {
                LOHASHealthReport r = reports[i];
                if (r == null)
                {
                    continue;
                }
                Rect btn = new Rect(0f, i * 48f, content.width, 44f);
                if (i == selectedIndex)
                {
                    Widgets.DrawBoxSolid(btn, SelectColor);
                }
                if (Widgets.ButtonInvisible(btn))
                {
                    selectedIndex = i;
                    bodyScroll = Vector2.zero;
                }
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = InkColor;
                Widgets.Label(new Rect(btn.x + 6f, btn.y + 4f, btn.width - 10f, 22f), r.pawnName ?? "");
                Text.Font = GameFont.Tiny;
                GUI.color = FrameColor;
                Widgets.Label(new Rect(btn.x + 6f, btn.y + 23f, btn.width - 10f, 18f), GenDate.DateShortStringAt(GenDate.TickGameToAbs((int)r.scanTick), Vector2.zero));
            }
            Widgets.EndScrollView();
        }

        private void DrawReportBody(Building_LOHASMedPod pod, LOHASHealthReport report, Rect rect)
        {
            // 抬头
            Text.Anchor = TextAnchor.UpperCenter;
            Text.Font = GameFont.Medium;
            GUI.color = InkColor;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 30f), "LOHAS_HealthReport_Title".Translate());
            Text.Font = GameFont.Tiny;
            GUI.color = FrameColor;
            Widgets.Label(new Rect(rect.x, rect.y + 29f, rect.width, 18f), "LOHAS_HealthReport_Subtitle".Translate());
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y + 50f, rect.width, 1f), FrameColor);

            // 受检者/时间
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = InkColor;
            float y = rect.y + 56f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 22f), "LOHAS_HealthReport_Patient".Translate(report.pawnName ?? ""));
            GUI.color = FrameColor;
            Text.Font = GameFont.Tiny;
            string dateStr = GenDate.DateFullStringAt(GenDate.TickGameToAbs((int)report.scanTick), Vector2.zero);
            Widgets.Label(new Rect(rect.x, y + 23f, rect.width, 18f), "LOHAS_HealthReport_Date".Translate(dateStr));
            y += 46f;

            // 异常清单
            float listHeight = Mathf.Max(80f, rect.yMax - y - 96f);
            Rect view = new Rect(rect.x, y, rect.width, listHeight);
            Widgets.DrawBoxSolid(new Rect(view.x, view.y - 2f, view.width, 1f), FrameColor);
            if (report.findings == null || report.findings.Count == 0)
            {
                Text.Font = GameFont.Small;
                GUI.color = InkColor;
                Widgets.Label(new Rect(view.x, view.y + 6f, view.width, 24f), "LOHAS_HealthReport_NoFindings".Translate());
            }
            else
            {
                Rect content = new Rect(0f, 0f, view.width - 16f, report.findings.Count * RowHeight);
                Widgets.BeginScrollView(view, ref bodyScroll, content);
                for (int i = 0; i < report.findings.Count; i++)
                {
                    LOHASHealthFinding f = report.findings[i];
                    if (f == null)
                    {
                        continue;
                    }
                    DrawFindingRow(f, new Rect(0f, i * RowHeight, content.width, RowHeight));
                }
                Widgets.EndScrollView();
            }
            Widgets.DrawBoxSolid(new Rect(rect.x, y + listHeight + 2f, rect.width, 1f), FrameColor);

            // 结论摘要
            float bottomY = y + listHeight + 8f;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = FrameColor;
            Widgets.Label(new Rect(rect.x, bottomY, rect.width, 18f), "LOHAS_HealthReport_Summary".Translate(
                report.CountOf(LOHASFindingKind.TreatableInPod),
                report.CountOf(LOHASFindingKind.NeedsSurgery),
                report.CountOf(LOHASFindingKind.Untreatable)));
            bottomY += 22f;

            // 一键预约送舱治疗
            bool actionable = report.HasActionable;
            Rect btnRect = new Rect(rect.x, bottomY, rect.width, 30f);
            Color saved = GUI.color;
            GUI.color = actionable ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            if (Widgets.ButtonText(btnRect, "LOHAS_HealthReport_ScheduleBtn".Translate(), true, true, actionable) && actionable)
            {
                ScheduleFromReport(pod, report);
            }
            GUI.color = saved;

            // 落款
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.LowerCenter;
            GUI.color = FrameColor;
            Widgets.Label(new Rect(rect.x, rect.yMax - 18f, rect.width, 18f), "LOHAS_HealthReport_Footer".Translate());
        }

        private void DrawFindingRow(LOHASHealthFinding f, Rect row)
        {
            Color verdictColor;
            switch (f.Kind)
            {
                case LOHASFindingKind.TreatableInPod:
                    verdictColor = TreatableColor;
                    break;
                case LOHASFindingKind.NeedsSurgery:
                    verdictColor = SurgeryColor;
                    break;
                default:
                    verdictColor = UntreatableColor;
                    break;
            }

            string itemText = string.IsNullOrEmpty(f.partLabel) ? (f.label ?? "") : (f.label ?? "") + " · " + f.partLabel;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = InkColor;
            Widgets.Label(new Rect(row.x, row.y + 3f, row.width - 146f, 22f), itemText);

            string verdictKey = "LOHAS_HealthFinding_" + f.Kind;
            GUI.color = verdictColor;
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(row.x + row.width - 146f, row.y + 4f, 146f, 22f), verdictKey.Translate());

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = FrameColor;
            string advice = (verdictKey + "_Advice").Translate();
            if (!string.IsNullOrEmpty(f.severityText))
            {
                advice = advice + "  (" + f.severityText + ")";
            }
            Widgets.Label(new Rect(row.x, row.y + 24f, row.width, 16f), advice);
            Widgets.DrawBoxSolid(new Rect(row.x, row.yMax - 1f, row.width, 1f), new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.25f));
        }

        private void ScheduleFromReport(Building_LOHASMedPod pod, LOHASHealthReport report)
        {
            if (pod == null || report == null)
            {
                return;
            }
            if (!report.HasActionable)
            {
                Messages.Message("LOHAS_HealthReport_ScheduleNoActionable".Translate(report.pawnName ?? ""), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!pod.ProcessReady)
            {
                Messages.Message("LOHAS_HealthReport_ScheduleBusy".Translate(pod.LabelShort), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Pawn pawn = pod.Map?.mapPawns?.AllPawns?.FirstOrDefault(p => p.thingIDNumber == report.pawnId);
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Downed || !pawn.CanReach(pod, PathEndMode.OnCell, Danger.Deadly))
            {
                Messages.Message("LOHAS_HealthReport_ScheduleUnreachable".Translate(report.pawnName ?? ""), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Job job = JobMaker.MakeJob(LOHASMedPodDef.LOHAS_PatientGoToMedPod, pod);
            job.count = 1;
            if (pawn.jobs.TryTakeOrderedJob(job))
            {
                Messages.Message("LOHAS_HealthReport_ScheduleOk".Translate(pawn.LabelShort, pod.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message("LOHAS_HealthReport_ScheduleUnreachable".Translate(pawn.LabelShort), MessageTypeDefOf.RejectInput, false);
            }
        }
    }
}
