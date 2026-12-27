using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活膳坊处理中心蓝色呼吸光环：运转时在建筑外围绘制一整圈蓝光，alpha正弦呼吸。
    /// 绘制模式复用Comp_LOHASRotatingGlow（程序生成环形mesh，单次DrawMesh）。
    /// </summary>
    public class Comp_LOHASBreathRing : ThingComp
    {
        private static Material glowMat;
        private static Mesh ringMesh;

        private const float PERIOD_TICKS = 180f; // 3秒一次呼吸

        private static readonly Color GLOW_COLOR = new Color(0.35f, 0.65f, 1f, 1f); // 淡蓝

        public override void PostDraw()
        {
            base.PostDraw();
            var processor = parent as Building_LOHASFoodProcessor;
            if (processor == null || !processor.IsConverting)
            {
                return;
            }
            if (glowMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/LOHAS/LOHAS_PodGlowArc", false)
                    ?? ContentFinder<Texture2D>.Get("Things/Mote/Glow", false)
                    ?? BaseContent.WhiteTex;
                glowMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow));
            }
            if (ringMesh == null)
            {
                ringMesh = BuildRingMesh(0.56f, 0.63f, 48);
            }

            float phase = (Find.TickManager.TicksGame % PERIOD_TICKS) / PERIOD_TICKS;
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            Color c = GLOW_COLOR;
            c.a = Mathf.Lerp(0.12f, 0.55f, pulse);

            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            float scale = (float)parent.def.size.x; // 2x2=2

            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(scale, 1f, scale));
            glowMat.color = c;
            Graphics.DrawMesh(ringMesh, matrix, glowMat, 0);
        }

        /// <summary>生成单位圆整环mesh（XZ平面）。</summary>
        private static Mesh BuildRingMesh(float innerR, float outerR, int segments)
        {
            Mesh mesh = new Mesh();
            int cols = segments + 1;
            Vector3[] verts = new Vector3[cols * 2];
            Vector2[] uvs = new Vector2[cols * 2];
            int[] tris = new int[segments * 6];

            for (int i = 0; i < cols; i++)
            {
                float a = -Mathf.PI + 2f * Mathf.PI * i / segments;
                float sin = Mathf.Sin(a), cos = Mathf.Cos(a);
                verts[i * 2] = new Vector3(cos * innerR, 0f, sin * innerR);
                verts[i * 2 + 1] = new Vector3(cos * outerR, 0f, sin * outerR);
                float u = (float)i / segments;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2, i1 = i * 2 + 1, i2 = i * 2 + 2, i3 = i * 2 + 3;
                tris[i * 6] = i0; tris[i * 6 + 1] = i2; tris[i * 6 + 2] = i1;
                tris[i * 6 + 3] = i1; tris[i * 6 + 4] = i2; tris[i * 6 + 5] = i3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    public class CompProperties_LOHASBreathRing : CompProperties
    {
        public CompProperties_LOHASBreathRing()
        {
            compClass = typeof(Comp_LOHASBreathRing);
        }
    }
}
