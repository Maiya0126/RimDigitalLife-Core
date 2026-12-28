using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖专用管理窗口：原版分类勾选筛选 + 按模组筛选（带顶部搜索）+ 扩容，一处完成。
    /// 原版筛选树直接使用 XDriveThingFilter（实际保存“原版勾选 ∩ 模组白名单”），
    /// 因此不属于所选模组的项目会自动显示为未勾选，而用户原本的武器/食物等分类勾选仍保留在 baseSelected 中。
    /// </summary>
    public class Window_XDriveManager : Window
    {
        private readonly Building_DigitalVault vault;
        private readonly ThingFilterUI.UIState filterState = new ThingFilterUI.UIState();
        private string modSearch = "";
        private Vector2 modScroll = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(920f, 720f);

        public Window_XDriveManager(Building_DigitalVault vault)
        {
            this.vault = vault;
            doCloseX = true;
            doCloseButton = true;
            closeOnCancel = true;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (vault == null || !vault.Spawned)
            {
                Close();
                return;
            }
            // 底部给关闭按钮留出空间，避免按钮行被 closeX/closeButton 压住。
            float contentHeight = inRect.height - 52f;
            Rect contentRect = new Rect(0f, 0f, inRect.width, contentHeight);
            Text.Font = GameFont.Medium;
            Comp_XDriveUpgrade vaultComp = vault.VaultComp;
            Widgets.Label(new Rect(0f, 0f, contentRect.width, 34f), "RDL_XDrive_UpgradeHeader".Translate(vaultComp?.TierLabel ?? "", vaultComp != null ? vaultComp.CurCapacity : 0, vault.CurrentStoredCount));
            Text.Font = GameFont.Small;

            Rect leftRect = new Rect(0f, 42f, 300f, contentRect.height - 42f);
            Rect rightRect = new Rect(316f, 42f, Mathf.Max(100f, contentRect.width - 316f), contentRect.height - 42f);
            DrawFilterPanel(leftRect);
            DrawRightPanel(rightRect);
        }

        private void DrawFilterPanel(Rect rect)
        {
            if (vault.settings == null) return;
            if (!(vault.settings.filter is XDriveThingFilter))
            {
                vault.InjectModFilter();
            }
            XDriveThingFilter xfilter = vault.settings.filter as XDriveThingFilter;
            if (xfilter == null) return;
            float y = rect.y;
            Rect priRect = new Rect(rect.x, y, 190f, 28f);
            if (Widgets.ButtonText(priRect, "Priority".Translate() + ": " + vault.settings.Priority.Label().CapitalizeFirst()))
            {
                List<FloatMenuOption> list = new List<FloatMenuOption>();
                foreach (StoragePriority value in Enum.GetValues(typeof(StoragePriority)))
                {
                    if (value == StoragePriority.Unstored) continue;
                    StoragePriority localPr = value;
                    list.Add(new FloatMenuOption(localPr.Label().CapitalizeFirst(), delegate
                    {
                        vault.settings.Priority = localPr;
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(list));
            }
            y += 34f;
            ThingFilter parentFilter = vault.GetParentStoreSettings()?.filter;
            Rect filterRect = new Rect(rect.x, y, rect.width, rect.yMax - y);
            ThingFilterUI.DoThingFilterConfigWindow(filterRect, filterState, xfilter, parentFilter, 8, null, null);
            xfilter.AfterUIFrame();
        }

        private void DrawRightPanel(Rect rect)
        {
            float y = rect.y;
            Comp_XDriveUpgrade comp = vault.VaultComp;
            if (comp != null)
            {
                if (comp.CanUpgrade)
                {
                    int nextTier = comp.Tier + 1;
                    int nextCap = comp.Props.tierCapacities[nextTier - 1];
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_NextTier".Translate(Comp_XDriveUpgrade.TierName(nextTier), nextCap));
                    y += 26f;
                    List<ThingDefCountClass> cost = comp.Props.upgradeCosts[comp.Tier - 1].items;
                    string costText = cost == null ? "" : string.Join(", ", cost.Where(c => c != null).Select(c => (c.thingDef != null ? c.thingDef.label : "?") + " x" + c.count).ToArray());
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_Cost".Translate(costText));
                    y += 28f;
                    bool canAfford = comp.CanAffordUpgrade(out List<ThingDefCountClass> missing, vault.Map);
                    if (Widgets.ButtonText(new Rect(rect.x, y, 140f, 30f), canAfford ? "RDL_XDrive_UpgradeBtn".Translate() : "RDL_XDrive_CannotAfford".Translate()))
                    {
                        if (canAfford)
                        {
                            comp.DoUpgrade();
                        }
                        else
                        {
                            Messages.Message("RDL_XDrive_CannotAfford".Translate(), MessageTypeDefOf.RejectInput, false);
                        }
                    }
                    if (!canAfford && missing != null && missing.Count > 0)
                    {
                        string miss = string.Join(", ", missing.Where(m => m != null).Select(m => (m.thingDef != null ? m.thingDef.label : "?") + " x" + m.count).ToArray());
                        Color old = GUI.color;
                        GUI.color = Color.yellow;
                        Widgets.Label(new Rect(rect.x + 148f, y + 3f, rect.width - 148f, 26f), "RDL_XDrive_Missing".Translate(miss));
                        GUI.color = old;
                    }
                    y += 40f;
                }
                else
                {
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_MaxTier".Translate());
                    y += 30f;
                }
            }
            Widgets.DrawLineHorizontal(rect.x, y, rect.width);
            y += 10f;

            if (vault.settings == null) return;
            if (!(vault.settings.filter is XDriveThingFilter)) vault.InjectModFilter();
            XDriveThingFilter xfilter = vault.settings.filter as XDriveThingFilter;
            if (xfilter == null) return;

            bool modOn = xfilter.ModFilterActive;
            bool newModOn = modOn;
            Widgets.CheckboxLabeled(new Rect(rect.x, y, 260f, 24f), "RDL_XDrive_ModFilter".Translate(), ref newModOn);
            if (newModOn != modOn)
            {
                xfilter.SetModFilterEnabled(newModOn);
            }
            y += 28f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 34f), "RDL_XDrive_ModFilterDesc".Translate());
            y += 40f;

            Widgets.Label(new Rect(rect.x, y, 60f, 26f), "RDL_XDrive_SearchMod".Translate());
            modSearch = Widgets.TextField(new Rect(rect.x + 62f, y, rect.width - 62f, 26f), modSearch ?? "");
            y += 32f;

            List<string> allMods = XDriveThingFilter.AllModNames();
            List<string> shown = string.IsNullOrEmpty(modSearch)
                ? allMods
                : allMods.Where(n => n.IndexOf(modSearch, StringComparison.OrdinalIgnoreCase) >= 0).ToList();

            Rect buttonsRect = new Rect(rect.x, rect.yMax - 32f, rect.width, 30f);
            if (Widgets.ButtonText(new Rect(buttonsRect.x, buttonsRect.y, 120f, 30f), "RDL_XDrive_SelectAll".Translate()))
            {
                xfilter.SetAllowedMods(allMods);
            }
            if (Widgets.ButtonText(new Rect(buttonsRect.x + 128f, buttonsRect.y, 120f, 30f), "RDL_XDrive_SelectNone".Translate()))
            {
                xfilter.SetAllowedMods(new List<string>());
            }
            if (xfilter.ModFilterActive && xfilter.allowedMods.Count == 0)
            {
                Color old = GUI.color;
                GUI.color = Color.yellow;
                Widgets.Label(new Rect(buttonsRect.x + 260f, buttonsRect.y + 3f, buttonsRect.width - 260f, 26f), "RDL_XDrive_ModNoneHint".Translate());
                GUI.color = old;
            }

            float listH = buttonsRect.y - y - 6f;
            if (listH < 40f) return;
            int rowH = 26;
            Rect viewRect = new Rect(0f, 0f, rect.width - 20f, Mathf.Max(listH, shown.Count * rowH + 4f));
            Widgets.BeginScrollView(new Rect(rect.x, y, rect.width, listH), ref modScroll, viewRect);
            HashSet<string> selected = new HashSet<string>(xfilter.allowedMods);
            bool changed = false;
            for (int i = 0; i < shown.Count; i++)
            {
                string mod = shown[i];
                Rect row = new Rect(0f, i * rowH, viewRect.width, rowH);
                bool on = selected.Contains(mod);
                bool newOn = on;
                Widgets.CheckboxLabeled(row, mod, ref newOn);
                if (newOn != on)
                {
                    if (newOn) selected.Add(mod); else selected.Remove(mod);
                    changed = true;
                }
            }
            Widgets.EndScrollView();
            if (changed)
            {
                xfilter.SetAllowedMods(selected.ToList());
            }
        }
    }
}
