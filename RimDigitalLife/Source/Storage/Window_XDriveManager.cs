using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖/微窖专用管理窗口：原版分类勾选筛选 + 按模组筛选（带顶部搜索）+ 扩容，一处完成。
    /// 原版筛选树直接使用 XDriveThingFilter（实际保存“原版勾选 ∩ 模组白名单”），
    /// 因此不属于所选模组的项目会自动显示为未勾选，而用户原本的武器/食物等分类勾选仍保留在 baseSelected 中。
    /// </summary>
    public class Window_XDriveManager : Window
    {
        private readonly Building_DigitalVault vault;
        private readonly ThingFilterUI.UIState filterState = new ThingFilterUI.UIState();
        private string modSearch = "";
        private Vector2 modScroll = Vector2.zero;
        private bool showOverview;

        public override Vector2 InitialSize => new Vector2(920f, 860f);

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
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_NextTier".Translate(comp.TierName(nextTier), nextCap));
                    y += 26f;
                    List<ThingDefCountClass> cost = comp.Props.upgradeCosts[comp.Tier - 1].items;
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_Cost".Translate(JoinCosts(cost)));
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
                        Color old = GUI.color;
                        GUI.color = Color.yellow;
                        Widgets.Label(new Rect(rect.x + 148f, y + 3f, rect.width - 148f, 26f), "RDL_XDrive_Missing".Translate(JoinCosts(missing)));
                        GUI.color = old;
                    }
                    y += 36f;
                    string unlockText = UnlockText(comp, comp.Tier + 1);
                    if (!string.IsNullOrEmpty(unlockText))
                    {
                        Color oldUnlock = GUI.color;
                        GUI.color = new Color(0.6f, 0.95f, 0.75f);
                        Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_NextUnlock".Translate(unlockText));
                        GUI.color = oldUnlock;
                        y += 24f;
                    }
                }
                else
                {
                    Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_MaxTier".Translate());
                    y += 30f;
                }
                Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_CurrentFeatures".Translate(FeatureText(comp, comp.Tier, "RDL_XDrive_ListSeparator".Translate())));
                y += 26f;
                if (Widgets.ButtonText(new Rect(rect.x, y, 160f, 28f), showOverview ? "RDL_XDrive_OverviewHide".Translate() : "RDL_XDrive_OverviewShow".Translate()))
                {
                    showOverview = !showOverview;
                }
                y += 34f;
                // 六阶总览默认收起，展开时挤占下方模组列表高度
                if (showOverview)
                {
                    y = DrawTierOverview(rect, y, comp);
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

        private static string JoinCosts(List<ThingDefCountClass> items)
        {
            if (items == null || items.Count == 0) return "";
            string sep = "RDL_XDrive_ListSeparator".Translate();
            return string.Join(sep, items.Where(c => c != null).Select(c => (c.thingDef != null ? c.thingDef.label : "?") + " x" + c.count).ToArray());
        }

        private static List<string> FeatureList(Comp_XDriveUpgrade comp, int tier)
        {
            List<string> list = new List<string>
            {
                "RDL_XDrive_FeatureBasic".Translate(),
                "RDL_XDrive_FeatureGlow".Translate()
            };
            if (tier >= 3) list.Add("RDL_XDrive_FeatureRefrigerated".Translate(comp.Props.refrigerationPower.ToString("F0")));
            if (tier >= 5) list.Add("RDL_XDrive_FeaturePreserve".Translate());
            if (tier >= 6) list.Add("RDL_XDrive_FeatureMax".Translate());
            return list;
        }

        private static string FeatureText(Comp_XDriveUpgrade comp, int tier, string sep)
        {
            return string.Join(sep, FeatureList(comp, tier).ToArray());
        }

        /// <summary>下一阶相对本阶新增的功能，如冷藏上线、保鲜强化；仅容量提升时返回空串。</summary>
        private static string UnlockText(Comp_XDriveUpgrade comp, int nextTier)
        {
            List<string> current = FeatureList(comp, nextTier - 1);
            List<string> next = FeatureList(comp, nextTier);
            return string.Join("RDL_XDrive_ListSeparator".Translate(), next.Where(f => !current.Contains(f)).ToArray());
        }

        /// <summary>六阶总览表：阶位、容量、材料、功能，当前阶高亮。返回绘制结束后的 y。</summary>
        private float DrawTierOverview(Rect rect, float y, Comp_XDriveUpgrade comp)
        {
            List<int> caps = comp.Props.tierCapacities;
            if (caps == null || caps.Count == 0) return y;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RDL_XDrive_OverviewTitle".Translate());
            y += 26f;

            const float colTierW = 100f;
            const float colCapW = 64f;
            const float colMatW = 268f;
            float colFeatW = Mathf.Max(60f, rect.width - colTierW - colCapW - colMatW - 12f);
            float xTier = rect.x;
            float xCap = xTier + colTierW + 4f;
            float xMat = xCap + colCapW + 4f;
            float xFeat = xMat + colMatW + 4f;

            Widgets.Label(new Rect(xTier, y, colTierW, 22f), "RDL_XDrive_ColTier".Translate());
            Widgets.Label(new Rect(xCap, y, colCapW, 22f), "RDL_XDrive_ColCapacity".Translate());
            Widgets.Label(new Rect(xMat, y, colMatW, 22f), "RDL_XDrive_ColMaterials".Translate());
            Widgets.Label(new Rect(xFeat, y, colFeatW, 22f), "RDL_XDrive_ColFeatures".Translate());
            y += 22f;
            Widgets.DrawLineHorizontal(rect.x, y, rect.width);
            y += 4f;

            string sep = "RDL_XDrive_ListSeparator".Translate();
            for (int t = 1; t <= caps.Count; t++)
            {
                string tierName = comp.TierName(t);
                string capText = "RDL_XDrive_TableCapacity".Translate(caps[t - 1]);
                string matText;
                if (t == 1)
                {
                    matText = "RDL_XDrive_BuildCost".Translate(JoinCosts(comp.parent.def.costList));
                }
                else
                {
                    List<ThingDefCountClass> items = comp.Props.upgradeCosts != null && t - 2 >= 0 && t - 2 < comp.Props.upgradeCosts.Count
                        ? comp.Props.upgradeCosts[t - 2].items
                        : null;
                    matText = JoinCosts(items);
                }
                string featText = FeatureText(comp, t, sep);
                float rowH = Mathf.Max(24f, Mathf.Max(
                    Mathf.Max(Text.CalcHeight(tierName, colTierW), Text.CalcHeight(capText, colCapW)),
                    Mathf.Max(Text.CalcHeight(matText, colMatW), Text.CalcHeight(featText, colFeatW))
                ));
                bool current = t == comp.Tier;
                if (current)
                {
                    Widgets.DrawBoxSolid(new Rect(rect.x - 2f, y - 1f, rect.width + 4f, rowH + 2f), new Color(1f, 1f, 1f, 0.08f));
                }
                Color old = GUI.color;
                if (current) GUI.color = new Color(1f, 0.88f, 0.45f);
                Widgets.Label(new Rect(xTier, y, colTierW, rowH), tierName);
                Widgets.Label(new Rect(xCap, y, colCapW, rowH), capText);
                Widgets.Label(new Rect(xMat, y, colMatW, rowH), matText);
                Widgets.Label(new Rect(xFeat, y, colFeatW, rowH), featText);
                GUI.color = old;
                y += rowH + 2f;
            }
            return y;
        }
    }
}
