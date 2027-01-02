using System;
using System.Collections.Generic;
using System.Globalization;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>模组设置页：与悬浮装备窗口同一套 HUD 科技风的动态参数面板。</summary>
    public class TVSettingsPanel
    {
        private const float TopBarHeight = 84f;
        private const float FooterHeight = 36f;
        private const float RowHeight = 42f;
        private const float CardGap = 8f;
        private const float LeftWidth = 200f;

        private static readonly Color BgColor = new Color(0.027f, 0.063f, 0.102f, 0.97f);
        private static readonly Color PanelFill = new Color(0.035f, 0.11f, 0.16f, 0.78f);
        private static readonly Color Cyan = new Color(0.31f, 0.85f, 1f, 1f);
        private static readonly Color CyanDim = new Color(0.31f, 0.85f, 1f, 0.28f);
        private static readonly Color TextMuted = new Color(0.62f, 0.78f, 0.86f, 1f);
        private static readonly Color Orange = new Color(1f, 0.72f, 0.3f, 1f);
        private static readonly Color Green = new Color(0.35f, 0.92f, 0.62f, 1f);
        private static readonly Color Purple = new Color(0.72f, 0.6f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.86f, 0.42f, 1f);

        private static Texture2D glowTex;
        private static Texture2D ringTex;
        private static Texture2D fillTex;

        private sealed class SliderDef
        {
            public string Key;
            public string LabelKey;
            public string DescKey;
            public string UnitKey;
            public float Min;
            public float Max;
            public float Step;
            public float Default;
            public Color Accent;
            public Func<TacticalVestSettings, float> Get;
            public Action<TacticalVestSettings, float> Set;
        }

        private sealed class ToggleDef
        {
            public string Key;
            public string LabelKey;
            public string DescKey;
            public Color Accent;
            public Func<TacticalVestSettings, bool> Get;
            public Action<TacticalVestSettings, bool> Set;
        }

        private sealed class GroupDef
        {
            public string TitleKey;
            public Color Accent;
            public SliderDef[] Items;
            public ToggleDef[] Toggles;
        }

        private readonly TacticalVestMod mod;
        private readonly TacticalVestSettings settings;
        private readonly Dictionary<string, string> buffers = new Dictionary<string, string>();
        private readonly GroupDef[] leftGroups;
        private readonly GroupDef[] rightGroups;
        private readonly SliderDef carryDef;
        private readonly SliderDef flightMoveSpeed;
        private readonly SliderDef durabilityThresholdDef;
        private Vector2 leftScroll;
        private Vector2 rightScroll;
        private Texture2D vestTex;
        private bool vestTexLoaded;
        private float savedFlashUntil;

        public TVSettingsPanel(TacticalVestMod mod, TacticalVestSettings settings)
        {
            this.mod = mod;
            this.settings = settings;

            carryDef = new SliderDef
            {
                Key = "carry",
                LabelKey = "TV_Settings_CarryBonus",
                DescKey = "TV_Settings_CarryBonusDesc",
                UnitKey = "TV_Settings_Unit_Points",
                Min = TacticalVestSettings.MinCarryBonus,
                Max = TacticalVestSettings.MaxCarryBonus,
                Step = 10f,
                Default = TacticalVestSettings.DefaultCarryBonus,
                Accent = Green,
                Get = s => s.carryCapacityBonus,
                Set = (s, v) => s.carryCapacityBonus = v
            };
            SliderDef funnelDamage = new SliderDef
            {
                Key = "funnelDamage",
                LabelKey = "TV_Settings_FunnelDamage",
                DescKey = "TV_Settings_FunnelDamageDesc",
                UnitKey = "TV_Settings_Unit_Points",
                Min = TacticalVestSettings.MinFunnelDamage,
                Max = TacticalVestSettings.MaxFunnelDamage,
                Step = 1f,
                Default = TacticalVestSettings.DefaultFunnelDamage,
                Accent = Orange,
                Get = s => s.funnelDamage,
                Set = (s, v) => s.funnelDamage = v
            };
            SliderDef funnelRange = new SliderDef
            {
                Key = "funnelRange",
                LabelKey = "TV_Settings_FunnelRange",
                DescKey = "TV_Settings_FunnelRangeDesc",
                UnitKey = "TV_Settings_Unit_Tiles",
                Min = TacticalVestSettings.MinFunnelRange,
                Max = TacticalVestSettings.MaxFunnelRange,
                Step = 1f,
                Default = TacticalVestSettings.DefaultFunnelRange,
                Accent = Orange,
                Get = s => s.funnelRange,
                Set = (s, v) => s.funnelRange = v
            };
            SliderDef funnelCooldown = new SliderDef
            {
                Key = "funnelCooldown",
                LabelKey = "TV_Settings_FunnelCooldown",
                DescKey = "TV_Settings_FunnelCooldownDesc",
                UnitKey = "TV_Settings_Unit_Seconds",
                Min = TacticalVestSettings.MinFunnelCooldown,
                Max = TacticalVestSettings.MaxFunnelCooldown,
                Step = 0.5f,
                Default = TacticalVestSettings.DefaultFunnelCooldown,
                Accent = Orange,
                Get = s => s.funnelCooldownSeconds,
                Set = (s, v) => s.funnelCooldownSeconds = v
            };
            SliderDef funnelDurability = new SliderDef
            {
                Key = "funnelDurability",
                LabelKey = "TV_Settings_FunnelDurability",
                DescKey = "TV_Settings_FunnelDurabilityDesc",
                UnitKey = "TV_Settings_Unit_Points",
                Min = TacticalVestSettings.MinFunnelDurabilityCost,
                Max = TacticalVestSettings.MaxFunnelDurabilityCost,
                Step = 5f,
                Default = TacticalVestSettings.DefaultFunnelDurabilityCost,
                Accent = Orange,
                Get = s => s.funnelDurabilityCost,
                Set = (s, v) => s.funnelDurabilityCost = v
            };
            flightMoveSpeed = new SliderDef
            {
                Key = "flightMoveSpeed",
                LabelKey = "TV_Settings_FlightMoveSpeed",
                DescKey = "TV_Settings_FlightMoveSpeedDesc",
                UnitKey = "TV_Settings_Unit_Speed",
                Min = TacticalVestSettings.MinFlightMoveSpeed,
                Max = TacticalVestSettings.MaxFlightMoveSpeed,
                Step = 0.1f,
                Default = TacticalVestSettings.DefaultFlightMoveSpeed,
                Accent = Cyan,
                Get = s => s.flightMoveSpeed,
                Set = (s, v) => s.flightMoveSpeed = v
            };
            SliderDef flightRange = new SliderDef
            {
                Key = "flightRange",
                LabelKey = "TV_Settings_FlightRange",
                DescKey = "TV_Settings_FlightRangeDesc",
                UnitKey = "TV_Settings_Unit_Tiles",
                Min = TacticalVestSettings.MinFlightRange,
                Max = TacticalVestSettings.MaxFlightRange,
                Step = 1f,
                Default = TacticalVestSettings.DefaultFlightRange,
                Accent = Cyan,
                Get = s => s.flightRange,
                Set = (s, v) => s.flightRange = v
            };
            SliderDef flightCooldown = new SliderDef
            {
                Key = "flightCooldown",
                LabelKey = "TV_Settings_FlightCooldown",
                DescKey = "TV_Settings_FlightCooldownDesc",
                UnitKey = "TV_Settings_Unit_Seconds",
                Min = TacticalVestSettings.MinFlightCooldown,
                Max = TacticalVestSettings.MaxFlightCooldown,
                Step = 0.5f,
                Default = TacticalVestSettings.DefaultFlightCooldown,
                Accent = Cyan,
                Get = s => s.flightCooldownSeconds,
                Set = (s, v) => s.flightCooldownSeconds = v
            };
            SliderDef flightDurability = new SliderDef
            {
                Key = "flightDurability",
                LabelKey = "TV_Settings_FlightDurability",
                DescKey = "TV_Settings_FlightDurabilityDesc",
                UnitKey = "TV_Settings_Unit_Points",
                Min = TacticalVestSettings.MinFlightDurabilityCost,
                Max = TacticalVestSettings.MaxFlightDurabilityCost,
                Step = 10f,
                Default = TacticalVestSettings.DefaultFlightDurabilityCost,
                Accent = Cyan,
                Get = s => s.flightDurabilityCost,
                Set = (s, v) => s.flightDurabilityCost = v
            };
            SliderDef empStun = new SliderDef
            {
                Key = "empStun",
                LabelKey = "TV_Settings_EMPStun",
                DescKey = "TV_Settings_EMPStunDesc",
                UnitKey = "TV_Settings_Unit_Seconds",
                Min = TacticalVestSettings.MinEMPStun,
                Max = TacticalVestSettings.MaxEMPStun,
                Step = 0.5f,
                Default = TacticalVestSettings.DefaultEMPStun,
                Accent = Gold,
                Get = s => s.empStunSeconds,
                Set = (s, v) => s.empStunSeconds = v
            };
            SliderDef empDamage = new SliderDef
            {
                Key = "empDamage",
                LabelKey = "TV_Settings_EMPDamage",
                DescKey = "TV_Settings_EMPDamageDesc",
                UnitKey = "TV_Settings_Unit_Points",
                Min = TacticalVestSettings.MinEMPDamage,
                Max = TacticalVestSettings.MaxEMPDamage,
                Step = 5f,
                Default = TacticalVestSettings.DefaultEMPDamage,
                Accent = Gold,
                Get = s => s.empDamage,
                Set = (s, v) => s.empDamage = v
            };
            SliderDef auxMultiplier = new SliderDef
            {
                Key = "auxMultiplier",
                LabelKey = "TV_Settings_AuxMultiplier",
                DescKey = "TV_Settings_AuxMultiplierDesc",
                UnitKey = "TV_Settings_Unit_Multiplier",
                Min = TacticalVestSettings.MinAuxMultiplier,
                Max = TacticalVestSettings.MaxAuxMultiplier,
                Step = 0.1f,
                Default = TacticalVestSettings.DefaultAuxMultiplier,
                Accent = Purple,
                Get = s => s.auxEffectMultiplier,
                Set = (s, v) => s.auxEffectMultiplier = v
            };
            SliderDef wingScaleDef = new SliderDef
            {
                Key = "wingScale",
                LabelKey = "TV_Settings_WingScale",
                DescKey = "TV_Settings_WingScaleDesc",
                UnitKey = "TV_Settings_Unit_Multiplier",
                Min = TacticalVestSettings.MinWingScale,
                Max = TacticalVestSettings.MaxWingScale,
                Step = 0.05f,
                Default = TacticalVestSettings.DefaultWingScale,
                Accent = Cyan,
                Get = s => s.wingScale,
                Set = (s, v) => s.wingScale = v
            };

            durabilityThresholdDef = new SliderDef
            {
                Key = "durabilityThreshold",
                LabelKey = "TV_Settings_DurabilityThreshold",
                DescKey = "TV_Settings_DurabilityThresholdDesc",
                UnitKey = "TV_Settings_Unit_Percent",
                Min = TacticalVestSettings.MinDurabilityWarningThreshold * 100f,
                Max = TacticalVestSettings.MaxDurabilityWarningThreshold * 100f,
                Step = 5f,
                Default = TacticalVestSettings.DefaultDurabilityWarningThreshold * 100f,
                Accent = Orange,
                Get = s => s.durabilityWarningThreshold * 100f,
                Set = (s, v) => s.durabilityWarningThreshold = v / 100f
            };
            ToggleDef warningToggle = new ToggleDef
            {
                Key = "durabilityWarning",
                LabelKey = "TV_Settings_DurabilityWarning",
                DescKey = "TV_Settings_DurabilityWarningDesc",
                Accent = Orange,
                Get = s => s.durabilityWarningEnabled,
                Set = (s, v) => s.durabilityWarningEnabled = v
            };
            ToggleDef autoRepairToggle = new ToggleDef
            {
                Key = "autoRepair",
                LabelKey = "TV_Settings_AutoRepair",
                DescKey = "TV_Settings_AutoRepairDesc",
                Accent = Green,
                Get = s => s.autoRepairEnabled,
                Set = (s, v) => s.autoRepairEnabled = v
            };

            leftGroups = new GroupDef[]
            {
                new GroupDef
                {
                    TitleKey = "TV_Settings_CarryHeader",
                    Accent = Green,
                    Items = new SliderDef[] { carryDef }
                },
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_Funnel",
                    Accent = Orange,
                    Items = new SliderDef[] { funnelDamage, funnelRange, funnelCooldown, funnelDurability }
                },
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_Aux",
                    Accent = Purple,
                    Items = new SliderDef[] { auxMultiplier }
                },
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_Visual",
                    Accent = Cyan,
                    Items = new SliderDef[] { wingScaleDef }
                }
            };
            rightGroups = new GroupDef[]
            {
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_Flight",
                    Accent = Cyan,
                    Items = new SliderDef[] { flightMoveSpeed, flightRange, flightCooldown, flightDurability }
                },
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_EMP",
                    Accent = Gold,
                    Items = new SliderDef[] { empStun, empDamage }
                },
                new GroupDef
                {
                    TitleKey = "TV_Settings_Group_Maintenance",
                    Accent = Green,
                    Items = new SliderDef[] { durabilityThresholdDef },
                    Toggles = new ToggleDef[] { warningToggle, autoRepairToggle }
                }
            };
        }

        public void Draw(Rect inRect)
        {
            EnsureTextures();
            if (!vestTexLoaded)
            {
                vestTex = ContentFinder<Texture2D>.Get("TV/TV_GearVest_Advanced", false);
                vestTexLoaded = true;
            }
            DrawBackdrop(inRect);
            DrawHeader(inRect);

            Rect body = new Rect(inRect.x + 24f, inRect.y + TopBarHeight + 12f,
                inRect.width - 48f, inRect.height - TopBarHeight - 12f - FooterHeight);
            if (body.height < 120f) body.height = 120f;

            DrawRadar(new Rect(body.x, body.y, LeftWidth, body.height));

            float sepX = body.x + LeftWidth + 8f;
            DrawLine(new Vector2(sepX, body.y + 4f), new Vector2(sepX, body.yMax - 4f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.2f), 1f);
            for (float ty = body.y + 20f; ty < body.yMax - 8f; ty += 28f)
            {
                DrawLine(new Vector2(sepX - 4f, ty), new Vector2(sepX + 4f, ty),
                    new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f), 1f);
            }

            Rect content = new Rect(body.x + LeftWidth + 18f, body.y,
                body.width - LeftWidth - 18f, body.height);
            float colGap = 12f;
            float colW = (content.width - colGap) * 0.5f;
            DrawColumn(new Rect(content.x, content.y, colW, content.height), leftGroups, false, ref leftScroll);
            DrawColumn(new Rect(content.x + colW + colGap, content.y, colW, content.height), rightGroups, true, ref rightScroll);

            DrawFooter(inRect);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------
        // 顶栏 / 底栏 / 左侧动态仪表
        // ------------------------------------------------------------------

        private void DrawHeader(Rect inRect)
        {
            float x = inRect.x + 28f;
            float y = inRect.y + 12f;
            float t = Time.realtimeSinceStartup;

            DrawText(new Rect(x, y, 380f, 16f), "TV-OS // CONFIG MATRIX", GameFont.Tiny, Cyan);
            DrawText(new Rect(x, y + 16f, 480f, 34f), "TV_Settings_Title".Translate(), GameFont.Medium, Color.white);
            DrawText(new Rect(x, y + 50f, 560f, 20f),
                "TV_Settings_Subtitle".Translate(TacticalVestMod.ModVersion), GameFont.Small, TextMuted);

            float blink = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 1.6f));
            DrawTex(new Rect(inRect.xMax - 210f, y + 3f, 10f, 10f), fillTex, new Color(Green.r, Green.g, Green.b, blink));
            DrawText(new Rect(inRect.xMax - 192f, y - 2f, 160f, 18f), "CONFIG LINK // ONLINE", GameFont.Tiny,
                new Color(0.62f, 0.86f, 0.92f, 0.95f));

            Rect resetRect = new Rect(inRect.xMax - 196f, inRect.y + 38f, 120f, 28f);
            bool resetClicked = DrawTechButton(resetRect, "TV_Settings_Reset".Translate(), Orange);
            TooltipHandler.TipRegion(resetRect, new TipSignal("TV_Settings_ResetHint".Translate(), 74902));
            if (resetClicked)
            {
                ResetAll();
            }

            float lineY = inRect.y + TopBarHeight;
            DrawLine(new Vector2(inRect.x + 24f, lineY), new Vector2(inRect.xMax - 24f, lineY), CyanDim, 1f);
            float sweepX = inRect.x + 24f + Mathf.Repeat(t * 70f, inRect.width - 48f);
            float sweepEnd = Mathf.Min(sweepX + 90f, inRect.xMax - 24f);
            DrawLine(new Vector2(sweepX, lineY), new Vector2(sweepEnd, lineY), new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f), 2f);
        }

        private void DrawFooter(Rect inRect)
        {
            float y = inRect.yMax - FooterHeight + 8f;
            DrawText(new Rect(inRect.x + 28f, y, inRect.width - 160f, 22f),
                "TV_Settings_Hint".Translate(), GameFont.Tiny, TextMuted);
            DrawText(new Rect(inRect.xMax - 130f, y, 102f, 22f), "TV-OS " + TacticalVestMod.ModVersion,
                GameFont.Tiny, new Color(Cyan.r, Cyan.g, Cyan.b, 0.75f), TextAnchor.UpperRight);
        }

        private void DrawRadar(Rect rect)
        {
            float t = Time.realtimeSinceStartup;
            float cx = rect.center.x;
            float cy = rect.y + rect.height * 0.40f;

            float pulse = 0.18f + 0.06f * Mathf.Sin(t * 2.2f);
            DrawTex(new Rect(cx - 112f, cy - 112f, 224f, 224f), glowTex, new Color(Cyan.r, Cyan.g, Cyan.b, pulse));

            Vector2 center = new Vector2(cx, cy);
            DrawRing(center, 86f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
            DrawRing(center, 68f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f));

            for (int i = 0; i < 30; i++)
            {
                float angle = (i * 12f + t * 14f) * Mathf.Deg2Rad;
                float r1 = 92f;
                float r2 = i % 5 == 0 ? 104f : 97f;
                Color c = new Color(Cyan.r, Cyan.g, Cyan.b, i % 5 == 0 ? 0.6f : 0.28f);
                DrawLine(new Vector2(cx + Mathf.Cos(angle) * r1, cy + Mathf.Sin(angle) * r1),
                    new Vector2(cx + Mathf.Cos(angle) * r2, cy + Mathf.Sin(angle) * r2), c, 1.5f);
            }
            for (int i = 0; i < 48; i++)
            {
                float angle = (i * 7.5f - t * 8f) * Mathf.Deg2Rad;
                DrawLine(new Vector2(cx + Mathf.Cos(angle) * 110f, cy + Mathf.Sin(angle) * 110f),
                    new Vector2(cx + Mathf.Cos(angle) * 115f, cy + Mathf.Sin(angle) * 115f),
                    new Color(Cyan.r, Cyan.g, Cyan.b, 0.26f), 1f);
            }

            float a1 = t * 38f * Mathf.Deg2Rad;
            DrawTex(new Rect(cx + Mathf.Cos(a1) * 86f - 8f, cy + Mathf.Sin(a1) * 86f - 8f, 16f, 16f), glowTex,
                new Color(Green.r, Green.g, Green.b, 0.75f));
            DrawTex(new Rect(cx + Mathf.Cos(a1) * 86f - 3f, cy + Mathf.Sin(a1) * 86f - 3f, 6f, 6f), fillTex, Green);

            float a2 = (-t * 26f + 130f) * Mathf.Deg2Rad;
            DrawTex(new Rect(cx + Mathf.Cos(a2) * 104f - 7f, cy + Mathf.Sin(a2) * 104f - 7f, 14f, 14f), glowTex,
                new Color(Orange.r, Orange.g, Orange.b, 0.65f));
            DrawTex(new Rect(cx + Mathf.Cos(a2) * 104f - 2.5f, cy + Mathf.Sin(a2) * 104f - 2.5f, 5f, 5f), fillTex, Orange);

            DrawTex(new Rect(cx - 54f, cy - 54f, 108f, 108f), fillTex, new Color(0.04f, 0.12f, 0.17f, 0.95f));
            DrawRing(center, 56f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f));

            float iconScale = 1f + 0.025f * Mathf.Sin(t * 2.2f);
            float size = 88f * iconScale;
            if (vestTex != null)
            {
                DrawTex(new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size), vestTex, Color.white);
            }
            else
            {
                DrawTex(new Rect(cx - 30f, cy - 30f, 60f, 60f), TVIcons.Equip != null ? TVIcons.Equip : fillTex, Color.white);
            }

            DrawText(new Rect(rect.x, cy + 124f, rect.width, 18f),
                "TV_Settings_Status".Translate(), GameFont.Tiny, new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), TextAnchor.MiddleCenter);
            DrawText(new Rect(rect.x, cy + 143f, rect.width, 18f),
                "TV_Settings_StatusSub".Translate(CountParams().ToString()), GameFont.Tiny, TextMuted, TextAnchor.MiddleCenter);
            DrawText(new Rect(rect.x, rect.yMax - 20f, rect.width, 18f),
                "TV-OS // SETTINGS", GameFont.Tiny, new Color(Cyan.r, Cyan.g, Cyan.b, 0.45f), TextAnchor.MiddleCenter);
        }

        private int CountParams()
        {
            int n = 0;
            for (int i = 0; i < leftGroups.Length; i++) n += leftGroups[i].Items.Length + (leftGroups[i].Toggles != null ? leftGroups[i].Toggles.Length : 0);
            for (int i = 0; i < rightGroups.Length; i++) n += rightGroups[i].Items.Length + (rightGroups[i].Toggles != null ? rightGroups[i].Toggles.Length : 0);
            return n;
        }

        // ------------------------------------------------------------------
        // 卡片与滑块行
        // ------------------------------------------------------------------

        private static float GroupHeight(GroupDef group)
        {
            float toggles = group.Toggles != null ? group.Toggles.Length * 30f : 0f;
            return 10f + 22f + group.Items.Length * RowHeight + toggles + 8f;
        }

        private void DrawColumn(Rect rect, GroupDef[] groups, bool withOps, ref Vector2 scroll)
        {
            float total = 0f;
            for (int i = 0; i < groups.Length; i++) total += GroupHeight(groups[i]) + CardGap;
            if (withOps) total += 96f;
            if (total <= rect.height)
            {
                DrawColumnContent(rect, groups, withOps);
                return;
            }
            Rect view = new Rect(0f, 0f, rect.width - 16f, total);
            Widgets.BeginScrollView(rect, ref scroll, view);
            DrawColumnContent(view, groups, withOps);
            Widgets.EndScrollView();
        }

        private void DrawColumnContent(Rect rect, GroupDef[] groups, bool withOps)
        {
            float y = rect.y;
            for (int i = 0; i < groups.Length; i++)
            {
                GroupDef group = groups[i];
                float h = GroupHeight(group);
                DrawGroup(new Rect(rect.x, y, rect.width, h), group);
                y += h + CardGap;
            }
            if (withOps)
            {
                DrawOpsCard(new Rect(rect.x, y, rect.width, 96f));
            }
        }

        private void DrawGroup(Rect card, GroupDef group)
        {
            Widgets.DrawBoxSolid(card, PanelFill);
            DrawRectOutline(card, new Color(group.Accent.r, group.Accent.g, group.Accent.b, 0.32f), 1f);
            DrawCornerBrackets(card, group.Accent, 10f, 2f);

            Widgets.DrawBoxSolid(new Rect(card.x + 12f, card.y + 13f, 4f, 14f), group.Accent);
            DrawText(new Rect(card.x + 22f, card.y + 8f, card.width - 34f, 22f),
                group.TitleKey.Translate(), GameFont.Small, group.Accent);

            float rowY = card.y + 32f;
            for (int i = 0; i < group.Items.Length; i++)
            {
                DrawSliderRow(new Rect(card.x + 12f, rowY, card.width - 24f, RowHeight), group.Items[i], i);
                rowY += RowHeight;
            }
            if (group.Toggles != null)
            {
                for (int i = 0; i < group.Toggles.Length; i++)
                {
                    DrawToggleRow(new Rect(card.x + 12f, rowY, card.width - 24f, 30f), group.Toggles[i], i);
                    rowY += 30f;
                }
            }
        }

        private void DrawToggleRow(Rect row, ToggleDef def, int rowIndex)
        {
            bool value = def.Get(settings);
            if (Mouse.IsOver(row))
            {
                Widgets.DrawBoxSolid(row, new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.045f));
            }
            Rect box = new Rect(row.x + 2f, row.y + 6f, 16f, 16f);
            Widgets.DrawBoxSolid(box, value ? new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.75f) : new Color(0.04f, 0.12f, 0.16f, 0.9f));
            DrawRectOutline(box, def.Accent, 1f);
            if (value)
            {
                Widgets.DrawBoxSolid(new Rect(box.x + 4f, box.y + 4f, 8f, 8f), new Color(0.92f, 1f, 0.96f, 0.95f));
            }
            DrawText(new Rect(row.x + 26f, row.y + 4f, row.width - 30f, 20f),
                def.LabelKey.Translate(), GameFont.Tiny, new Color(0.88f, 0.96f, 1f, 1f));
            TooltipHandler.TipRegion(row, new TipSignal(def.DescKey.Translate(), 74910 + rowIndex + def.Key.Length * 17));
            if (Widgets.ButtonInvisible(row))
            {
                def.Set(settings, !value);
                mod.WriteSettings();
                savedFlashUntil = Time.realtimeSinceStartup + 1.6f;
            }
        }

        private void DrawSliderRow(Rect row, SliderDef def, int rowIndex)
        {
            float value = def.Get(settings);
            float t = Time.realtimeSinceStartup;

            if (Mouse.IsOver(row))
            {
                Widgets.DrawBoxSolid(row, new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.045f));
            }

            const float inputW = 54f;
            Rect inputRect = new Rect(row.xMax - inputW, row.y - 1f, inputW, 20f);
            Rect unitRect = new Rect(inputRect.x - 38f, row.y, 36f, 18f);
            Rect labelRect = new Rect(row.x + 2f, row.y + 1f, row.width - inputW - 44f, 18f);

            DrawText(new Rect(labelRect.x, labelRect.y, labelRect.width, 18f),
                def.LabelKey.Translate(), GameFont.Tiny, new Color(0.88f, 0.96f, 1f, 1f));
            DrawText(unitRect, def.UnitKey.Translate(), GameFont.Tiny,
                new Color(TextMuted.r, TextMuted.g, TextMuted.b, 0.8f), TextAnchor.UpperRight);

            string buf;
            if (!buffers.TryGetValue(def.Key, out buf))
            {
                buf = FormatValue(def, value);
                buffers[def.Key] = buf;
            }
            string ctrlName = "TVSet_" + def.Key;
            GUI.SetNextControlName(ctrlName);
            Widgets.DrawBoxSolid(inputRect, new Color(0.02f, 0.08f, 0.12f, 0.95f));
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Color.white;
            string newBuf = Widgets.TextField(inputRect, buf);
            bool editing = GUI.GetNameOfFocusedControl() == ctrlName;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;

            if (newBuf != buf)
            {
                buffers[def.Key] = newBuf;
                float parsed;
                if (float.TryParse(newBuf, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    float snapped = Snap(def, parsed);
                    if (!Mathf.Approximately(snapped, value))
                    {
                        ApplyValue(def, snapped);
                        value = snapped;
                    }
                }
            }
            else if (!editing)
            {
                string formatted = FormatValue(def, value);
                if (buf != formatted) buffers[def.Key] = formatted;
            }
            DrawRectOutline(inputRect, editing ? def.Accent : new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.35f),
                editing ? 2f : 1f);

            Rect track = new Rect(row.x, row.y + 28f, row.width, 4f);
            Rect hit = new Rect(row.x, row.y + 18f, row.width, 24f);
            int sliderId = GUIUtility.GetControlID(FocusType.Passive, hit);
            Event evt = Event.current;
            if (evt != null)
            {
                if (evt.type == EventType.MouseDown && evt.button == 0 && hit.Contains(evt.mousePosition))
                {
                    GUIUtility.hotControl = sliderId;
                    GUI.FocusControl(null);
                    float nv = ValueFromMouse(def, track, evt.mousePosition.x);
                    if (!Mathf.Approximately(nv, value))
                    {
                        ApplyValue(def, nv);
                        value = nv;
                    }
                    buffers[def.Key] = FormatValue(def, value);
                    evt.Use();
                }
                else if (evt.type == EventType.MouseDrag && GUIUtility.hotControl == sliderId)
                {
                    float nv = ValueFromMouse(def, track, evt.mousePosition.x);
                    if (!Mathf.Approximately(nv, value))
                    {
                        ApplyValue(def, nv);
                        value = nv;
                    }
                    buffers[def.Key] = FormatValue(def, value);
                    evt.Use();
                }
                else if (evt.type == EventType.MouseUp && GUIUtility.hotControl == sliderId)
                {
                    GUIUtility.hotControl = 0;
                    evt.Use();
                }
            }
            bool active = GUIUtility.hotControl == sliderId;
            bool hoverTrack = Mouse.IsOver(hit);

            Widgets.DrawBoxSolid(track, new Color(0.06f, 0.16f, 0.22f, 0.95f));
            DrawRectOutline(track, new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.25f), 1f);
            float fillT = Mathf.InverseLerp(def.Min, def.Max, value);
            if (fillT > 0.001f)
            {
                Widgets.DrawBoxSolid(new Rect(track.x, track.y, track.width * fillT, track.height),
                    new Color(def.Accent.r, def.Accent.g, def.Accent.b, 0.85f));
            }
            float hx = track.x + track.width * fillT;
            float hy = track.center.y;
            float glowA = (hoverTrack || active) ? 0.6f : 0.26f;
            float pulseGlow = active ? 0.55f + 0.1f * Mathf.Sin(t * 8f) : glowA;
            DrawTex(new Rect(hx - 16f, hy - 16f, 32f, 32f), glowTex,
                new Color(def.Accent.r, def.Accent.g, def.Accent.b, pulseGlow));
            DrawTex(new Rect(hx - 5.5f, hy - 5.5f, 11f, 11f), fillTex, def.Accent);
            DrawTex(new Rect(hx - 3f, hy - 3f, 6f, 6f), fillTex, new Color(0.92f, 0.99f, 1f, 1f));

            int tipId = 74100 + (Mathf.Abs(def.Key.GetHashCode()) + rowIndex) % 900;
            TooltipHandler.TipRegion(row, new TipSignal(BuildTip(def), tipId));
        }

        private string BuildTip(SliderDef def)
        {
            string desc = def.DescKey.Translate();
            string range = "TV_Settings_RangeTip".Translate(
                FormatValue(def, def.Min), FormatValue(def, def.Max), FormatValue(def, def.Default));
            return desc + "\n" + range;
        }

        private void ApplyValue(SliderDef def, float newValue)
        {
            float old = def.Get(settings);
            float v = Snap(def, newValue);
            if (Mathf.Approximately(old, v)) return;
            def.Set(settings, v);
            if (def == carryDef || def == flightMoveSpeed) TacticalVestSettings.RefreshCarryCache();
            mod.WriteSettings();
            savedFlashUntil = Time.realtimeSinceStartup + 1.6f;
        }

        private static float ValueFromMouse(SliderDef def, Rect track, float mouseX)
        {
            float t = Mathf.Clamp01((mouseX - track.x) / track.width);
            return Snap(def, Mathf.Lerp(def.Min, def.Max, t));
        }

        private static float Snap(SliderDef def, float value)
        {
            float v = Mathf.Clamp(value, def.Min, def.Max);
            if (def.Step > 0f) v = Mathf.Round(v / def.Step) * def.Step;
            return Mathf.Round(v * 1000f) / 1000f;
        }

        private static string FormatValue(SliderDef def, float value)
        {
            if (def.Step >= 1f) return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
            if (def.Step >= 0.1f) return value.ToString("0.#", CultureInfo.InvariantCulture);
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void ResetAll()
        {
            GUI.FocusControl(null);
            settings.ResetToDefaults();
            settings.ClampAll();
            buffers.Clear();
            TacticalVestSettings.RefreshCarryCache();
            mod.WriteSettings();
            savedFlashUntil = Time.realtimeSinceStartup + 1.6f;
        }

        private void DrawOpsCard(Rect card)
        {
            Widgets.DrawBoxSolid(card, PanelFill);
            DrawRectOutline(card, CyanDim, 1f);
            DrawCornerBrackets(card, Cyan, 10f, 2f);
            Widgets.DrawBoxSolid(new Rect(card.x + 12f, card.y + 13f, 4f, 14f), Cyan);
            DrawText(new Rect(card.x + 22f, card.y + 8f, card.width - 34f, 22f),
                "TV_Settings_Group_Ops".Translate(), GameFont.Small, Cyan);

            Rect button = new Rect(card.x + 12f, card.y + 34f, 150f, 28f);
            bool clicked = DrawTechButton(button, "TV_Settings_Reset".Translate(), Orange);
            TooltipHandler.TipRegion(button, new TipSignal("TV_Settings_ResetHint".Translate(), 74901));
            if (clicked)
            {
                ResetAll();
            }

            float t = Time.realtimeSinceStartup;
            bool saved = t < savedFlashUntil;
            if (saved)
            {
                float fade = Mathf.Clamp01((savedFlashUntil - t) / 0.4f);
                DrawText(new Rect(button.xMax + 10f, button.y, 110f, 28f),
                    "TV_Settings_Saved".Translate(), GameFont.Tiny, new Color(Green.r, Green.g, Green.b, fade),
                    TextAnchor.MiddleLeft);
            }
            else
            {
                DrawText(new Rect(button.xMax + 10f, button.y, 120f, 28f),
                    "TV_Settings_AutoSave".Translate(), GameFont.Tiny, new Color(Cyan.r, Cyan.g, Cyan.b, 0.7f),
                    TextAnchor.MiddleLeft);
            }

            DrawText(new Rect(card.x + 12f, card.y + 68f, card.width - 24f, 20f),
                "TV_Settings_OpsNote".Translate(), GameFont.Tiny, TextMuted);
        }

        private static bool DrawTechButton(Rect rect, string label, Color accent)
        {
            bool hover = Mouse.IsOver(rect);
            Color fill = hover
                ? new Color(accent.r * 0.32f, accent.g * 0.32f, accent.b * 0.32f, 0.92f)
                : new Color(0.04f, 0.14f, 0.19f, 0.9f);
            Widgets.DrawBoxSolid(rect, fill);
            DrawRectOutline(rect, hover ? accent : CyanDim, hover ? 2f : 1f);
            DrawCornerBrackets(rect, accent, 8f, 2f);
            DrawText(rect, label, GameFont.Small, hover ? Color.white : new Color(0.82f, 0.96f, 1f, 1f),
                TextAnchor.MiddleCenter);
            return Widgets.ButtonInvisible(rect);
        }

        // ------------------------------------------------------------------
        // 绘制工具（与 Window_TVGearSlots 同一套视觉语言）
        // ------------------------------------------------------------------

        private static void DrawBackdrop(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, BgColor);

            Color grid = new Color(0.22f, 0.7f, 0.85f, 0.055f);
            for (float gx = rect.x + 24f; gx < rect.xMax - 16f; gx += 32f)
            {
                DrawLine(new Vector2(gx, rect.y + 88f), new Vector2(gx, rect.yMax - 44f), grid, 1f);
            }
            for (float gy = rect.y + 96f; gy < rect.yMax - 44f; gy += 32f)
            {
                DrawLine(new Vector2(rect.x + 24f, gy), new Vector2(rect.xMax - 24f, gy), grid, 1f);
            }

            float scanY = Mathf.Lerp(rect.y + 88f, rect.yMax - 44f,
                Mathf.Repeat(Time.realtimeSinceStartup * 0.09f, 1f));
            DrawLine(new Vector2(rect.x + 24f, scanY), new Vector2(rect.xMax - 24f, scanY),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.08f), 2f);

            DrawRectOutline(rect, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f), 2f);
            DrawCornerBrackets(rect, Cyan, 28f, 3f);
            DrawRectOutline(new Rect(rect.x + 6f, rect.y + 6f, rect.width - 12f, rect.height - 12f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.12f), 1f);
        }

        private static void DrawText(Rect rect, string text, GameFont font, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Color old = GUI.color;
            GUI.color = color;
            Widgets.Label(rect, text);
            GUI.color = old;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private static void DrawRing(Vector2 center, float radius, Color color)
        {
            float size = radius * 2f;
            DrawTex(new Rect(center.x - radius, center.y - radius, size, size), ringTex, color);
        }

        private static void DrawTex(Rect rect, Texture2D tex, Color color)
        {
            if (tex == null) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        private static void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length <= 0.01f) return;
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.color = color;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, length, width), Texture2D.whiteTexture);
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        private static void DrawRectOutline(Rect rect, Color color, float width)
        {
            DrawLine(new Vector2(rect.x, rect.y), new Vector2(rect.xMax, rect.y), color, width);
            DrawLine(new Vector2(rect.xMax, rect.y), new Vector2(rect.xMax, rect.yMax), color, width);
            DrawLine(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.x, rect.yMax), color, width);
            DrawLine(new Vector2(rect.x, rect.yMax), new Vector2(rect.x, rect.y), color, width);
        }

        private static void DrawCornerBrackets(Rect rect, Color color, float length, float width)
        {
            DrawLine(new Vector2(rect.x, rect.y + length), new Vector2(rect.x, rect.y), color, width);
            DrawLine(new Vector2(rect.x, rect.y), new Vector2(rect.x + length, rect.y), color, width);
            DrawLine(new Vector2(rect.xMax - length, rect.y), new Vector2(rect.xMax, rect.y), color, width);
            DrawLine(new Vector2(rect.xMax, rect.y), new Vector2(rect.xMax, rect.y + length), color, width);
            DrawLine(new Vector2(rect.xMax, rect.yMax - length), new Vector2(rect.xMax, rect.yMax), color, width);
            DrawLine(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax - length, rect.yMax), color, width);
            DrawLine(new Vector2(rect.x + length, rect.yMax), new Vector2(rect.x, rect.yMax), color, width);
            DrawLine(new Vector2(rect.x, rect.yMax), new Vector2(rect.x, rect.yMax - length), color, width);
        }

        private static void EnsureTextures()
        {
            if (glowTex != null && ringTex != null && fillTex != null) return;
            glowTex = BuildGlowTexture();
            ringTex = BuildRingTexture();
            fillTex = BuildFillTexture();
        }

        private static Texture2D BuildGlowTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    a *= a;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private static Texture2D BuildRingTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) / 0.075f);
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private static Texture2D BuildFillTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01((0.95f - r) * 24f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }
    }
}
