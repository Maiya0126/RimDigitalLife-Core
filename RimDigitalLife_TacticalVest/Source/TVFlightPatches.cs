using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Unity.Collections;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.TacticalVest
{
    public static class TVFlightUtility
    {
        [ThreadStatic]
        private static Dictionary<int, HediffComp_FlightUnit> compCache;

        [ThreadStatic]
        private static int lastCacheTick = -1;

        [ThreadStatic]
        public static bool SkipReachabilityCheck;

        [ThreadStatic]
        private static NativeArray<int> fakeWalkableGrid;

        [ThreadStatic]
        private static int cachedGridSize;

        public static NativeArray<int> GetFakeWalkableGrid(int size)
        {
            if (!fakeWalkableGrid.IsCreated || cachedGridSize != size)
            {
                if (fakeWalkableGrid.IsCreated)
                {
                    fakeWalkableGrid.Dispose();
                }
                fakeWalkableGrid = new NativeArray<int>(size, Allocator.Persistent, NativeArrayOptions.ClearMemory);
                cachedGridSize = size;
            }
            return fakeWalkableGrid;
        }

        public static void ClearCache(Pawn pawn)
        {
            if (pawn == null) return;
            if (compCache == null) compCache = new Dictionary<int, HediffComp_FlightUnit>();
            compCache.Remove(pawn.thingIDNumber);
        }

        public static HediffComp_FlightUnit GetFlightComp(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return null;
            if (compCache == null) compCache = new Dictionary<int, HediffComp_FlightUnit>();
            int ticks = GenTicks.TicksGame;
            if (Math.Abs(ticks - lastCacheTick) > 60)
            {
                compCache.Clear();
                lastCacheTick = ticks;
            }

            int id = pawn.thingIDNumber;
            HediffComp_FlightUnit cached;
            if (compCache.TryGetValue(id, out cached))
            {
                if (cached != null && cached.parent != null && cached.parent.pawn == pawn && pawn.health.hediffSet.hediffs.Contains(cached.parent))
                {
                    return cached;
                }
                compCache.Remove(id);
            }

            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffWithComps hwc = hediffs[i] as HediffWithComps;
                if (hwc == null) continue;
                HediffComp_FlightUnit comp = hwc.GetComp<HediffComp_FlightUnit>();
                if (comp != null)
                {
                    compCache[id] = comp;
                    return comp;
                }
            }
            return null;
        }

        public static TVFlightMode GetEffectiveMode(Pawn pawn)
        {
            HediffComp_FlightUnit comp = GetFlightComp(pawn);
            return comp != null ? comp.EffectiveFlightMode : TVFlightMode.Off;
        }

        public static bool IsFlightActive(Pawn pawn)
        {
            return GetEffectiveMode(pawn) != TVFlightMode.Off;
        }

        public static float GetVisualHeight(Pawn pawn)
        {
            HediffComp_FlightUnit comp = GetFlightComp(pawn);
            return comp != null ? comp.VisualHeight : 0f;
        }

        public static bool ShouldVisuallyHover(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Map == null) return false;
            return GetVisualHeight(pawn) > 0.001f;
        }

        public static bool IsSolidBuilding(Building edifice)
        {
            return edifice != null
                && (edifice.def.fillPercent >= 1f || edifice.def.passability == Traversability.Impassable);
        }

        public static bool IsValidDestination(Pawn pawn, Map map, IntVec3 cell)
        {
            if (pawn == null || map == null || !cell.InBounds(map)) return false;
            TVFlightMode mode = GetEffectiveMode(pawn);
            if (mode == TVFlightMode.Off) return true;
            if (mode == TVFlightMode.HoverMove)
            {
                Building edifice = cell.GetEdifice(map);
                if (IsSolidBuilding(edifice) && !(edifice is Building_Door)) return false;
                return true;
            }
            if (mode == TVFlightMode.HoverAlways)
            {
                return !map.roofGrid.Roofed(cell);
            }
            return true;
        }

        public static bool CanPassCell(Pawn pawn, Map map, IntVec3 cell)
        {
            if (pawn == null || map == null || !cell.InBounds(map)) return false;
            TVFlightMode mode = GetEffectiveMode(pawn);
            if (mode == TVFlightMode.Off) return false;
            if (cell == pawn.Position) return true;

            if (mode == TVFlightMode.HoverMove)
            {
                Building edifice = cell.GetEdifice(map);
                return !IsSolidBuilding(edifice);
            }
            if (mode == TVFlightMode.HoverAlways)
            {
                return !map.roofGrid.Roofed(cell);
            }
            return false;
        }
    }

    public class TVFlightPathGridCustomizer : PathRequest.IPathGridCustomizer
    {
        private readonly Map map;
        private readonly TVFlightMode mode;

        public TVFlightPathGridCustomizer(Map map, TVFlightMode mode)
        {
            this.map = map;
            this.mode = mode;
        }

        public NativeArray<ushort> GetOffsetGrid()
        {
            int numCells = map.cellIndices.NumGridCells;
            NativeArray<ushort> result = new NativeArray<ushort>(numCells, Allocator.TempJob, NativeArrayOptions.ClearMemory);
            if (mode == TVFlightMode.Off) return result;

            Building[] innerArray = map.edificeGrid.InnerArray;
            for (int z = 0; z < map.Size.z; z++)
            {
                for (int x = 0; x < map.Size.x; x++)
                {
                    IntVec3 cell = new IntVec3(x, 0, z);
                    int index = map.cellIndices.CellToIndex(cell);
                    ushort cost = 5;
                    if (mode == TVFlightMode.HoverMove)
                    {
                        Building edifice = innerArray[index];
                        if (TVFlightUtility.IsSolidBuilding(edifice) && !(edifice is Building_Door))
                        {
                            cost = 20000;
                        }
                    }
                    else if (mode == TVFlightMode.HoverAlways)
                    {
                        if (map.roofGrid.Roofed(cell))
                        {
                            cost = 20000;
                        }
                    }
                    result[index] = cost;
                }
            }
            return result;
        }
    }

    [HarmonyPatch(typeof(PathFinder), "CreateRequest", new Type[]
    {
        typeof(IntVec3),
        typeof(LocalTargetInfo),
        typeof(IntVec3?),
        typeof(TraverseParms),
        typeof(PathFinderCostTuning),
        typeof(PathEndMode),
        typeof(Pawn),
        typeof(PathRequest.IPathGridCustomizer)
    })]
    public static class Patch_PathFinder_CreateRequest_TVFlight
    {
        private static readonly PathFinderCostTuning FlightTuning = new PathFinderCostTuning
        {
            costBlockedWallBase = 0,
            costBlockedWallExtraPerHitPoint = 0f,
            costBlockedDoor = 0,
            costBlockedDoorPerHitPoint = 0f,
            costWater = 0,
            costOffLordWalkGrid = 0
        };

        [HarmonyPrefix]
        public static void Prefix(IntVec3 start, ref TraverseParms traverseParms, ref PathFinderCostTuning mtuning, Pawn pawn, ref PathRequest.IPathGridCustomizer customizer)
        {
            if (pawn == null || pawn.Map == null || !TVFlightUtility.IsFlightActive(pawn)) return;
            traverseParms = TraverseParms.For(pawn, (Danger)3, (TraverseMode)3, false, false, false, true);
            mtuning = FlightTuning;
            if (customizer == null)
            {
                customizer = new TVFlightPathGridCustomizer(pawn.Map, TVFlightUtility.GetEffectiveMode(pawn));
            }
        }
    }

    [HarmonyPatch(typeof(PathFinderMapData), "ParameterizeGridJob")]
    public static class Patch_PathFinderMapData_ParameterizeGridJob_TVFlight
    {
        [HarmonyPostfix]
        public static void Postfix(PathRequest request, ref PathGridJob job)
        {
            Pawn pawn = request != null ? request.pawn : null;
            if (pawn == null || pawn.Map == null || !TVFlightUtility.IsFlightActive(pawn)) return;
            job.pathGridDirect = TVFlightUtility.GetFakeWalkableGrid(pawn.Map.cellIndices.NumGridCells).AsReadOnly();
        }
    }

    [HarmonyPatch(typeof(PathFinder), "ParameterizePathJob")]
    public static class Patch_PathFinder_ParameterizePathJob_TVFlight
    {
        [HarmonyPostfix]
        public static void Postfix(ref PathFinderJob job, PathRequest request)
        {
            Pawn pawn = request != null ? request.pawn : null;
            if (pawn == null || pawn.Map == null || !TVFlightUtility.IsFlightActive(pawn)) return;
            TraverseParms val = TraverseParms.For((TraverseMode)3, (Danger)3, false, false, false, false, false);
            job.traverseParams = PathFinder.UnmanagedGridTraverseParams.For(val);
            job.heuristicStrength = 1f;
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new Type[] { typeof(Pawn), typeof(IntVec3) })]
    public static class Patch_CostToMoveIntoCell_TVFlight
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (pawn == null || !TVFlightUtility.IsFlightActive(pawn)) return true;
            float speed = Mathf.Max(4.6f, pawn.GetStatValue(StatDefOf.MoveSpeed));
            float cost = 60f / speed;
            if (c.x != pawn.Position.x && c.z != pawn.Position.z)
            {
                cost *= 1.414f;
            }
            __result = cost;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "PawnCanOccupy", new Type[] { typeof(IntVec3) })]
    public static class Patch_PawnCanOccupy_TVFlight
    {
        [HarmonyPrefix]
        public static bool Prefix(IntVec3 c, Pawn ___pawn, ref bool __result)
        {
            if (___pawn == null || ___pawn.Map == null) return true;
            if (!c.WalkableBy(___pawn.Map, ___pawn) && TVFlightUtility.CanPassCell(___pawn, ___pawn.Map, c))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower))]
    public static class Patch_Pawn_PathFollower_TVFlight
    {
        [HarmonyPatch("StartPath")]
        [HarmonyPrefix]
        public static void Prefix_StartPath(Pawn ___pawn)
        {
            if (___pawn != null && ___pawn.Map != null && TVFlightUtility.IsFlightActive(___pawn))
            {
                TVFlightUtility.SkipReachabilityCheck = true;
            }
        }

        [HarmonyPatch("StartPath")]
        [HarmonyPostfix]
        public static void Postfix_StartPath()
        {
            TVFlightUtility.SkipReachabilityCheck = false;
        }

        [HarmonyPatch("NeedNewPath")]
        [HarmonyPostfix]
        public static void Postfix_NeedNewPath(Pawn ___pawn, ref bool __result, LocalTargetInfo ___destination)
        {
            if (__result && ___destination.IsValid && ___pawn != null && ___pawn.Map != null && TVFlightUtility.IsFlightActive(___pawn))
            {
                __result = false;
            }
        }

        [HarmonyPatch("TrySetNewPathRequest")]
        [HarmonyPrefix]
        public static bool Prefix_TrySetNewPathRequest(Pawn ___pawn)
        {
            if (___pawn != null && ___pawn.Map != null && TVFlightUtility.IsFlightActive(___pawn))
            {
                return false;
            }
            return true;
        }

        [HarmonyPatch("BuildingBlockingNextPathCell")]
        [HarmonyPrefix]
        public static bool Prefix_BuildingBlocking(Pawn ___pawn, ref Building __result)
        {
            if (___pawn != null && ___pawn.Map != null && TVFlightUtility.IsFlightActive(___pawn))
            {
                __result = null;
                return false;
            }
            return true;
        }

        [HarmonyPatch("NextCellDoorToWaitForOrManuallyOpen")]
        [HarmonyPrefix]
        public static bool Prefix_DoorWait(Pawn ___pawn, ref Building_Door __result)
        {
            if (___pawn != null && ___pawn.Map != null && TVFlightUtility.IsFlightActive(___pawn))
            {
                if (TVFlightUtility.GetEffectiveMode(___pawn) == TVFlightMode.HoverMove)
                {
                    return true;
                }
                __result = null;
                return false;
            }
            return true;
        }

        [HarmonyPatch("SetupMoveIntoNextCell")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler_Setup(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo originalMethod = AccessTools.Method(typeof(GenGrid), "WalkableBy", new Type[]
            {
                typeof(IntVec3),
                typeof(Map),
                typeof(Pawn)
            });
            MethodInfo replacementMethod = AccessTools.Method(typeof(Patch_Pawn_PathFollower_TVFlight), nameof(IsWalkableOrFlying));
            bool found = false;
            foreach (CodeInstruction code in instructions)
            {
                if (code.Calls(originalMethod))
                {
                    yield return new CodeInstruction(OpCodes.Call, replacementMethod);
                    found = true;
                }
                else
                {
                    yield return code;
                }
            }
            if (!found)
            {
                Log.Warning("[RimDigitalLife.TacticalVest] SetupMoveIntoNextCell WalkableBy transpiler target not found.");
            }
        }

        public static bool IsWalkableOrFlying(IntVec3 cell, Map map, Pawn pawn)
        {
            if (GenGrid.WalkableBy(cell, map, pawn)) return true;
            return TVFlightUtility.CanPassCell(pawn, map, cell);
        }
    }

    [HarmonyPatch(typeof(ReachabilityImmediate), "CanReachImmediate", new Type[]
    {
        typeof(IntVec3),
        typeof(LocalTargetInfo),
        typeof(Map),
        typeof(PathEndMode),
        typeof(Pawn)
    })]
    public static class Patch_CanReachImmediate_TVFlight
    {
        [HarmonyPrefix]
        public static bool Prefix(IntVec3 start, LocalTargetInfo target, Map map, PathEndMode peMode, Pawn pawn, ref bool __result)
        {
            if (pawn != null && TVFlightUtility.IsFlightActive(pawn) && !target.HasThing && start == target.Cell)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Reachability), "CanReach", new Type[]
    {
        typeof(IntVec3),
        typeof(LocalTargetInfo),
        typeof(PathEndMode),
        typeof(TraverseParms)
    })]
    public static class Patch_Reachability_CanReach_TVFlight
    {
        [HarmonyPrefix]
        public static bool Prefix(ref bool __result, IntVec3 start, LocalTargetInfo dest, TraverseParms traverseParams, Reachability __instance)
        {
            if (TVFlightUtility.SkipReachabilityCheck)
            {
                __result = true;
                return false;
            }
            Pawn pawn = traverseParams.pawn;
            if (pawn != null && pawn.Map != null && TVFlightUtility.IsFlightActive(pawn) && GenGrid.InBounds(dest.Cell, pawn.Map))
            {
                if (!TVFlightUtility.IsValidDestination(pawn, pawn.Map, dest.Cell))
                {
                    __result = false;
                    return false;
                }
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Building_Trap), "Spring", new Type[] { typeof(Pawn) })]
    public static class Patch_Building_Trap_Spring_TVFlight
    {
        [HarmonyPriority(Priority.High)]
        [HarmonyPrefix]
        public static bool Prefix(Pawn p)
        {
            if (p != null && TVFlightUtility.IsFlightActive(p))
            {
                return false;
            }
            return true;
        }
    }
}
