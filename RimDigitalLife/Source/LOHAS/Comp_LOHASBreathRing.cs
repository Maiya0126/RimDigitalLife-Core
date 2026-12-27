using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活建筑外圈呼吸灯公共绘制工具：程序生成整圈圆环mesh，单个透明DrawMesh/帧。
    /// 各建筑组件只在“工作中”调用，停工时完全不绘制。
    /// </summary>
    internal static class LOHASRingGlowUtil
    {
        private static Material glowMat;
        private static Mesh ringMesh;

        private const float STANDBY_PERIOD_TICKS = 180f; // 待机3秒一次呼吸
        private const float WORKING_PERIOD_TICKS = 90f;  // 工作/治疗1.5秒一次呼吸
        private const int SEGMENTS = 48;
        public const float WorkingIntensity = 1.4f;

        private static readonly Color GLOW_COLOR = new Color(0.35f, 0.65f, 1f, 1f);

        public static void DrawThingRing(Thing thing, float intensity = 1f)
        {
            if (thing == null || !thing.Spawned || intensity <= 0f)
            {
                return;
            }
            if (glowMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get("Things/Building/LOHAS/LOHAS_RingGlow", false)
                    ?? BaseContent.WhiteTex;
                glowMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow));
            }
            if (ringMesh == null)
            {
                ringMesh = BuildRingMesh(0.54f, 0.64f, SEGMENTS);
            }

            float level = Mathf.InverseLerp(0.4f, WorkingIntensity, intensity);
            float period = Mathf.Lerp(STANDBY_PERIOD_TICKS, WORKING_PERIOD_TICKS, level);
            float phase = (Find.TickManager.TicksGame % period) / period;
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            Color c = GLOW_COLOR;
            c.a = Mathf.Lerp(Mathf.Lerp(0.16f, 0.4f, level), Mathf.Lerp(0.5f, 1f, level), pulse);

            Vector3 pos = thing.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            float scale = Mathf.Max(1f, (float)thing.def.size.x);

            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(scale, 1f, scale));
            glowMat.color = c;
            Graphics.DrawMesh(ringMesh, matrix, glowMat, 0);
        }

        /// <summary>生成单位圆整环mesh（XZ平面，uv横向环向、纵向内外）。</summary>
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

    /// <summary>
    /// 乐活膳坊处理中心/睡眠舱/育婴舱外圈呼吸灯：仅在建筑工作时绘制整圈蓝光，停工时全灭。
    /// </summary>
    public class Comp_LOHASBreathRing : ThingComp
    {
        private float GlowIntensity()
        {
            if (parent is Building_LOHASFoodProcessor processor)
            {
                if (processor.IsConverting) return LOHASRingGlowUtil.WorkingIntensity;
                return processor.PoweredOn ? 0.4f : 0f;
            }
            if (parent is Building_LOHASDreamPod dreamPod)
            {
                if (dreamPod.IsOperating) return LOHASRingGlowUtil.WorkingIntensity;
                return dreamPod.HasEnergy ? 0.4f : 0f;
            }
            if (parent is Building_LOHASBabyHub babyHub)
            {
                if (babyHub.IsOperating) return LOHASRingGlowUtil.WorkingIntensity;
                return babyHub.IsPowered ? 0.4f : 0f;
            }
            return 0f;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            float intensity = GlowIntensity();
            if (intensity > 0f)
            {
                LOHASRingGlowUtil.DrawThingRing(parent, intensity);
            }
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
