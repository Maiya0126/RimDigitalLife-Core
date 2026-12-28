using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活建筑轮廓呼吸灯公共绘制工具：使用按素材轮廓预生成的发光贴图（EdgeGlow，384x384 原图居中留边），
    /// 与原建筑同位置、同 drawSize（按 1.5 倍画布换算）叠加，紧贴机身外缘发光。
    /// 各建筑组件只在通电/待机或工作时调用，完全不绘制圆环。
    /// </summary>
    [StaticConstructorOnStartup]
    internal static class LOHASRingGlowUtil
    {
        private static readonly Dictionary<string, Material> GlowMats = new Dictionary<string, Material>();
        private static readonly Dictionary<ThingDef, string[]> GlowPathCache = new Dictionary<ThingDef, string[]>();

        private const float STANDBY_PERIOD_TICKS = 480f; // 待机8秒一次呼吸（放慢）
        private const float WORKING_PERIOD_TICKS = 120f; // 工作/治疗2秒一次呼吸
        private const float EdgeCanvasRatio = 1.5f;      // 384 / 256，原图居中留 64px 外发光
        public const float WorkingIntensity = 1.4f;

        private static readonly Color GLOW_COLOR = new Color(0.45f, 0.78f, 1f, 1f);

        public static void DrawThingRing(Thing thing, float intensity = 1f)
        {
            if (thing == null || !thing.Spawned || intensity <= 0f)
            {
                return;
            }
            string texPath = ResolveGlowPath(thing);
            if (texPath == null)
            {
                return;
            }
            if (!GlowMats.TryGetValue(texPath, out Material glowMat) || glowMat == null)
            {
                Texture2D tex = ContentFinder<Texture2D>.Get(texPath, false);
                if (tex == null)
                {
                    return;
                }
                glowMat = MaterialPool.MatFrom(new MaterialRequest(tex, ShaderDatabase.MoteGlow));
                GlowMats[texPath] = glowMat;
            }

            float level = Mathf.InverseLerp(0.4f, WorkingIntensity, intensity);
            float period = Mathf.Lerp(STANDBY_PERIOD_TICKS, WORKING_PERIOD_TICKS, level);
            float phase = (Find.TickManager.TicksGame % period) / period;
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
            Color c = GLOW_COLOR;
            c.a = Mathf.Lerp(Mathf.Lerp(0.18f, 0.55f, level), Mathf.Lerp(0.5f, 1f, level), pulse);

            Vector2 drawSize = thing.def.graphicData != null
                ? thing.def.graphicData.drawSize
                : new Vector2(thing.def.size.x, thing.def.size.z);

            Vector3 pos = thing.DrawPos;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.1f;
            Matrix4x4 matrix = Matrix4x4.TRS(
                pos,
                Quaternion.identity,
                new Vector3(drawSize.x * EdgeCanvasRatio, 1f, drawSize.y * EdgeCanvasRatio));
            glowMat.color = c;
            Graphics.DrawMesh(MeshPool.plane10, matrix, glowMat, 0);
        }

        /// <summary>把建筑贴图路径映射到 EdgeGlow 子目录下的轮廓发光贴图（四向建筑按当前朝向取对应图）。</summary>
        private static string ResolveGlowPath(Thing thing)
        {
            ThingDef def = thing?.def;
            GraphicData gd = def?.graphicData;
            if (gd == null || string.IsNullOrEmpty(gd.texPath))
            {
                return null;
            }
            if (!GlowPathCache.TryGetValue(def, out string[] paths))
            {
                string src = gd.texPath;
                int slash = src.LastIndexOf('/');
                string file = slash >= 0 ? src.Substring(slash + 1) : src;
                string basePath = "Things/Building/LOHAS/EdgeGlow/" + file;
                paths = new[]
                {
                    basePath + "_north",
                    basePath + "_east",
                    basePath + "_south",
                    basePath + "_west",
                    basePath
                };
                GlowPathCache[def] = paths;
            }
            int slot = thing.Graphic is Graphic_Multi ? (thing.Rotation.AsInt & 3) : 4;
            return paths[slot];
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
