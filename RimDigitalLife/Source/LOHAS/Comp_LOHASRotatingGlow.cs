using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// LOHAS医疗舱外圈呼吸灯（保留旧类名兼容既有XML与存档）。
    /// 原旋转月牙弧已移除，改为整圈蓝色呼吸灯：通电且舱体运转（诊断/治疗）时才亮，停工时全灭。
    /// </summary>
    public class Comp_LOHASRotatingGlow : ThingComp
    {
        public override void PostDraw()
        {
            base.PostDraw();
            if (parent is Building_LOHASMedPod medPod && medPod.IsPowered)
            {
                LOHASRingGlowUtil.DrawThingRing(parent, medPod.IsOperating ? LOHASRingGlowUtil.WorkingIntensity : 0.4f);
            }
        }
    }

    public class CompProperties_LOHASRotatingGlow : CompProperties
    {
        public CompProperties_LOHASRotatingGlow()
        {
            compClass = typeof(Comp_LOHASRotatingGlow);
        }
    }
}
