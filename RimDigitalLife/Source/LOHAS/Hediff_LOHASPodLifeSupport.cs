using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 睡眠舱供氧：奥德赛DLC真空环境下，通电睡眠舱为舱内殖民者提供短暂真空防护（VacuumResistance +1）。
    /// 默认隐藏于健康面板，离开睡眠舱、断电或离开真空环境后自动移除。
    /// </summary>
    public class Hediff_LOHASPodLifeSupport : HediffWithComps
    {
        public override bool Visible => false;

        public override bool ShouldRemove
        {
            get
            {
                if (pawn == null || pawn.Dead)
                {
                    return true;
                }
                if (!Building_LOHASDreamPod.VacuumProtectionActive(pawn))
                {
                    return true;
                }
                return base.ShouldRemove;
            }
        }
    }
}
