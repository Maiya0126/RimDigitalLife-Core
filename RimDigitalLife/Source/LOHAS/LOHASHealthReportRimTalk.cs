using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 穿戴数码设备（带CompDigitalComms的服饰）的小人，其最新一份乐活体检报告会通过RimTalk官方
    /// ContextHookRegistry.InjectPawnSection注入到对话上下文的Health段之后，让RimTalk自然提起。
    /// 反射调用，未安装RimTalk或无穿戴/无报告时静默跳过。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class LOHASHealthReportRimTalk
    {
        private const string ModId = "Maiya.RimDigitalLife";
        private const string SectionName = "LOHAS Health Checkup Report";
        private const int Priority = 100;

        static LOHASHealthReportRimTalk()
        {
            try
            {
                if (!RimTalkBridge.IsRimTalkModActive())
                {
                    return;
                }

                Assembly rimTalk = Assembly.Load("RimTalk");
                Type registryType = rimTalk.GetType("RimTalk.API.ContextHookRegistry", false);
                Type categoryType = rimTalk.GetType("RimTalk.API.ContextCategory", false);
                Type categoriesType = rimTalk.GetType("RimTalk.API.ContextCategories", false);
                Type pawnCategoriesType = categoriesType?.GetNestedType("Pawn", BindingFlags.Public | BindingFlags.Static);
                Type injectPositionType = rimTalk.GetType("RimTalk.API.ContextHookRegistry+InjectPosition", false);
                FieldInfo healthField = pawnCategoriesType?.GetField("Health", BindingFlags.Public | BindingFlags.Static);

                if (registryType == null || categoryType == null || injectPositionType == null || healthField == null)
                {
                    Log.Warning("[RimDigitalLife] RimTalk context API not found, checkup report injection skipped");
                    return;
                }

                MethodInfo injectMethod = registryType.GetMethod(
                    "InjectPawnSection",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string), typeof(string), categoryType, injectPositionType, typeof(Func<Pawn, string>), typeof(int) },
                    null);
                if (injectMethod == null)
                {
                    Log.Warning("[RimDigitalLife] RimTalk InjectPawnSection not found, checkup report injection skipped");
                    return;
                }

                object healthCategory = healthField.GetValue(null);
                object afterPosition = Enum.Parse(injectPositionType, "After");
                injectMethod.Invoke(null, new object[]
                {
                    SectionName,
                    ModId,
                    healthCategory,
                    afterPosition,
                    (Func<Pawn, string>)BuildPawnSection,
                    Priority
                });
                Log.Message("[RimDigitalLife] RimTalk checkup report context hook registered");
            }
            catch (Exception ex)
            {
                Log.Warning("[RimDigitalLife] RimTalk checkup report injection init failed: " + ex.Message);
            }
        }

        private static string BuildPawnSection(Pawn pawn)
        {
            try
            {
                if (pawn == null || !IsWearingDigitalDevice(pawn))
                {
                    return null;
                }
                LOHASHealthReport report = FindLatestReport(pawn);
                if (report == null)
                {
                    return null;
                }
                return FormatReport(pawn, report);
            }
            catch
            {
                return null;
            }
        }

        private static bool IsWearingDigitalDevice(Pawn pawn)
        {
            if (pawn.apparel == null)
            {
                return false;
            }
            foreach (Apparel apparel in pawn.apparel.WornApparel)
            {
                if (apparel != null && apparel.GetComp<CompDigitalComms>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private static LOHASHealthReport FindLatestReport(Pawn pawn)
        {
            Map map = pawn.Map;
            if (map?.listerBuildings == null)
            {
                return null;
            }
            LOHASHealthReport latest = null;
            foreach (Building_LOHASMedPod pod in map.listerBuildings.AllBuildingsColonistOfClass<Building_LOHASMedPod>())
            {
                IReadOnlyList<LOHASHealthReport> reports = pod?.Reports;
                if (reports == null)
                {
                    continue;
                }
                for (int i = 0; i < reports.Count; i++)
                {
                    LOHASHealthReport report = reports[i];
                    if (report == null || report.pawnId != pawn.thingIDNumber)
                    {
                        continue;
                    }
                    if (latest == null || report.scanTick > latest.scanTick)
                    {
                        latest = report;
                    }
                }
            }
            return latest;
        }

        private static string FormatReport(Pawn pawn, LOHASHealthReport report)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("LOHAS_HealthReport_RimTalkHeader".Translate(pawn.LabelShort));
            sb.Append('\n');
            sb.Append("LOHAS_HealthReport_Patient".Translate(string.IsNullOrEmpty(report.pawnName) ? pawn.LabelShort : report.pawnName));
            sb.Append('\n');
            string date = GenDate.DateFullStringAt(GenDate.TickGameToAbs((int)report.scanTick), Vector2.zero);
            sb.Append("LOHAS_HealthReport_Date".Translate(date));
            if (report.findings != null && report.findings.Count > 0)
            {
                int index = 0;
                for (int i = 0; i < report.findings.Count; i++)
                {
                    LOHASHealthFinding finding = report.findings[i];
                    if (finding == null)
                    {
                        continue;
                    }
                    index++;
                    string itemText = string.IsNullOrEmpty(finding.partLabel)
                        ? (finding.label ?? "")
                        : (finding.label ?? "") + " · " + finding.partLabel;
                    if (!string.IsNullOrEmpty(finding.severityText))
                    {
                        itemText += " (" + finding.severityText + ")";
                    }
                    string verdictKey = "LOHAS_HealthFinding_" + finding.Kind;
                    sb.Append('\n');
                    sb.Append(index).Append(". ");
                    sb.Append("LOHAS_HealthReport_RimTalkFinding".Translate(
                        itemText,
                        verdictKey.Translate(),
                        (verdictKey + "_Advice").Translate()));
                }
                sb.Append('\n');
                sb.Append("LOHAS_HealthReport_Summary".Translate(
                    report.CountOf(LOHASFindingKind.TreatableInPod),
                    report.CountOf(LOHASFindingKind.NeedsSurgery),
                    report.CountOf(LOHASFindingKind.Untreatable)));
            }
            else
            {
                sb.Append('\n');
                sb.Append("LOHAS_HealthReport_NoFindings".Translate());
            }
            return sb.ToString();
        }
    }
}
