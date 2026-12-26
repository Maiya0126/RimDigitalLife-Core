using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive呼吸灯：叠加发光纹路overlay，alpha随TicksGame正弦脉动（周期约3秒）。
    /// 动态材质在Draw阶段生成，不走MapMesh静态缓存，性能与原版SunLamp同级。
    /// </summary>
    public class Comp_XDriveBreathGlow : ThingComp
    {
        private static Material breathMat;

        private static readonly float PULSE_PERIOD_TICKS = 180f; // 3秒
        private static readonly float ALPHA_MIN = 0.25f;
        private static readonly float ALPHA_MAX = 0.85f;

        public override void PostDraw()
        {
            base.PostDraw();
            if (breathMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive_Overlay", false);
                if (tex == null) return;
                breathMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.TransparentPostFire));
            }

            float t = (Find.TickManager.TicksGame % PULSE_PERIOD_TICKS) / PULSE_PERIOD_TICKS;
            float alpha = Mathf.Lerp(ALPHA_MIN, ALPHA_MAX, 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI));

            Material mat = MaterialPool.MatFrom(new MaterialRequest(breathMat.mainTexture, ShaderDatabase.TransparentPostFire));
            // 复制材质并设置颜色（每帧new Material代价高，改为缓存基材质，用 material.color 仅在需要时）
            // 简化方案：直接用 drawSize 覆盖绘制
            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            Graphics.DrawMesh(
                MeshPool.plane08,
                Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(2f, 1f, 2f)),
                breathMat, 0
            );
            // alpha脉动通过材质颜色块实现（避免每帧new Material）
            breathMat.color = new Color(1f, 1f, 1f, alpha);
        }
    }

    public class CompProperties_XDriveBreathGlow : CompProperties
    {
        public CompProperties_XDriveBreathGlow()
        {
            compClass = typeof(Comp_XDriveBreathGlow);
        }
    }
}
