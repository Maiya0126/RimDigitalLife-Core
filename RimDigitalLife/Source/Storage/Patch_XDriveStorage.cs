using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖/微窖的入库校验、多槽并行预约、预约冲突观测与搬运扫描节流。
    /// 只对 Building_DigitalVault 生效，不影响普通货架与仓库。
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Patch_XDriveStorage
    {
        private static readonly FieldInfo HaulablesField = AccessTools.Field(typeof(ListerHaulables), "haulables");
        private static readonly FieldInfo HaulMapField = AccessTools.Field(typeof(ListerHaulables), "map");
        private static readonly MethodInfo CheckMethod = AccessTools.Method(typeof(ListerHaulables), "Check", new[] { typeof(Thing) });
        private static Action<ListerHaulables, Thing> checkDelegate;

        static Patch_XDriveStorage()
        {
            Harmony harmony = new Harmony("com.rimdigitallife.xdrive.storage");

            MethodInfo tryReserve = AccessTools.Method(
                typeof(JobDriver_HaulToCell),
                nameof(JobDriver_HaulToCell.TryMakePreToilReservations),
                new[] { typeof(bool) });
            if (tryReserve != null)
            {
                harmony.Patch(tryReserve, prefix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(TryMakePreToilReservationsPrefix)));
            }

            MethodInfo isGoodStoreCell = AccessTools.Method(typeof(StoreUtility), nameof(StoreUtility.IsGoodStoreCell));
            if (isGoodStoreCell != null)
            {
                harmony.Patch(isGoodStoreCell, transpiler: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(IsGoodStoreCellTranspiler)));
            }

            MethodInfo noStorageBlockersIn = AccessTools.Method(typeof(StoreUtility), "NoStorageBlockersIn");
            if (noStorageBlockersIn != null)
            {
                harmony.Patch(noStorageBlockersIn, prefix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(NoStorageBlockersPrefix)));
            }

            MethodInfo tryPlaceDirect = AccessTools.Method(
                typeof(GenPlace),
                "TryPlaceDirect",
                new[]
                {
                    typeof(Thing), typeof(IntVec3), typeof(Rot4), typeof(Map),
                    typeof(Thing).MakeByRefType(), typeof(Action<Thing, int>)
                });
            if (tryPlaceDirect != null)
            {
                harmony.Patch(tryPlaceDirect, prefix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(TryPlaceDirectPrefix)));
            }

            MethodInfo canReserve = AccessTools.Method(
                typeof(ReservationManager),
                nameof(ReservationManager.CanReserve),
                new[] { typeof(Pawn), typeof(LocalTargetInfo), typeof(int), typeof(int), typeof(ReservationLayerDef), typeof(bool) });
            if (canReserve != null)
            {
                harmony.Patch(canReserve, postfix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(CanReservePostfix)));
            }

            MethodInfo shouldBeMergeable = AccessTools.Method(typeof(ListerMergeables), "ShouldBeMergeable", new[] { typeof(Thing) });
            if (shouldBeMergeable != null)
            {
                harmony.Patch(shouldBeMergeable, prefix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(ShouldBeMergeablePrefix)));
            }

            MethodInfo recalcAllInCell = AccessTools.Method(typeof(ListerHaulables), nameof(ListerHaulables.RecalcAllInCell), new[] { typeof(IntVec3) });
            if (recalcAllInCell != null)
            {
                harmony.Patch(recalcAllInCell, prefix: new HarmonyMethod(typeof(Patch_XDriveStorage), nameof(RecalcAllInCellPrefix)));
            }
        }

        // ---------- 多槽并行预约 ----------

        public static bool TryMakePreToilReservationsPrefix(JobDriver_HaulToCell __instance, bool errorOnFailed, ref bool __result)
        {
            if (__instance == null || __instance.pawn == null)
            {
                return true;
            }
            Job job = __instance.job;
            if (job == null || job.haulMode != HaulMode.ToCellStorage || job.targetB.HasThing)
            {
                return true;
            }
            Map map = __instance.pawn.Map;
            if (map == null)
            {
                return true;
            }
            IntVec3 cell = job.targetB.Cell;
            Building_DigitalVault vault = cell.GetEdifice(map) as Building_DigitalVault;
            if (vault == null)
            {
                return true;
            }
            int slots = vault.ReservationSlotsPerCell;
            if (slots <= 1)
            {
                return true;
            }
            Pawn pawn = __instance.pawn;
            if (!ReservationUtility.CanReserve(pawn, job.targetB, slots, 0, null, false))
            {
                __result = false;
                return false;
            }
            if (!ReservationUtility.Reserve(pawn, job.targetB, job, slots, 0, null, errorOnFailed, false))
            {
                __result = false;
                return false;
            }
            __result = ReservationUtility.Reserve(pawn, job.targetA, job, 1, -1, null, errorOnFailed, false);
            return false;
        }

        public static IEnumerable<CodeInstruction> IsGoodStoreCellTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo canReserveNew = AccessTools.Method(
                typeof(ReservationUtility),
                "CanReserveNew",
                new[] { typeof(Pawn), typeof(LocalTargetInfo) });
            MethodInfo isReservedByAnyoneOf = AccessTools.Method(
                typeof(ReservationManager),
                "IsReservedByAnyoneOf",
                new[] { typeof(LocalTargetInfo), typeof(Faction) });
            MethodInfo canUse = AccessTools.Method(typeof(Patch_XDriveStorage), nameof(CanUse));
            MethodInfo occupied = AccessTools.Method(typeof(Patch_XDriveStorage), nameof(Occupied));
            if (canReserveNew == null || isReservedByAnyoneOf == null || canUse == null || occupied == null)
            {
                Log.Warning("[RimDigitalLife] XDrive storage transpiler cannot resolve store cell targets; falling back to vanilla reservations.");
                return list;
            }
            for (int i = 0; i < list.Count; i++)
            {
                CodeInstruction ci = list[i];
                if (ci.opcode != OpCodes.Call && ci.opcode != OpCodes.Callvirt)
                {
                    continue;
                }
                MethodInfo mi = ci.operand as MethodInfo;
                if (SameMethod(mi, canReserveNew))
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = canUse;
                }
                else if (SameMethod(mi, isReservedByAnyoneOf))
                {
                    list.Insert(i, new CodeInstruction(OpCodes.Ldarg_1));
                    i++;
                    ci = list[i];
                    ci.opcode = OpCodes.Call;
                    ci.operand = occupied;
                }
            }
            return list;
        }

        private static bool SameMethod(MethodInfo a, MethodInfo b)
        {
            return a != null && b != null && (a == b || (a.MetadataToken == b.MetadataToken && a.Module == b.Module));
        }

        public static bool CanUse(Pawn pawn, LocalTargetInfo target)
        {
            if (pawn == null)
            {
                return false;
            }
            Map map = pawn.Map;
            if (map == null)
            {
                return ReservationUtility.CanReserveNew(pawn, target);
            }
            Building_DigitalVault vault = target.Cell.GetEdifice(map) as Building_DigitalVault;
            if (vault == null || vault.ReservationSlotsPerCell <= 1)
            {
                return ReservationUtility.CanReserveNew(pawn, target);
            }
            return !ReservationUtility.HasReserved(pawn, target, null)
                && ReservationUtility.CanReserve(pawn, target, vault.ReservationSlotsPerCell, 0, null, false);
        }

        public static bool Occupied(ReservationManager rm, LocalTargetInfo target, Faction faction, Map map)
        {
            if (rm == null)
            {
                return false;
            }
            if (target.HasThing)
            {
                return rm.IsReservedByAnyoneOf(target, faction);
            }
            Map targetMap = map;
            if (targetMap == null)
            {
                return rm.IsReservedByAnyoneOf(target, faction);
            }
            Building_DigitalVault vault = target.Cell.GetEdifice(targetMap) as Building_DigitalVault;
            if (vault == null || vault.ReservationSlotsPerCell <= 1)
            {
                return rm.IsReservedByAnyoneOf(target, faction);
            }
            return false;
        }

        // ---------- 满仓判断与入库存放 ----------

        public static bool NoStorageBlockersPrefix(IntVec3 c, Map map, Thing thing, ref bool __result)
        {
            Building_DigitalVault vault = map != null ? c.GetEdifice(map) as Building_DigitalVault : null;
            if (vault == null)
            {
                return true;
            }
            __result = vault.CanStoreAt(thing);
            return false;
        }

        public static bool TryPlaceDirectPrefix(
            Thing thing,
            IntVec3 loc,
            Rot4 rot,
            Map map,
            ref Thing resultingThing,
            Action<Thing, int> placedAction,
            ref bool __result)
        {
            if (thing == null || thing.def == null || map == null)
            {
                return true;
            }
            Building_DigitalVault vault = loc.GetEdifice(map) as Building_DigitalVault;
            if (vault == null)
            {
                return true;
            }
            if (thing.def.category != ThingCategory.Item)
            {
                return true;
            }
            __result = false;
            resultingThing = null;
            if (thing.Spawned || thing.Destroyed || thing.stackCount <= 0)
            {
                return false;
            }
            if (!vault.Spawned || vault.Map != map || !vault.Accepts(thing))
            {
                return false;
            }
            if (!vault.IndexMatchesGrid())
            {
                vault.RebuildIndex();
            }
            int stackLimit = Mathf.Max(1, thing.def.stackLimit);
            if (stackLimit > 1)
            {
                List<Thing> candidates = vault.GetMergeCandidates(thing);
                for (int i = 0; i < candidates.Count; i++)
                {
                    Thing candidate = candidates[i];
                    if (thing.stackCount <= 0 || candidate == null || candidate.Destroyed || !candidate.Spawned || candidate.Map != map)
                    {
                        continue;
                    }
                    if (candidate.stackCount >= candidate.def.stackLimit || !candidate.CanStackWith(thing))
                    {
                        continue;
                    }
                    int before = thing.stackCount;
                    bool fullyAbsorbed = candidate.TryAbsorbStack(thing, true);
                    int absorbed = before - thing.stackCount;
                    if (absorbed > 0)
                    {
                        resultingThing = candidate;
                        placedAction?.Invoke(candidate, absorbed);
                    }
                    if (fullyAbsorbed || thing.stackCount <= 0)
                    {
                        __result = true;
                        return false;
                    }
                }
            }
            if (thing.stackCount <= 0)
            {
                __result = true;
                return false;
            }
            int groupsNeeded = Mathf.CeilToInt((float)thing.stackCount / stackLimit);
            if (vault.FreeCapacity < groupsNeeded)
            {
                __result = false;
                return false;
            }
            while (thing != null && !thing.Destroyed && thing.stackCount > 0)
            {
                bool isRemainder = thing.stackCount <= stackLimit;
                Thing toSpawn = isRemainder ? thing : thing.SplitOff(stackLimit);
                if (toSpawn == null)
                {
                    break;
                }
                Thing spawned = GenSpawn.Spawn(toSpawn, loc, map, rot, WipeMode.Vanish, false, false);
                if (spawned == null)
                {
                    if (!isRemainder && !toSpawn.Destroyed)
                    {
                        thing.TryAbsorbStack(toSpawn, true);
                    }
                    break;
                }
                resultingThing = spawned;
                placedAction?.Invoke(spawned, spawned.stackCount);
                if (isRemainder)
                {
                    __result = true;
                    break;
                }
            }
            return false;
        }

        // ---------- 预约冲突观测与合并控制 ----------

        public static void CanReservePostfix(
            ReservationManager __instance,
            Pawn claimant,
            LocalTargetInfo target,
            bool __result)
        {
            if (__result || __instance == null || claimant == null || !target.HasThing)
            {
                return;
            }
            Thing t = target.Thing;
            if (t == null || t.def == null || t.def.category != ThingCategory.Item || !t.Spawned)
            {
                return;
            }
            Map map = t.Map;
            if (map == null || !__instance.IsReserved(target))
            {
                return;
            }
            Building_DigitalVault vault = t.Position.GetEdifice(map) as Building_DigitalVault;
            if (vault != null && vault.IsStoredThing(t))
            {
                vault.NotifyReservationConflict(t.def, claimant);
            }
        }

        public static bool ShouldBeMergeablePrefix(Thing t, ref bool __result)
        {
            if (Patch_XDriveHideStored.IsStoredInVault(t))
            {
                __result = false;
                return false;
            }
            return true;
        }

        // ---------- 搬运扫描节流 ----------

        public static bool RecalcAllInCellPrefix(ListerHaulables __instance, IntVec3 c)
        {
            if (__instance == null || HaulMapField == null || HaulablesField == null || CheckMethod == null)
            {
                return true;
            }
            Map map = HaulMapField.GetValue(__instance) as Map;
            if (map == null)
            {
                return true;
            }
            Building_DigitalVault vault = c.GetEdifice(map) as Building_DigitalVault;
            if (vault == null)
            {
                return true;
            }
            HashSet<Thing> haulables = HaulablesField.GetValue(__instance) as HashSet<Thing>;
            if (haulables == null)
            {
                return true;
            }
            if (checkDelegate == null)
            {
                checkDelegate = (Action<ListerHaulables, Thing>)Delegate.CreateDelegate(
                    typeof(Action<ListerHaulables, Thing>),
                    CheckMethod);
            }
            List<Thing> things = map.thingGrid.ThingsListAtFast(c);
            int count = things.Count;
            if (count == 0)
            {
                return false;
            }
            int start = vault.GetHaulScanCursor(c);
            if (start < 0 || start >= count)
            {
                start = 0;
            }
            int limit = Mathf.Min(count, 16);
            for (int i = 0; i < limit; i++)
            {
                Thing t = things[(start + i) % count];
                if (t != null)
                {
                    checkDelegate(__instance, t);
                }
            }
            vault.SetHaulScanCursor(c, (start + limit) % count);
            return false;
        }
    }
}
