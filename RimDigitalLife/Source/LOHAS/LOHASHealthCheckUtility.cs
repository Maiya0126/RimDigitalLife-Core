using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>体检单项判定：舱内可治疗 / 需手术或特殊治疗 / 舱内无法治疗。</summary>
    public enum LOHASFindingKind
    {
        TreatableInPod = 0,
        NeedsSurgery = 1,
        Untreatable = 2
    }

    /// <summary>体检报告中的一条异常发现（纯数据，可随存档序列化）。</summary>
    [Serializable]
    public class LOHASHealthFinding : IExposable
    {
        public string hediffDefName;
        public string label;
        public string partLabel;
        public string severityText;
        public int kind;

        public LOHASFindingKind Kind => (LOHASFindingKind)kind;

        public void ExposeData()
        {
            Scribe_Values.Look(ref hediffDefName, "hediffDefName");
            Scribe_Values.Look(ref label, "label");
            Scribe_Values.Look(ref partLabel, "partLabel");
            Scribe_Values.Look(ref severityText, "severityText");
            Scribe_Values.Look(ref kind, "kind", 0);
        }
    }

    /// <summary>一次体检的报告（只保存有需处置项的体检）。</summary>
    public class LOHASHealthReport : IExposable
    {
        public int pawnId;
        public string pawnName;
        public long scanTick;
        public string signature;
        public List<LOHASHealthFinding> findings = new List<LOHASHealthFinding>();

        public bool HasActionable => findings != null && findings.Any(f => f != null && f.Kind != LOHASFindingKind.Untreatable);

        public int CountOf(LOHASFindingKind k)
        {
            return findings == null ? 0 : findings.Count(f => f != null && f.Kind == k);
        }

        public int CountActionable()
        {
            return CountOf(LOHASFindingKind.TreatableInPod) + CountOf(LOHASFindingKind.NeedsSurgery);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", 0);
            Scribe_Values.Look(ref pawnName, "pawnName");
            Scribe_Values.Look(ref scanTick, "scanTick", 0L);
            Scribe_Values.Look(ref signature, "signature");
            Scribe_Collections.Look(ref findings, "findings", LookMode.Deep);
            if (findings == null)
            {
                findings = new List<LOHASHealthFinding>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                findings.RemoveAll(f => f == null);
            }
        }
    }

    /// <summary>体检扫描核心：按医疗舱治疗规则扫描全部Hediff并分类，手动体检与自动巡检共用。</summary>
    public static class LOHASHealthCheckUtility
    {
        public static LOHASHealthReport Scan(Pawn pawn, Building_LOHASMedPod pod)
        {
            LOHASHealthReport report = new LOHASHealthReport
            {
                pawnId = pawn.thingIDNumber,
                pawnName = pawn.LabelShort,
                scanTick = Find.TickManager.TicksGame
            };
            if (pod == null || pawn == null || pawn.health?.hediffSet == null)
            {
                report.signature = "";
                return report;
            }

            List<Hediff> hediffs = new List<Hediff>(pawn.health.hediffSet.hediffs);
            // 忽略已被人工部件替代的子部位缺失（同治疗诊断过滤）
            List<BodyPartRecord> childPartsToSkip = new List<BodyPartRecord>();
            foreach (Hediff h in hediffs)
            {
                if (h?.def == null)
                {
                    continue;
                }
                if (h.def.hediffClass == typeof(Hediff_AddedPart) || h.def.hediffClass.BaseType == typeof(Hediff_AddedPart))
                {
                    childPartsToSkip.AddRange(GetBodyPartDescendants(h.Part));
                }
            }
            hediffs.RemoveAll(x => x == null || x.def == HediffDefOf.BloodLoss);
            hediffs.RemoveAll(x => childPartsToSkip.Any(p => x.Part == p) && x.def.hediffClass == typeof(Hediff_MissingPart));

            foreach (Hediff h in hediffs)
            {
                if (h == null || !h.Visible)
                {
                    continue;
                }
                HediffDef def = h.def;
                if (LOHASMedPodHealthAIUtility.IsIgnoredHediff(def))
                {
                    continue;
                }
                bool podTreats = pod.AlwaysTreatableHediffs.Contains(def)
                    || (!pod.NeverTreatableHediffs.Contains(def)
                        && (pod.NonCriticalTreatableHediffs.Contains(def) || def.isBad || h.TendableNow()));

                LOHASFindingKind kind;
                if (podTreats)
                {
                    kind = LOHASFindingKind.TreatableInPod;
                }
                else if (h is Hediff_MissingPart || (h.IsPermanent() && def.everCurableByItem))
                {
                    kind = LOHASFindingKind.NeedsSurgery;
                }
                else if (def.isBad || h.IsPermanent())
                {
                    kind = LOHASFindingKind.Untreatable;
                }
                else
                {
                    continue;
                }

                report.findings.Add(new LOHASHealthFinding
                {
                    hediffDefName = def.defName,
                    label = h.LabelCap,
                    partLabel = h.Part != null ? h.Part.LabelCap : "",
                    severityText = string.IsNullOrEmpty(h.SeverityLabel) ? "" : h.SeverityLabel.CapitalizeFirst(),
                    kind = (int)kind
                });
            }

            report.findings = report.findings
                .OrderBy(f => f.kind)
                .ThenByDescending(f => f.severityText)
                .ToList();
            report.signature = string.Join("|", report.findings.Select(f => f.kind + ":" + f.hediffDefName + ":" + f.partLabel));
            return report;
        }

        private static List<BodyPartRecord> GetBodyPartDescendants(BodyPartRecord part)
        {
            List<BodyPartRecord> childParts = new List<BodyPartRecord>();
            if (part != null && part.parts.Count > 0)
            {
                foreach (BodyPartRecord currentChildPart in part.parts)
                {
                    childParts.Add(currentChildPart);
                    childParts.AddRange(GetBodyPartDescendants(currentChildPart));
                }
            }
            return childParts;
        }
    }
}
