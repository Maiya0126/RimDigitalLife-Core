using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive呼吸灯：叠加发光纹路overlay，alpha随ticksGame正弦脉动（周期6秒）。
    /// 动态材质在Draw阶段生成，不走MapMesh静态缓存，性能与原版SunLamp同级。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Comp_XDriveBreathGlow : ThingComp
    {
        private static Material breathMat;

        private static readonly float PULSE_PERIOD_TICKS = 300f; // 5秒
        private static readonly float ALPHA_MIN = 0.08f;
        private static readonly float ALPHA_MAX = 1f;

        public override void PostDraw()
        {
            base.PostDraw();
            if (breathMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive_Overlay", false);
                if (tex == null) return;
                breathMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow));
            }

            float t = (Find.TickManager.TicksGame % PULSE_PERIOD_TICKS) / PULSE_PERIOD_TICKS;
            float alpha = Mathf.Lerp(ALPHA_MIN, ALPHA_MAX, 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI));

            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            // 只给呼吸灯overlay染档位色，建筑本体保持原贴图
            Comp_XDriveUpgrade upgrade = parent.GetComp<Comp_XDriveUpgrade>();
            Color tint = upgrade != null ? upgrade.TierColor : Color.white;
            breathMat.color = new Color(tint.r, tint.g, tint.b, alpha);
            // 缩放跟随建筑占地：2x2 云窖 (2,1,2)，1x1 微窖 (1,1,1)
            Vector3 scale = new Vector3(parent.def.size.x, 1f, parent.def.size.z);
            Graphics.DrawMesh(
                MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, scale),
                breathMat, 0
            );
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
