using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 战术整备台：制作战术背心与悬浮装备的工作台，同时提供殖民者免费维修、
    /// 访客收费维修（软联动 RimPay）、维修包存放与配装方案入口。
    /// </summary>
    public class Building_TVRepairBench : Building_WorkTable
    {
        private ThingComp_TVBenchStorage Storage => GetComp<ThingComp_TVBenchStorage>();

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos()) yield return gizmo;
            if (Map == null) yield break;

            yield return new Command_Action
            {
                defaultLabel = "TV_Bench_RepairColonists".Translate(),
                defaultDesc = "TV_Bench_RepairColonistsDesc".Translate(),
                icon = TVIcons.BenchRepairColonists,
                action = RepairColonists
            };
            yield return new Command_Action
            {
                defaultLabel = "TV_Bench_RepairVisitors".Translate(),
                defaultDesc = "TV_Bench_RepairVisitorsDesc".Translate(GearRepairUtility.VisitorCostPerKit),
                icon = TVIcons.BenchRepairVisitors,
                action = RepairVisitors
            };
            yield return new Command_Action
            {
                defaultLabel = "TV_Bench_OpenPresets".Translate(),
                defaultDesc = "TV_Bench_OpenPresetsDesc".Translate(),
                icon = TVIcons.BenchOpenPresets,
                action = OpenPresetsMenu
            };
        }

        private void RepairColonists()
        {
            if (Map == null) return;
            int repairedSlots = 0;
            int kitsUsed = 0;
            bool quantum = TVCompatUtility.HasQuantumNetworkCoverage(Map);
            float mul = quantum ? GearRepairUtility.QuantumRepairBonus : 1f;
            ThingComp_TVBenchStorage storage = Storage;
            IReadOnlyList<Pawn> colonists = Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                HediffComp_GearSlots comp = FindGearComp(pawn);
                if (comp == null) continue;
                comp.EnsureSlots();
                for (int s = 0; s < comp.slots.Count; s++)
                {
                    GearSlot slot = comp.slots[s];
                    Hediff h = slot != null ? slot.EquipHediff : null;
                    if (!GearRepairUtility.IsRepairable(h)) continue;
                    bool usedAny = false;
                    int guard = 0;
                    while (GearRepairUtility.IsRepairable(h) && guard++ < 20)
                    {
                        if (!GearRepairUtility.ConsumeKitForBench(pawn, Map, Position, storage)) break;
                        GearRepairUtility.Repair(h, mul);
                        kitsUsed++;
                        usedAny = true;
                    }
                    if (usedAny)
                    {
                        repairedSlots++;
                        slot.lowDurabilityWarned = false;
                    }
                }
            }
            Messages.Message("TV_Bench_RepairColonistsDone".Translate(repairedSlots, kitsUsed), MessageTypeDefOf.PositiveEvent, false);
        }

        private void RepairVisitors()
        {
            if (Map == null) return;
            int repairedSlots = 0;
            int kitsUsed = 0;
            bool quantum = TVCompatUtility.HasQuantumNetworkCoverage(Map);
            float mul = quantum ? GearRepairUtility.QuantumRepairBonus : 1f;
            ThingComp_TVBenchStorage storage = Storage;
            bool noMoney = false;
            IReadOnlyList<Pawn> pawns = Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn == null || pawn.Dead) continue;
                if (pawn.Faction == null || pawn.Faction == Faction.OfPlayer) continue;
                HediffComp_GearSlots comp = FindGearComp(pawn);
                if (comp == null) continue;
                comp.EnsureSlots();
                for (int s = 0; s < comp.slots.Count; s++)
                {
                    GearSlot slot = comp.slots[s];
                    Hediff h = slot != null ? slot.EquipHediff : null;
                    if (!GearRepairUtility.IsRepairable(h)) continue;
                    bool usedAny = false;
                    int guard = 0;
                    while (GearRepairUtility.IsRepairable(h) && guard++ < 20)
                    {
                        if (GearRepairUtility.CountKitsAtBench(Map, Position, storage) <= 0) break;
                        if (!TVCompatUtility.TryChargeVisitor(pawn, GearRepairUtility.VisitorCostPerKit, "Tactical gear repair"))
                        {
                            noMoney = true;
                            break;
                        }
                        if (!GearRepairUtility.ConsumeKitForBench(pawn, Map, Position, storage)) break;
                        GearRepairUtility.Repair(h, mul);
                        kitsUsed++;
                        usedAny = true;
                    }
                    if (usedAny) repairedSlots++;
                }
            }
            Messages.Message("TV_Bench_RepairVisitorsDone".Translate(repairedSlots, kitsUsed), MessageTypeDefOf.PositiveEvent, false);
            if (noMoney) Messages.Message("TV_Bench_VisitorNoMoney".Translate(), MessageTypeDefOf.RejectInput, false);
        }

        private void OpenPresetsMenu()
        {
            if (Map == null) return;
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            IReadOnlyList<Pawn> colonists = Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                HediffComp_GearSlots comp = FindGearComp(pawn);
                if (comp == null) continue;
                Pawn localPawn = pawn;
                HediffComp_GearSlots localComp = comp;
                options.Add(new FloatMenuOption(localPawn.LabelShortCap, delegate
                {
                    Find.WindowStack.Add(new Window_TVGearSlots(localPawn, localComp));
                }));
            }
            if (options.Count == 0)
            {
                Messages.Message("TV_Bench_NoPawnWithVest".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static HediffComp_GearSlots FindGearComp(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return null;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediffs[i]);
                if (comp != null) return comp;
            }
            return null;
        }
    }
}
