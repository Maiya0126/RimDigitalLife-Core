using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>小人发育阶段的判断工具，统一处理外星种族生命阶段标记缺失的情况。</summary>
    public static class TVPawnUtility
    {
        public const DevelopmentalStage BabyStages = DevelopmentalStage.Newborn | DevelopmentalStage.Baby;

        /// <summary>
        /// 是否处于婴儿期。外星种族的生命阶段可能不带任何发育阶段标记（None），
        /// 这种情况用生物年龄兜底判断，避免把婴儿当成成人。
        /// </summary>
        public static bool IsBabyStage(Pawn pawn)
        {
            if (pawn == null) return false;
            DevelopmentalStage stage = pawn.DevelopmentalStage;
            if ((stage & BabyStages) != 0) return true;
            if (stage == DevelopmentalStage.None && pawn.ageTracker != null)
            {
                return pawn.ageTracker.AgeBiologicalYearsFloat < 1f;
            }
            return false;
        }
    }
}
