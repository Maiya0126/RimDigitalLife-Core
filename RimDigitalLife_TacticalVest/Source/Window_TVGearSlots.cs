using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 悬浮装备管理窗口：HUD 科技风环形槽位布局。
    /// 槽位按游戏内环绕小人的角度分布，中央显示当前穿戴的背心或包被。
    /// </summary>
    public class Window_TVGearSlots : Window
    {
        private const float WindowWidth = 880f;
        private const float WindowHeight = 620f;
        private const float NodeSize = 64f;

        private static readonly Color BgColor = new Color(0.027f, 0.063f, 0.102f, 0.97f);
        private static readonly Color PanelFill = new Color(0.035f, 0.11f, 0.16f, 0.78f);
        private static readonly Color Cyan = new Color(0.31f, 0.85f, 1f, 1f);
        private static readonly Color CyanDim = new Color(0.31f, 0.85f, 1f, 0.28f);
        private static readonly Color TextMuted = new Color(0.62f, 0.78f, 0.86f, 1f);
        private static readonly Color Orange = new Color(1f, 0.72f, 0.3f, 1f);
        private static readonly Color Red = new Color(1f, 0.38f, 0.32f, 1f);
        private static readonly Color Green = new Color(0.35f, 0.92f, 0.62f, 1f);
        private static readonly Color Gold = new Color(1f, 0.86f, 0.42f, 1f);

        private static Texture2D glowTex;
        private static Texture2D ringTex;
        private static Texture2D fillTex;

        private readonly Pawn pawn;
        private readonly HediffComp_GearSlots comp;
        private int selectedIndex;
        private int hoverIndex = -1;
        private bool draggingWindow;

        public Window_TVGearSlots(Pawn pawn, HediffComp_GearSlots comp)
        {
            this.pawn = pawn;
            this.comp = comp;
            if (comp != null)
            {
                comp.EnsureSlots();
                selectedIndex = FirstEquippedIndex(comp.slots);
            }
            doWindowBackground = false;
            doCloseX = false;
            doCloseButton = false;
            draggable = false;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new Vector2(WindowWidth, WindowHeight);

        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            if (pawn == null || pawn.Dead || pawn.health == null || pawn.health.hediffSet == null
                || comp == null || comp.parent == null || !pawn.health.hediffSet.hediffs.Contains(comp.parent))
            {
                Close();
                return;
            }
            comp.EnsureSlots();
            List<GearSlot> slots = comp.slots;
            if (slots == null || slots.Count == 0)
            {
                Close();
                return;
            }
            if (selectedIndex < 0 || selectedIndex >= slots.Count) selectedIndex = FirstEquippedIndex(slots);

            EnsureTextures();
            DrawBackdrop(inRect);
            Apparel provider = FindProvider();
            DrawHeader(inRect, slots, provider);

            Rect body = new Rect(inRect.x + 24f, inRect.y + 96f, inRect.width - 48f, inRect.height - 154f);
            Vector2 center = new Vector2(body.x + 266f, body.y + body.height * 0.5f);
            hoverIndex = -1;
            DrawRingAndCenter(center, body, slots, provider);
            Rect panel = new Rect(body.x + 542f, body.y, body.width - 542f, body.height);
            DrawInfoPanel(panel, slots);
            DrawFooter(inRect);
            HandleWindowDrag(inRect);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        private static int FirstEquippedIndex(List<GearSlot> slots)
        {
            if (slots == null) return 0;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && !slots[i].IsEmpty) return i;
            }
            return 0;
        }

        private Apparel FindProvider()
        {
            if (pawn == null || pawn.apparel == null) return null;
            List<Apparel> worn = pawn.apparel.WornApparel;
            if (worn == null) return null;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel apparel = worn[i];
                if (apparel != null && apparel.TryGetComp<ThingComp_GearVest>() != null) return apparel;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // 顶栏与底栏
        // ------------------------------------------------------------------

        private void DrawHeader(Rect inRect, List<GearSlot> slots, Apparel provider)
        {
            float x = inRect.x + 28f;
            float y = inRect.y + 16f;
            float t = Time.realtimeSinceStartup;

            Text.Font = GameFont.Tiny;
            GUI.color = Cyan;
            Widgets.Label(new Rect(x, y, 360f, 16f), "TV-OS // GEAR LINK");
            GUI.color = Color.white;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(x, y + 16f, 440f, 34f), "TV_Window_GearSlots_Title".Translate());
            Text.Font = GameFont.Small;
            GUI.color = TextMuted;
            string vestLabel = provider != null ? provider.def.LabelCap.ToString() : pawn.LabelShort;
            Widgets.Label(new Rect(x, y + 50f, 560f, 22f),
                "TV_Window_GearSlots_Subtitle".Translate(pawn.LabelShort, vestLabel, slots.Count.ToString()));
            GUI.color = Color.white;

            float blink = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 1.6f));
            Color statusColor = new Color(0.35f, 0.92f, 0.62f, blink);
            Rect dotRect = new Rect(inRect.xMax - 210f, y + 3f, 10f, 10f);
            DrawTex(dotRect, fillTex, statusColor);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.62f, 0.86f, 0.92f, 0.95f);
            Widgets.Label(new Rect(inRect.xMax - 192f, y - 2f, 140f, 18f), "SLOT LINK // ONLINE");
            GUI.color = Color.white;

            float lineY = inRect.y + 84f;
            DrawLine(new Vector2(inRect.x + 24f, lineY), new Vector2(inRect.xMax - 24f, lineY), CyanDim, 1f);
            float sweepX = inRect.x + 24f + Mathf.Repeat(t * 70f, inRect.width - 48f);
            float sweepEnd = Mathf.Min(sweepX + 90f, inRect.xMax - 24f);
            DrawLine(new Vector2(sweepX, lineY), new Vector2(sweepEnd, lineY), new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f), 2f);

            Rect close = new Rect(inRect.xMax - 46f, inRect.y + 14f, 28f, 28f);
            bool hover = Mouse.IsOver(close);
            Widgets.DrawBoxSolid(close, hover ? new Color(0.12f, 0.25f, 0.32f, 0.95f) : new Color(0.04f, 0.1f, 0.14f, 0.9f));
            DrawRectOutline(close, hover ? Cyan : CyanDim, 1f);
            Color xColor = hover ? Color.white : new Color(0.75f, 0.9f, 0.95f, 1f);
            float cx = close.center.x;
            float cy = close.center.y;
            DrawLine(new Vector2(cx - 5f, cy - 5f), new Vector2(cx + 5f, cy + 5f), xColor, 2f);
            DrawLine(new Vector2(cx + 5f, cy - 5f), new Vector2(cx - 5f, cy + 5f), xColor, 2f);
            TooltipHandler.TipRegion(close, new TipSignal("TV_Window_GearSlots_Close".Translate().ToString(), 73001));
            if (Widgets.ButtonInvisible(close)) Close();

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        private void DrawFooter(Rect inRect)
        {
            float y = inRect.yMax - 40f;
            Text.Font = GameFont.Tiny;
            GUI.color = TextMuted;
            Widgets.Label(new Rect(inRect.x + 28f, y, inRect.width - 300f, 24f), "TV_Window_GearSlots_Hint".Translate());
            GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.75f);
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(inRect.xMax - 260f, y, 232f, 24f), "TV_Window_GearSlots_DragHint".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>按住顶栏拖动窗口，避开右上角关闭按钮。</summary>
        private void HandleWindowDrag(Rect inRect)
        {
            Rect dragArea = new Rect(inRect.x, inRect.y, inRect.width, 86f);
            Rect closeArea = new Rect(inRect.xMax - 54f, inRect.y, 54f, 54f);
            Event evt = Event.current;
            if (evt == null) return;

            if (evt.type == EventType.MouseDown && evt.button == 0 && dragArea.Contains(evt.mousePosition) && !closeArea.Contains(evt.mousePosition))
            {
                draggingWindow = true;
                evt.Use();
            }
            if (draggingWindow)
            {
                if (evt.type == EventType.MouseDrag)
                {
                    windowRect.x += evt.delta.x;
                    windowRect.y += evt.delta.y;
                    float maxX = Mathf.Max(0f, Screen.width - 160f);
                    float maxY = Mathf.Max(0f, Screen.height - 80f);
                    windowRect.x = Mathf.Clamp(windowRect.x, 160f - windowRect.width, maxX);
                    windowRect.y = Mathf.Clamp(windowRect.y, 0f, maxY);
                    evt.Use();
                }
                else if (evt.type == EventType.MouseUp || evt.type == EventType.Ignore)
                {
                    draggingWindow = false;
                }
            }
        }

        // ------------------------------------------------------------------
        // 环形槽位与中央背心
        // ------------------------------------------------------------------

        private void DrawRingAndCenter(Vector2 center, Rect body, List<GearSlot> slots, Apparel provider)
        {
            int count = slots.Count;
            float radius = count <= 1 ? 122f : (count <= 4 ? 162f : 176f);
            float t = Time.realtimeSinceStartup;

            float orbitSize = (radius + 30f) * 2f;
            DrawTex(new Rect(center.x - orbitSize * 0.5f, center.y - orbitSize * 0.5f, orbitSize, orbitSize),
                ringTex, new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f));

            for (int i = 0; i < 48; i++)
            {
                float tickAngle = i * 7.5f + t * 8f;
                float rad = tickAngle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 a = center + dir * (radius + 20f);
                Vector2 b = center + dir * (radius + (i % 4 == 0 ? 27f : 24f));
                DrawLine(a, b, new Color(Cyan.r, Cyan.g, Cyan.b, i % 4 == 0 ? 0.3f : 0.14f), 1f);
            }

            // 槽位连线
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = SlotDirection(i, count);
                Vector2 nodeCenter = center + dir * radius;
                Color accent = LineColorFor(slots[i]);
                DrawLine(center + dir * 84f, nodeCenter - dir * 36f, new Color(accent.r, accent.g, accent.b, 0.24f), 1f);
            }

            DrawCenterBadge(center, provider);

            for (int i = 0; i < count; i++)
            {
                Vector2 dir = SlotDirection(i, count);
                Vector2 nodeCenter = center + dir * radius;
                Rect nodeRect = new Rect(nodeCenter.x - NodeSize * 0.5f, nodeCenter.y - NodeSize * 0.5f, NodeSize, NodeSize);
                bool hovered = Mouse.IsOver(nodeRect);
                bool selected = selectedIndex == i;
                if (hovered) hoverIndex = i;
                GearSlot slot = slots[i];
                DrawSlotNode(nodeRect, i, slot, hovered, selected);
                TooltipHandler.TipRegion(nodeRect, new TipSignal(BuildSlotTooltip(i, slot), 73100 + i));
                if (Widgets.ButtonInvisible(nodeRect))
                {
                    selectedIndex = i;
                    if (slot != null && slot.IsEmpty) comp.OpenEquipMenu(i);
                }
            }
        }

        private static Vector2 SlotDirection(int index, int count)
        {
            float angle = 360f / count * index - 90f;
            float rad = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
        }

        private void DrawCenterBadge(Vector2 center, Apparel provider)
        {
            float t = Time.realtimeSinceStartup;
            float pulse = 0.24f + 0.05f * Mathf.Sin(t * 2.2f);
            DrawTex(new Rect(center.x - 118f, center.y - 118f, 236f, 236f), glowTex,
                new Color(Cyan.r, Cyan.g, Cyan.b, pulse));

            DrawRing(center, 78f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
            DrawRing(center, 65f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f));

            for (int i = 0; i < 30; i++)
            {
                float angle = i * 12f + t * 14f;
                float rad = angle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 a = center + dir * 69f;
                Vector2 b = center + dir * (i % 5 == 0 ? 76f : 73f);
                DrawLine(a, b, new Color(Cyan.r, Cyan.g, Cyan.b, i % 5 == 0 ? 0.75f : 0.38f), 1.4f);
            }

            DrawTex(new Rect(center.x - 57f, center.y - 57f, 114f, 114f), fillTex, new Color(0.018f, 0.055f, 0.085f, 0.96f));

            Texture2D icon = provider != null ? provider.def.uiIcon : null;
            if (icon != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(center.x - 50f, center.y - 50f, 100f, 100f), icon, ScaleMode.ScaleToFit, true);
            }
            else if (TVIcons.Equip != null)
            {
                GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.7f);
                GUI.DrawTexture(new Rect(center.x - 34f, center.y - 34f, 68f, 68f), TVIcons.Equip, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }
        }

        private void DrawSlotNode(Rect nodeRect, int index, GearSlot slot, bool hovered, bool selected)
        {
            Hediff equipped = slot != null ? slot.EquipHediff : null;
            ThingDef itemDef = equipped != null ? TVGearRegistry.ItemFor(equipped.def) : null;
            Color accent = equipped != null ? CategoryColor(equipped.def) : Cyan;

            float scale = hovered ? 1.08f : (selected ? 1.04f : 1f);
            float grow = NodeSize * (scale - 1f) * 0.5f;
            Rect drawRect = new Rect(nodeRect.x - grow, nodeRect.y - grow, nodeRect.width + grow * 2f, nodeRect.height + grow * 2f);

            float glowAlpha = hovered ? 0.52f : (selected ? 0.38f : (equipped != null ? 0.2f : 0.08f));
            DrawTex(new Rect(drawRect.x - 16f, drawRect.y - 16f, drawRect.width + 32f, drawRect.height + 32f),
                glowTex, new Color(accent.r, accent.g, accent.b, glowAlpha));
            DrawTex(drawRect, fillTex, new Color(0.022f, 0.07f, 0.105f, 0.96f));
            DrawTex(drawRect, ringTex, new Color(accent.r, accent.g, accent.b,
                hovered ? 1f : (selected ? 0.88f : (equipped != null ? 0.7f : 0.42f))));
            if (hovered || selected)
            {
                DrawCornerBrackets(new Rect(nodeRect.x - 5f, nodeRect.y - 5f, nodeRect.width + 10f, nodeRect.height + 10f),
                    accent, 9f, 2f);
            }

            Rect iconRect = new Rect(drawRect.x + 14f, drawRect.y + 14f, drawRect.width - 28f, drawRect.height - 28f);
            if (itemDef != null && itemDef.uiIcon != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(iconRect, itemDef.uiIcon, ScaleMode.ScaleToFit, true);
            }
            else if (TVIcons.Equip != null)
            {
                GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, hovered ? 0.78f : 0.36f);
                GUI.DrawTexture(iconRect, TVIcons.Equip, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }

        }

        private Color LineColorFor(GearSlot slot)
        {
            Hediff equipped = slot != null ? slot.EquipHediff : null;
            return equipped != null ? CategoryColor(equipped.def) : Cyan;
        }

        // ------------------------------------------------------------------
        // 右侧详情面板
        // ------------------------------------------------------------------

        private void DrawInfoPanel(Rect panel, List<GearSlot> slots)
        {
            Widgets.DrawBoxSolid(panel, PanelFill);
            DrawRectOutline(panel, CyanDim, 1f);
            DrawCornerBrackets(panel, Cyan, 14f, 2f);

            int idx = hoverIndex >= 0 && hoverIndex < slots.Count ? hoverIndex : selectedIndex;
            if (idx < 0 || idx >= slots.Count) idx = 0;
            GearSlot slot = slots[idx];
            Hediff equipped = slot != null ? slot.EquipHediff : null;
            Color accent = equipped != null ? CategoryColor(equipped.def) : Cyan;
            ThingDef itemDef = equipped != null ? TVGearRegistry.ItemFor(equipped.def) : null;

            float x = panel.x + 16f;
            float w = panel.width - 32f;

            Widgets.DrawBoxSolid(new Rect(x, panel.y + 17f, 6f, 6f), Cyan);
            Text.Font = GameFont.Tiny;
            GUI.color = Cyan;
            Widgets.Label(new Rect(x + 12f, panel.y + 11f, w - 12f, 18f), "TV_Window_GearSlots_Detail".Translate());
            GUI.color = Color.white;
            DrawLine(new Vector2(x, panel.y + 34f), new Vector2(x + w, panel.y + 34f), CyanDim, 1f);

            Rect iconBg = new Rect(panel.center.x - 44f, panel.y + 48f, 88f, 88f);
            DrawTex(iconBg, fillTex, new Color(0.02f, 0.065f, 0.095f, 0.95f));
            DrawTex(iconBg, ringTex, new Color(accent.r, accent.g, accent.b, 0.78f));
            float iconSize = 62f;
            if (equipped != null && itemDef != null && itemDef.uiIcon != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(panel.center.x - iconSize * 0.5f, panel.y + 48f + (88f - iconSize) * 0.5f, iconSize, iconSize),
                    itemDef.uiIcon, ScaleMode.ScaleToFit, true);
            }
            else if (TVIcons.Equip != null)
            {
                GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f);
                GUI.DrawTexture(new Rect(panel.center.x - 27f, panel.y + 48f + 17f, 54f, 54f),
                    TVIcons.Equip, ScaleMode.ScaleToFit, true);
                GUI.color = Color.white;
            }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperCenter;
            string title;
            if (equipped != null)
            {
                string hex = HexFor(equipped.def);
                title = "<color=#" + hex + ">" + equipped.LabelCap + "</color>";
            }
            else
            {
                title = "TV_Window_GearSlots_Empty".Translate();
            }
            Rect titleRect = new Rect(x, panel.y + 144f, w, 44f);
            Widgets.Label(titleRect, title);
            float titleHeight = Mathf.Min(Text.CalcHeight(title, w), 44f);
            Text.Anchor = TextAnchor.UpperLeft;

            float descTop = panel.y + 144f + titleHeight + 6f;
            Text.Font = GameFont.Tiny;
            GUI.color = TextMuted;
            string desc = equipped != null ? equipped.def.description : "TV_Window_GearSlots_EmptyDesc".Translate().ToString();
            if (string.IsNullOrEmpty(desc)) desc = string.Empty;
            Widgets.Label(new Rect(x, descTop, w, 74f), desc);
            GUI.color = Color.white;

            Rect stats = new Rect(x, panel.y + 278f, w, 84f);
            Widgets.DrawBoxSolid(stats, new Color(0.02f, 0.07f, 0.1f, 0.62f));
            DrawRectOutline(stats, new Color(accent.r, accent.g, accent.b, 0.28f), 1f);
            if (equipped != null)
            {
                HediffComp_TVGearDeviceSync sync = HediffUtility.TryGetComp<HediffComp_TVGearDeviceSync>(equipped);
                Text.Font = GameFont.Tiny;
                if (sync != null)
                {
                    GUI.color = TextMuted;
                    Widgets.Label(new Rect(stats.x + 10f, stats.y + 8f, stats.width - 20f, 68f), sync.CompTipStringExtra ?? string.Empty);
                    GUI.color = Color.white;
                }
                else
                {
                    float cur = equipped.Severity;
                    float max = GearDurability.CeilingOf(equipped);
                    if (max <= 0f) max = 1f;
                    float ratio = Mathf.Clamp01(cur / max);
                    HediffComp_TVGearQuality qc = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(equipped);

                    GUI.color = TextMuted;
                    Widgets.Label(new Rect(stats.x + 10f, stats.y + 8f, stats.width - 20f, 18f),
                        "TV_Tip_Durability".Translate(cur.ToString("F0"), max.ToString("F0")));
                    Text.Anchor = TextAnchor.UpperRight;
                    Widgets.Label(new Rect(stats.x + stats.width - 64f, stats.y + 8f, 54f, 18f),
                        Mathf.RoundToInt(ratio * 100f) + "%");
                    Text.Anchor = TextAnchor.UpperLeft;
                    GUI.color = Color.white;

                    Rect bar = new Rect(stats.x + 10f, stats.y + 32f, stats.width - 20f, 12f);
                    Widgets.DrawBoxSolid(bar, new Color(0.12f, 0.18f, 0.22f, 0.85f));
                    Color barColor = ratio > 0.5f ? accent : (ratio > 0.25f ? Orange : Red);
                    Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * ratio, bar.height), barColor);
                    DrawRectOutline(bar, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f), 1f);

                    GUI.color = GearRepairUtility.IsBroken(equipped) ? Red : TextMuted;
                    string quality = qc != null ? qc.QualityLabel : null;
                    if (GearRepairUtility.IsBroken(equipped))
                    {
                        string broken = "TV_GearBrokenShort".Translate();
                        quality = string.IsNullOrEmpty(quality) ? broken : quality + "  " + broken;
                    }
                    if (!string.IsNullOrEmpty(quality))
                    {
                        Widgets.Label(new Rect(stats.x + 10f, stats.y + 54f, stats.width - 20f, 18f),
                            "TV_Window_GearSlots_Quality".Translate(quality));
                    }
                    GUI.color = Color.white;
                }
            }
            else
            {
                Text.Font = GameFont.Tiny;
                GUI.color = TextMuted;
                Widgets.Label(new Rect(stats.x + 10f, stats.y + 10f, stats.width - 20f, 18f),
                    "TV_Window_GearSlots_EquipTypes".Translate(AllowedCategoriesText()));
                Widgets.Label(new Rect(stats.x + 10f, stats.y + 36f, stats.width - 20f, 36f),
                    "TV_Window_GearSlots_EmptyHint".Translate());
                GUI.color = Color.white;
            }

            float rowGap = 5f;
            float rowW = (w - rowGap * 3f) / 4f;
            float rowY = panel.yMax - 94f;
            Rect repairButton = new Rect(x, rowY, rowW, 32f);
            bool canRepair = equipped != null && GearRepairUtility.IsRepairable(equipped);
            if (DrawTechButton(repairButton, "TV_Window_Repair".Translate(), canRepair ? Green : TextMuted))
            {
                TryRepairSelected(slot, equipped, canRepair);
            }
            TooltipHandler.TipRegion(repairButton, new TipSignal("TV_Window_RepairTip".Translate(), 88101));

            Apparel provider = FindProvider();
            Rect slotDisplayButton = new Rect(x + rowW + rowGap, rowY, rowW, 32f);
            bool slotVisible = slot == null || slot.showFloating;
            if (DrawTechButton(slotDisplayButton, slotVisible ? "TV_Window_HideSlot".Translate() : "TV_Window_ShowSlot".Translate(), Cyan))
            {
                if (slot != null)
                {
                    slot.showFloating = !slot.showFloating;
                    ThingComp_GearVest slotVest = provider != null ? provider.TryGetComp<ThingComp_GearVest>() : null;
                    if (slotVest != null) slotVest.SetSlotVisible(idx, slot.showFloating);
                }
            }
            TooltipHandler.TipRegion(slotDisplayButton, new TipSignal("TV_Window_SlotDisplayTip".Translate(), 88102));

            Rect presetButton = new Rect(x + (rowW + rowGap) * 2f, rowY, rowW, 32f);
            if (DrawTechButton(presetButton, "TV_Window_Presets".Translate(), Gold))
            {
                OpenPresetsMenu();
            }
            TooltipHandler.TipRegion(presetButton, new TipSignal("TV_Window_PresetsTip".Translate(), 88103));

            Rect displayButton = new Rect(x + (rowW + rowGap) * 3f, rowY, rowW, 32f);
            string displayLabel = provider == null || provider.TryGetComp<ThingComp_GearVest>().FloatingGearVisible
                ? "TV_Window_HideAll".Translate()
                : "TV_Window_ShowAll".Translate();
            if (DrawTechButton(displayButton, displayLabel, Cyan))
            {
                ThingComp_GearVest vest = provider != null ? provider.TryGetComp<ThingComp_GearVest>() : null;
                if (vest != null) vest.ToggleFloatingGear();
            }
            TooltipHandler.TipRegion(displayButton, new TipSignal("TV_Window_DisplayTip".Translate(), 88104));

            Rect button = new Rect(panel.x + 16f, panel.yMax - 52f, panel.width - 32f, 34f);
            string actionLabel = equipped == null ? "TV_Window_GearSlots_Equip".Translate() : "TV_Window_GearSlots_Unequip".Translate();
            if (DrawTechButton(button, actionLabel, accent))
            {
                if (equipped == null) comp.OpenEquipMenu(idx);
                else GearEquipUtility.Unequip(pawn, slot, true);
            }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        private void TryRepairSelected(GearSlot slot, Hediff equipped, bool canRepair)
        {
            if (equipped == null)
            {
                Messages.Message("TV_Window_RepairEmpty".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!canRepair)
            {
                Messages.Message("TV_Window_RepairNotNeeded".Translate(), MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (!GearRepairUtility.ConsumeKitFromPawn(pawn))
            {
                Messages.Message("TV_Window_RepairNoKit".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            GearRepairUtility.Repair(equipped, 1f);
            if (slot != null) slot.lowDurabilityWarned = false;
            Messages.Message("TV_Repair_SingleDone".Translate(GearRepairUtility.GearLabel(equipped)), MessageTypeDefOf.PositiveEvent, false);
        }

        private void OpenPresetsMenu()
        {
            GameComponent_TVGearPresets presets = GameComponent_TVGearPresets.Instance;
            if (presets == null) return;
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = 0; i < GameComponent_TVGearPresets.MaxPresets; i++)
            {
                int presetIndex = i;
                string name = "TV_Preset_Name".Translate(presetIndex + 1);
                GearPreset preset = presets.GetPreset(pawn, presetIndex);
                if (preset != null)
                {
                    options.Add(new FloatMenuOption("TV_Preset_Apply".Translate(name), delegate
                    {
                        presets.ApplyPreset(pawn, comp, presetIndex);
                    }));
                    options.Add(new FloatMenuOption("TV_Preset_Overwrite".Translate(name), delegate
                    {
                        presets.SaveCurrent(pawn, comp, presetIndex);
                    }));
                    options.Add(new FloatMenuOption("TV_Preset_Delete".Translate(name), delegate
                    {
                        presets.DeletePreset(pawn, presetIndex);
                    }));
                }
                else
                {
                    options.Add(new FloatMenuOption("TV_Preset_Save".Translate(name), delegate
                    {
                        presets.SaveCurrent(pawn, comp, presetIndex);
                    }));
                }
            }
            for (int i = 0; i < GameComponent_TVGearPresets.MaxGlobalPresets; i++)
            {
                int presetIndex = i;
                string name = "TV_GlobalPreset_Name".Translate(presetIndex + 1);
                GearPreset preset = presets.GetGlobalPreset(presetIndex);
                if (preset != null)
                {
                    options.Add(new FloatMenuOption("TV_Preset_Apply".Translate(name), delegate
                    {
                        presets.ApplyGlobalPreset(pawn, comp, presetIndex);
                    }));
                    options.Add(new FloatMenuOption("TV_Preset_Overwrite".Translate(name), delegate
                    {
                        presets.SaveGlobalPreset(pawn, comp, presetIndex);
                    }));
                    options.Add(new FloatMenuOption("TV_Preset_Delete".Translate(name), delegate
                    {
                        presets.DeleteGlobalPreset(presetIndex);
                    }));
                }
                else
                {
                    options.Add(new FloatMenuOption("TV_Preset_Save".Translate(name), delegate
                    {
                        presets.SaveGlobalPreset(pawn, comp, presetIndex);
                    }));
                }
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private string AllowedCategoriesText()
        {
            if (comp.allowedCategories == null || comp.allowedCategories.Count == 0)
                return "TV_Window_GearSlots_CategoriesAny".Translate().ToString();
            List<string> parts = new List<string>();
            for (int i = 0; i < comp.allowedCategories.Count; i++)
            {
                string cat = comp.allowedCategories[i];
                if (string.IsNullOrEmpty(cat)) continue;
                string key = "TV_Category_" + cat;
                string label = key.Translate().ToString();
                if (label == key) label = cat;
                parts.Add(label);
            }
            if (parts.Count == 0) return "TV_Window_GearSlots_CategoriesAny".Translate().ToString();
            return string.Join(", ", parts.ToArray());
        }

        private string BuildSlotTooltip(int index, GearSlot slot)
        {
            Hediff equipped = slot != null ? slot.EquipHediff : null;
            StringBuilder sb = new StringBuilder();
            if (equipped == null)
            {
                sb.Append("TV_Window_GearSlots_Empty".Translate());
                sb.AppendLine();
                sb.AppendLine();
                sb.Append("TV_Window_GearSlots_EmptyTip".Translate(AllowedCategoriesText()));
                return sb.ToString();
            }

            sb.Append("<color=#").Append(HexFor(equipped.def)).Append(">")
                .Append(equipped.LabelCap).Append("</color>");
            sb.AppendLine();
            sb.AppendLine();
            if (!string.IsNullOrEmpty(equipped.def.description))
            {
                sb.AppendLine(equipped.def.description);
            }
            HediffComp_TVGearDeviceSync sync = HediffUtility.TryGetComp<HediffComp_TVGearDeviceSync>(equipped);
            if (sync != null)
            {
                sb.Append(sync.CompTipStringExtra ?? string.Empty);
            }
            else
            {
                float max = GearDurability.CeilingOf(equipped);
                sb.Append("TV_Tip_Durability".Translate(equipped.Severity.ToString("F0"), max.ToString("F0")));
                HediffComp_TVGearQuality qc = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(equipped);
                if (qc != null && !string.IsNullOrEmpty(qc.QualityLabel))
                {
                    sb.Append("   ");
                    sb.Append("TV_Window_GearSlots_Quality".Translate(qc.QualityLabel));
                }
            }
            sb.AppendLine();
            sb.AppendLine();
            sb.Append("TV_Window_GearSlots_TipEquipped".Translate());
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // 绘制工具
        // ------------------------------------------------------------------

        private static void DrawBackdrop(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, BgColor);

            Color grid = new Color(0.22f, 0.7f, 0.85f, 0.055f);
            for (float gx = rect.x + 24f; gx < rect.xMax - 16f; gx += 32f)
            {
                DrawLine(new Vector2(gx, rect.y + 88f), new Vector2(gx, rect.yMax - 58f), grid, 1f);
            }
            for (float gy = rect.y + 96f; gy < rect.yMax - 58f; gy += 32f)
            {
                DrawLine(new Vector2(rect.x + 24f, gy), new Vector2(rect.xMax - 24f, gy), grid, 1f);
            }

            float scanY = Mathf.Lerp(rect.y + 88f, rect.yMax - 58f, Mathf.Repeat(Time.realtimeSinceStartup * 0.09f, 1f));
            DrawLine(new Vector2(rect.x + 24f, scanY), new Vector2(rect.xMax - 24f, scanY),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.08f), 2f);

            DrawRectOutline(rect, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f), 2f);
            DrawCornerBrackets(rect, Cyan, 28f, 3f);
            DrawRectOutline(new Rect(rect.x + 6f, rect.y + 6f, rect.width - 12f, rect.height - 12f),
                new Color(Cyan.r, Cyan.g, Cyan.b, 0.12f), 1f);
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
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = hover ? Color.white : new Color(0.82f, 0.96f, 1f, 1f);
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.ButtonInvisible(rect);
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

        private static Color CategoryColor(HediffDef def)
        {
            string hex = TVGearColors.HexFor(TVGearRegistry.CategoryOf(def));
            Color c;
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out c)) return c;
            return Cyan;
        }

        private static string HexFor(HediffDef def)
        {
            string hex = TVGearColors.HexFor(TVGearRegistry.CategoryOf(def));
            return string.IsNullOrEmpty(hex) ? "4FD9FF" : hex;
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
