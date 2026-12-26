using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive鍛煎惛鐏細鍙犲姞鍙戝厜绾硅矾overlay锛宎lpha闅廡icksGame姝ｅ鸡鑴夊姩锛堝懆鏈熺害3绉掞級銆?    /// 鍔ㄦ€佹潗璐ㄥ湪Draw闃舵鐢熸垚锛屼笉璧癕apMesh闈欐€佺紦瀛橈紝鎬ц兘涓庡師鐗圫unLamp鍚岀骇銆?    /// </summary>
    public class Comp_XDriveBreathGlow : ThingComp
    {
        private static Material breathMat;

        private static readonly float PULSE_PERIOD_TICKS = 180f; // 3绉?        private static readonly float ALPHA_MIN = 0.25f;
        private static readonly float ALPHA_MAX = 0.85f;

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

            Material mat = MaterialPool.MatFrom(new MaterialRequest(breathMat.mainTexture, ShaderDatabase.MoteGlow));
            // 澶嶅埗鏉愯川骞惰缃鑹诧紙姣忓抚new Material浠ｄ环楂橈紝鏀逛负缂撳瓨鍩烘潗璐紝鐢?material.color 浠呭湪闇€瑕佹椂锛?            // 绠€鍖栨柟妗堬細鐩存帴鐢?drawSize 瑕嗙洊缁樺埗
            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            Graphics.DrawMesh(
                MeshPool.plane08,
                Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(2f, 1f, 2f)),
                breathMat, 0
            );
            // alpha鑴夊姩閫氳繃鏉愯川棰滆壊鍧楀疄鐜帮紙閬垮厤姣忓抚new Material锛?            breathMat.color = new Color(1f, 1f, 1f, alpha);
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
