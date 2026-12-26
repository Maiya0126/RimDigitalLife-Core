using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// LOHAS舱体旋转蓝光：围绕建筑边缘顺时针旋转的一截弧形光带。
    /// 用程序生成的环形弧面mesh实时绘制（不走MapMesh静态缓存），
    /// 性能与XDrive呼吸灯同级（单个透明quad/帧）。
    /// </summary>
    public class Comp_LOHASRotatingGlow : ThingComp
    {
        private static Material glowMat;
        private static Mesh arcMesh;

        private static readonly float ROTATION_PERIOD_TICKS = 240f; // 4秒一圈
        private static readonly float ARC_SPAN_DEG = 90f;           // 光带弧长
        private static readonly Color GLOW_COLOR = new Color(0.35f, 0.65f, 1f, 0.55f); // 淡蓝

        public override void PostDraw()
        {
            base.PostDraw();
            if (glowMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/LOHAS/LOHAS_PodGlowArc", false)
                    ?? ContentFinder<Texture2D>.Get("Things/Mote/Glow", false)
                    ?? BaseContent.WhiteTex;
                glowMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow));
            }
            if (arcMesh == null)
            {
                arcMesh = BuildArcMesh(ARC_SPAN_DEG, 0.86f, 1.0f, 16);
            }

            float t = (Find.TickManager.TicksGame % ROTATION_PERIOD_TICKS) / ROTATION_PERIOD_TICKS;
            float startAngle = t * 360f; // 配合负角度旋转实现顺时针观感

            Vector3 pos = parent.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            float scale = (float)parent.def.size.x; // 2x2=2

            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, -startAngle, 0f), new Vector3(scale, 1f, scale));
            glowMat.color = GLOW_COLOR;
            Graphics.DrawMesh(arcMesh, matrix, glowMat, 0);
        }

        /// <summary>生成环形弧面mesh（单位圆内，XZ平面）。</summary>
        private static Mesh BuildArcMesh(float spanDeg, float innerR, float outerR, int segments)
        {
            Mesh mesh = new Mesh();
            int cols = segments + 1;
            Vector3[] verts = new Vector3[cols * 2];
            Vector2[] uvs = new Vector2[cols * 2];
            int[] tris = new int[segments * 6];

            float startRad = -spanDeg * 0.5f * Mathf.Deg2Rad;
            float stepRad = spanDeg * Mathf.Deg2Rad / segments;

            for (int i = 0; i < cols; i++)
            {
                float a = startRad + stepRad * i;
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

    public class CompProperties_LOHASRotatingGlow : CompProperties
    {
        public CompProperties_LOHASRotatingGlow()
        {
            compClass = typeof(Comp_LOHASRotatingGlow);
        }
    }
}
