using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>悬浮装备管理窗口：单入口查看各槽位装备，并执行装备与卸下。</summary>
    public class Window_TVGearSlots : Window
    {
        private const float RowHeight = 52f;
        private const float RowGap = 4f;

        private readonly Pawn pawn;
        private readonly HediffComp_GearSlots comp;
        private readonly int slotCount;
        private Vector2 scrollPosition;

        public Window_TVGearSlots(Pawn pawn, HediffComp_GearSlots comp)
        {
            this.pawn = pawn;
            this.comp = comp;
            if (comp != null)
            {
                comp.EnsureSlots();
                slotCount = comp.slots != null ? comp.slots.Count : comp.SlotCount;
            }
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize
        {
            get
            {
                float height = 170f + slotCount * (RowHeight + RowGap) + 72f;
                return new Vector2(580f, Mathf.Clamp(height, 320f, 720f));
            }
        }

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
            if (slots == null)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "TV_Window_GearSlots_Title".Translate());
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, inRect.y + 34f, inRect.width, 24f),
                "TV_Window_GearSlots_Subtitle".Translate(pawn.LabelShort, slots.Count.ToString()));

            float top = inRect.y + 62f;
            Widgets.DrawLineHorizontal(inRect.x, top, inRect.width);
            top += 8f;

            const float FooterHeight = 62f;
            Rect listOuter = new Rect(inRect.x, top, inRect.width, Mathf.Max(60f, inRect.yMax - top - FooterHeight));
            float viewHeight = slots.Count * (RowHeight + RowGap);
            Rect viewRect = new Rect(listOuter.x, listOuter.y, listOuter.width - 18f, Mathf.Max(viewHeight, listOuter.height));

            Widgets.BeginScrollView(listOuter, ref scrollPosition, viewRect);
            float y = viewRect.y;
            for (int i = 0; i < slots.Count; i++)
            {
                Rect row = new Rect(viewRect.x, y, viewRect.width, RowHeight);
                DrawSlotRow(row, i, slots[i]);
                y += RowHeight + RowGap;
            }
            Widgets.EndScrollView();

            float footerY = inRect.yMax - FooterHeight + 6f;
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.78f, 0.78f, 0.78f);
            Widgets.Label(new Rect(inRect.x, footerY, inRect.width - 112f, 42f), "TV_Window_GearSlots_Hint".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            Rect closeRect = new Rect(inRect.xMax - 104f, inRect.yMax - 34f, 104f, 32f);
            if (Widgets.ButtonText(closeRect, "TV_Window_GearSlots_Close".Translate())) Close();
        }

        private void DrawSlotRow(Rect row, int index, GearSlot slot)
        {
            Widgets.DrawBoxSolid(row, new Color(0.15f, 0.16f, 0.18f, 0.45f));
            Hediff equipped = slot != null ? slot.EquipHediff : null;
            ThingDef itemDef = equipped != null ? TVGearRegistry.ItemFor(equipped.def) : null;

            Rect iconRect = new Rect(row.x + 8f, row.y + 8f, 36f, 36f);
            Texture2D icon = itemDef != null ? itemDef.uiIcon : null;
            if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            else Widgets.DrawBoxSolid(iconRect, new Color(0.25f, 0.28f, 0.32f, 0.6f));

            float textX = row.x + 52f;
            const float ButtonWidth = 88f;
            float textWidth = row.width - 52f - ButtonWidth - 24f;
            string slotText = "TV_Window_GearSlots_Slot".Translate((index + 1).ToString());

            if (equipped == null)
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(textX, row.y + 6f, textWidth, 22f),
                    slotText + "  " + "TV_Window_GearSlots_Empty".Translate());
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.72f, 0.72f, 0.72f);
                Widgets.Label(new Rect(textX, row.y + 28f, textWidth, 18f), "TV_Window_GearSlots_EmptyHint".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }
            else
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                string gearLabel = equipped.LabelCap.ToString();
                string hex = TVGearColors.HexFor(TVGearRegistry.CategoryOf(equipped.def));
                if (hex != null) gearLabel = "<color=#" + hex + ">" + gearLabel + "</color>";
                Widgets.Label(new Rect(textX, row.y + 6f, textWidth, 22f), slotText + "  " + gearLabel);
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.78f, 0.78f, 0.78f);
                string detail = BuildDetail(equipped);
                if (!string.IsNullOrEmpty(detail)) Widgets.Label(new Rect(textX, row.y + 28f, textWidth, 18f), detail);
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
            }

            Rect btnRect = new Rect(row.xMax - ButtonWidth - 10f, row.y + (row.height - 30f) * 0.5f, ButtonWidth, 30f);
            string btnLabel = equipped == null
                ? "TV_Window_GearSlots_Equip".Translate()
                : "TV_Window_GearSlots_Unequip".Translate();
            if (Widgets.ButtonText(btnRect, btnLabel))
            {
                if (equipped == null) comp.OpenEquipMenu(index);
                else GearEquipUtility.Unequip(pawn, slot, true);
            }
        }

        private static string BuildDetail(Hediff equipped)
        {
            HediffComp_TVGearQuality qc = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(equipped);
            if (qc == null) return null;
            string text = "TV_Tip_Durability".Translate(equipped.Severity.ToString("F0"), qc.Ceiling.ToString("F0"));
            string quality = qc.QualityLabel;
            if (!string.IsNullOrEmpty(quality)) text += "   " + "TV_Window_GearSlots_Quality".Translate(quality);
            return text;
        }
    }
}
