using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 按原版品质色阶映射悬浮装备的亮度：低品质压暗，高品质叠加彩色柔光。
    /// 只叠加材质着色，不改变装备数值，也不引入额外等级系统。
    /// </summary>
    public static class TVQualityGlow
    {
        private static readonly Dictionary<Texture, Material> GlowMats = new Dictionary<Texture, Material>();
        private static readonly Dictionary<Texture, Material> DarkMats = new Dictionary<Texture, Material>();

        public static Color ColorFor(QualityCategory quality)
        {
            switch (quality)
            {
                case QualityCategory.Awful: return new Color(0.42f, 0.42f, 0.44f, 1f);
                case QualityCategory.Poor: return new Color(0.68f, 0.68f, 0.70f, 1f);
                case QualityCategory.Normal: return Color.white;
                case QualityCategory.Good: return new Color(0.32f, 0.86f, 0.45f, 1f);
                case QualityCategory.Excellent: return new Color(0.28f, 0.66f, 1f, 1f);
                case QualityCategory.Masterwork: return new Color(0.80f, 0.46f, 1f, 1f);
                case QualityCategory.Legendary: return new Color(1f, 0.80f, 0.24f, 1f);
                default: return Color.white;
            }
        }

        public static float BrightnessFor(QualityCategory quality)
        {
            switch (quality)
            {
                case QualityCategory.Awful: return 0.30f;
                case QualityCategory.Poor: return 0.50f;
                case QualityCategory.Normal: return 0.68f;
                case QualityCategory.Good: return 0.78f;
                case QualityCategory.Excellent: return 0.86f;
                case QualityCategory.Masterwork: return 0.93f;
                case QualityCategory.Legendary: return 1f;
                default: return 0.68f;
            }
        }

        public static void DrawOverlay(Graphic graphic, Vector3 pos, float rotation, QualityCategory quality)
        {
            if (graphic == null) return;
            Material source = graphic.MatSingle;
            if (source == null || source.mainTexture == null) return;
            Mesh mesh = graphic.MeshAt(Rot4.North);
            if (mesh == null) return;
            // 一般品质不叠加任何颜色，保持装备贴图原貌
            if (quality == QualityCategory.Normal) return;
            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, rotation, 0f), Vector3.one);

            if (quality >= QualityCategory.Good)
            {
                Color c = ColorFor(quality);
                float strength = Mathf.Lerp(0.26f, 0.66f, BrightnessFor(quality));
                Material mat = GetMaterial(GlowMats, source.mainTexture, ShaderDatabase.MoteGlow);
                mat.color = new Color(c.r, c.g, c.b, strength);
                Graphics.DrawMesh(mesh, matrix, mat, 0);
            }
            else if (quality <= QualityCategory.Poor)
            {
                float dark = quality == QualityCategory.Awful ? 0.38f : 0.20f;
                Material mat = GetMaterial(DarkMats, source.mainTexture, ShaderDatabase.Transparent);
                mat.color = new Color(0f, 0f, 0f, dark);
                Graphics.DrawMesh(mesh, matrix, mat, 0);
            }
        }

        private static Material GetMaterial(Dictionary<Texture, Material> cache, Texture tex, Shader shader)
        {
            Material mat;
            if (cache.TryGetValue(tex, out mat) && mat != null) return mat;
            mat = new Material(shader);
            mat.mainTexture = tex;
            mat.DisableKeyword("_NORMALMAP");
            cache[tex] = mat;
            return mat;
        }
    }
}
