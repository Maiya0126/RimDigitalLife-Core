using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮电磁打击臂：近战命中后眩晕目标，机械族额外受到 EMP 伤害。</summary>
    internal static class TVEMPAttack
    {
        public static void OnMeleeHit(Pawn attacker, Thing target)
        {
            if (attacker == null || attacker.Dead) return;
            if (attacker.health == null || attacker.health.hediffSet == null) return;
            if (attacker.health.hediffSet.GetFirstHediffOfDef(TVDefOf.TV_Hediff_EMPArm) == null) return;
            ApplyStunAndEmp(attacker, target);
        }

        public static void ApplyStunAndEmp(Pawn attacker, Thing target)
        {
            if (attacker == null || attacker.Dead) return;
            Pawn victim = target as Pawn;
            if (victim == null || victim.Dead || !victim.HostileTo(attacker)) return;

            int stunTicks = Mathf.Max(1, Mathf.RoundToInt(TacticalVestSettings.EMPStunSeconds * 60f));
            if (victim.stances != null && victim.stances.stunner != null)
            {
                victim.stances.stunner.StunFor(stunTicks, attacker);
            }
            float empDamage = TacticalVestSettings.EMPDamage;
            if (empDamage > 0f && victim.RaceProps != null && victim.RaceProps.IsMechanoid)
            {
                victim.TakeDamage(new DamageInfo(DamageDefOf.EMP, empDamage, 0f, -1f, attacker, null, null, DamageInfo.SourceCategory.ThingOrUnknown, victim));
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack), new Type[] { typeof(Thing), typeof(Verb), typeof(bool) })]
    public static class Patch_Pawn_MeleeVerbs_TryMeleeAttack
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn_MeleeVerbs __instance, Thing target, bool __result)
        {
            if (!__result) return;
            TVEMPAttack.OnMeleeHit(__instance != null ? __instance.Pawn : null, target);
        }
    }
}
