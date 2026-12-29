using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive呼吸灯：叠加贴合电路纹路的发光overlay，alpha随ticksGame正弦脉动（周期5秒）。
    /// 使用透明混合着色，让档位颜色在脉动高峰覆盖底图青色纹路；每个建筑通过MaterialPropertyBlock单独传色，互不干扰。
    /// </summary>
    [StaticConstructorOnStartup]
    public class Comp_XDriveBreathGlow : ThingComp
    {
        private static Material overlayMat;
        private static readonly MaterialPropertyBlock MatPropertyBlock = new MaterialPropertyBlock();

        private static readonly float PULSE_PERIOD_TICKS = 300f; // 5秒
        private static readonly float ALPHA_MIN = 0.08f;
        private static readonly float ALPHA_MAX = 1f;

        private static Material OverlayMat
        {
            get
            {
                if (overlayMat == null)
                {
                    Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/RDL_XDrive_Overlay", false);
                    if (tex == null) return null;
                    overlayMat = MaterialPool.MatFrom(tex, ShaderDatabase.TransparentPostLight, Color.white);
                }
                return overlayMat;
            }
        }

        public override void PostDraw()
        {
            base.PostDraw();
            Material mat = OverlayMat;
            if (mat == null) return;
            Comp_XDriveUpgrade upgrade = parent.GetComp<Comp_XDriveUpgrade>();
            int tier = upgrade != null ? upgrade.Tier : 1;
            // 只给呼吸灯overlay染档位色，建筑本体保持原贴图
            Color tint = upgrade != null ? upgrade.TierColor : Color.white;

            float t = (Find.TickManager.TicksGame % PULSE_PERIOD_TICKS) / PULSE_PERIOD_TICKS;
            float alpha = Mathf.Lerp(ALPHA_MIN, ALPHA_MAX, 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI));
            tint.a = alpha;
            MatPropertyBlock.SetColor(ShaderPropertyIDs.Color, tint);

            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            // 缩放跟随建筑占地：2x2 云窖 (2,1,2)，1x1 微窖 (1,1,1)
            Vector3 scale = new Vector3(parent.def.size.x, 1f, parent.def.size.z);
            Graphics.DrawMesh(
                MeshPool.plane10,
                Matrix4x4.TRS(pos, Quaternion.identity, scale),
                mat, 0, null, 0, MatPropertyBlock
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
