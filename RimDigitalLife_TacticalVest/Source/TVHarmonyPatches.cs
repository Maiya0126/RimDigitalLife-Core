using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace RimDigitalLife.TacticalVest
{
    internal static class TVGearRecovery
    {
        /// <summary>把小人身上所有悬浮装备卸下。preferInventory 为 true 时优先放背包，否则落地。</summary>
        public static void RecoverAll(Pawn pawn, bool preferInventory)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hediff = hediffs[i];
                if (hediff == null || hediff.def != TVDefOf.TV_Hediff_GearSlots) continue;
                HediffComp_GearSlots comp = HediffUtility.TryGetComp<HediffComp_GearSlots>(hediff);
                if (comp != null) comp.RecoverAllEquips(preferInventory);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance)
        {
            TVGearRecovery.RecoverAll(__instance, false);
        }
    }

    /// <summary>更换地图时保留悬浮装备，只收起旧地图上仍在活动的浮游炮。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExitMap))]
    public static class Patch_Pawn_ExitMap
    {
        [HarmonyPrefix]
        public static void Prefix(Pawn __instance)
        {
            TV_FunnelSwarm.DismissFor(__instance);
        }
    }

    /// <summary>
    /// 背心与新生儿包被的穿戴放行规则。原版按 pawn.DevelopmentalStage 过滤，
    /// 部分外星种族的生命阶段没有对应标记，会被误判为不可穿，所以这里统一接管：
    /// TV_GearVest 系列（战术背心）儿童与成人可穿，婴儿与新生儿不可穿；
    /// TV_Swaddle 系列（新生儿包被）只有婴儿与新生儿可穿。
    /// </summary>
    [HarmonyPatch(typeof(Apparel), nameof(Apparel.PawnCanWear))]
    public static class Patch_Apparel_PawnCanWear
    {
        [HarmonyPrefix]
        public static bool Prefix(Apparel __instance, Pawn pawn, ref bool __result)
        {
            ThingDef def = __instance != null ? __instance.def : null;
            if (def == null || def.defName == null || pawn == null) return true;

            if (def.defName.StartsWith("TV_GearVest"))
            {
                __result = !TVPawnUtility.IsBabyStage(pawn);
                return false;
            }
            if (def.defName.StartsWith("TV_Swaddle"))
            {
                __result = TVPawnUtility.IsBabyStage(pawn);
                return false;
            }
            return true;
        }
    }

    /// <summary>小人渲染完成后补画货箱、战斗臂与柱子；正面不绘制货箱，侧面与朝北货箱按朝向与主要悬浮件统一绘制。</summary>
    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt))]
    public static class Patch_PawnRenderer_RenderPawnAt
    {
        private static readonly FieldInfo PawnField = typeof(PawnRenderer).GetField(
            "pawn", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        [HarmonyPostfix]
        public static void Postfix(PawnRenderer __instance, Vector3 drawLoc)
        {
            if (__instance == null || PawnField == null) return;
            Pawn pawn = PawnField.GetValue(__instance) as Pawn;
            if (pawn != null) TV_GearSlotLayer.DrawCarryPodOverlay(pawn, drawLoc);
        }
    }

    /// <summary>阻止小人被服装优化任务自动脱下战术背心（Worker/Soldier 服装政策曾导致解除征召后自动脱背心）。</summary>
    [HarmonyPatch(typeof(JobGiver_OptimizeApparel), "TryGiveJob")]
    public static class Patch_JobGiver_OptimizeApparel_TryGiveJob
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, ref Job __result)
        {
            if (pawn == null || __result == null) return;
            if (__result.def != JobDefOf.RemoveApparel) return;
            Apparel apparel = __result.targetA.Thing as Apparel;
            if (apparel == null || apparel.def == null || apparel.def.defName == null) return;
            if (!apparel.def.defName.StartsWith("TV_GearVest")) return;

            __result = null;
            if (pawn.mindState != null)
            {
                pawn.mindState.nextApparelOptimizeTick = GenTicks.TicksGame + 6000;
            }
        }
    }

    /// <summary>非高科技派系生成小人时不携带本模组的背心与悬浮装备。</summary>
    [HarmonyPatch(typeof(PawnGenerator), "GenerateGearFor")]
    public static class Patch_PawnGenerator_GenerateGearFor
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, PawnGenerationRequest request)
        {
            if (pawn == null) return;
            Faction faction = request.Faction ?? pawn.Faction ?? pawn.HomeFaction;
            if (faction != null && faction.def != null && faction.def.techLevel >= TechLevel.Spacer) return;

            if (pawn.apparel != null && pawn.apparel.WornApparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = worn.Count - 1; i >= 0; i--)
                {
                    Apparel apparel = worn[i];
                    if (apparel == null || apparel.def == null || string.IsNullOrEmpty(apparel.def.defName)) continue;
                    if (!apparel.def.defName.StartsWith("TV_GearVest") && !apparel.def.defName.StartsWith("TV_Swaddle")) continue;
                    ThingComp_GearVest vest = apparel.TryGetComp<ThingComp_GearVest>();
                    pawn.apparel.Remove(apparel);
                    if (vest != null) vest.Notify_Unequipped(pawn);
                    apparel.Destroy(DestroyMode.Vanish);
                }
            }

            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                ThingOwner<Thing> container = pawn.inventory.innerContainer;
                for (int i = container.Count - 1; i >= 0; i--)
                {
                    Thing thing = container[i];
                    if (thing == null || thing.def == null || string.IsNullOrEmpty(thing.def.defName)) continue;
                    string defName = thing.def.defName;
                    if (!defName.StartsWith("TV_GearVest") && !defName.StartsWith("TV_Swaddle") && !defName.StartsWith("TV_Equip_")) continue;
                    container.Remove(thing);
                    thing.Destroy(DestroyMode.Vanish);
                }
            }
        }
    }
}
