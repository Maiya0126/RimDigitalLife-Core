using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive呼吸灯：叠加发光纹路overlay，alpha随ticksGame正弦脉动（周期5秒）。
    /// 按档位+透明度步进向原版材质池取独立材质，避免多个储存建筑共用同一材质导致颜色互相覆盖。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Comp_XDriveBreathGlow : ThingComp
    {
        private const int ALPHA_STEPS = 30;
        private static readonly Material[,] fadeMats = new Material[7, ALPHA_STEPS];

        private static readonly float PULSE_PERIOD_TICKS = 300f; // 5秒
        private static readonly float ALPHA_MIN = 0.08f;
        private static readonly float ALPHA_MAX = 1f;

        private static Material GetFadeMaterial(int tier, Color tint, int alphaIndex)
        {
            int t = Mathf.Clamp(tier, 1, fadeMats.GetLength(0) - 1);
            int a = Mathf.Clamp(alphaIndex, 0, ALPHA_STEPS - 1);
            Material mat = fadeMats[t, a];
            if (mat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive_Overlay", false);
                if (tex == null) return null;
                float alpha = Mathf.Lerp(ALPHA_MIN, ALPHA_MAX, a / (float)(ALPHA_STEPS - 1));
                mat = MaterialPool.MatFrom(tex, ShaderDatabase.MoteGlow, new Color(tint.r, tint.g, tint.b, alpha));
                fadeMats[t, a] = mat;
            }
            return mat;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            Comp_XDriveUpgrade upgrade = parent.GetComp<Comp_XDriveUpgrade>();
            int tier = upgrade != null ? upgrade.Tier : 1;
            // 只给呼吸灯overlay染档位色，建筑本体保持原贴图
            Color tint = upgrade != null ? upgrade.TierColor : Color.white;

            float t = (Find.TickManager.TicksGame % PULSE_PERIOD_TICKS) / PULSE_PERIOD_TICKS;
            float alpha = Mathf.Lerp(ALPHA_MIN, ALPHA_MAX, 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI));
            int alphaIndex = Mathf.RoundToInt((alpha - ALPHA_MIN) / (ALPHA_MAX - ALPHA_MIN) * (ALPHA_STEPS - 1));
            Material mat = GetFadeMaterial(tier, tint, alphaIndex);
            if (mat == null) return;

            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            // 缩放跟随建筑占地：2x2 云窖 (2,1,2)，1x1 微窖 (1,1,1)
            Vector3 scale = new Vector3(parent.def.size.x, 1f, parent.def.size.z);
            Graphics.DrawMesh(
                MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, scale),
                mat, 0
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
