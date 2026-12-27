using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖专属“存储”页：在原版存储筛选下方追加 XDrive 升级区（当前档位/下一档成本/升级按钮）与“按模组归档”开关。
    /// 筛选改动直接写入 settings.filter（XDriveThingFilter 包装层），与原版存储筛选体系完全同步。
    /// </summary>
    public class ITab_XDriveStorage : ITab_Storage
    {
        private const float BaseWinHeight = 480f;
        private static readonly Vector2 ExtraAreaSize = new Vector2(300f, 280f);

        private Vector2 extraScroll = Vector2.zero;
        private Vector2 modListScroll = Vector2.zero;
        private bool showModList;

        public override bool IsVisible => SelVault != null;

        private Building_DigitalVault SelVault => SelObject as Building_DigitalVault;

        public ITab_XDriveStorage()
        {
            labelKey = "TabStorage";
            tutorTag = "Storage";
            size = new Vector2(300f, BaseWinHeight + ExtraAreaSize.y);
        }

        public override void OnOpen()
        {
            base.OnOpen();
        }

        protected override void FillTab()
        {
            // 原版筛选区照常绘制（写入同一份 settings.filter，天然同步）
            base.FillTab();

            Building_DigitalVault vault = SelVault;
            if (vault == null)
            {
                return;
            }
            Comp_XDriveUpgrade comp = vault.VaultComp;
            if (comp == null)
            {
                return;
            }

            XDriveThingFilter xfilter = vault.settings?.filter as XDriveThingFilter;
            if (xfilter == null)
            {
                vault.InjectModFilter();
                xfilter = vault.settings?.filter as XDriveThingFilter;
            }
            bool modFilterOn = xfilter != null && xfilter.ModFilterActive;

            Rect viewport = new Rect(0f, BaseWinHeight, ExtraAreaSize.x, ExtraAreaSize.y).ContractedBy(10f);
            const float contentHeight = 520f;
            Rect content = new Rect(0f, 0f, viewport.width - 16f, contentHeight);

            Widgets.BeginScrollView(viewport, ref extraScroll, content);
            Listing_Standard list = new Listing_Standard();
            list.Begin(content);

            Text.Font = GameFont.Small;

            // 升级区
            list.Label("RDL_XDrive_UpgradeHeader".Translate(comp.TierLabel, comp.CurCapacity, vault.CurrentStoredCount));
            list.GapLine();

            if (comp.CanUpgrade)
            {
                int nextTier = comp.Tier + 1;
                int nextCap = comp.Props.tierCapacities[nextTier - 1];
                List<ThingDefCountClass> cost = comp.Props.upgradeCosts[comp.Tier - 1].items;
                string costText = cost == null ? string.Empty : string.Join(", ", cost.Select(c => $"{DefLabel(c?.thingDef)} x{c?.count ?? 0}").ToArray());
                list.Label("RDL_XDrive_NextTier".Translate(Comp_XDriveUpgrade.TierName(nextTier), nextCap));
                list.Label("RDL_XDrive_Cost".Translate(costText));

                bool canAfford = comp.CanAffordUpgrade(out List<ThingDefCountClass> missing, Find.CurrentMap);
                string btnLabel = canAfford ? "RDL_XDrive_UpgradeBtn".Translate() : "RDL_XDrive_CannotAfford".Translate();
                if (Widgets.ButtonText(list.GetRect(30f, 1f), btnLabel) && canAfford)
                {
                    comp.DoUpgrade();
                }
                if (!canAfford)
                {
                    GUI.color = Color.yellow;
                    list.Label("RDL_XDrive_Missing".Translate(string.Join(", ", missing.Select(m => $"{DefLabel(m?.thingDef)} x{m?.count ?? 0}").ToArray())));
                    GUI.color = Color.white;
                }
            }
            else
            {
                list.Label("RDL_XDrive_MaxTier".Translate());
            }

            list.Gap(8f);
            list.GapLine();

            // 按模组归档
            bool newModFilterOn = modFilterOn;
            list.CheckboxLabeled("RDL_XDrive_ModFilter".Translate(), ref newModFilterOn, "RDL_XDrive_ModFilterDesc".Translate());
            if (newModFilterOn != modFilterOn)
            {
                modFilterOn = newModFilterOn;
                if (xfilter != null)
                {
                    if (modFilterOn)
                    {
                        // 首次开启：默认全选
                        if (xfilter.allowedMods.Count == 0)
                        {
                            xfilter.SetAllowedMods(AllModNames());
                        }
                        showModList = true;
                    }
                    else
                    {
                        xfilter.SetAllowedMods(new List<string>());
                        showModList = false;
                    }
                }
            }

            if (modFilterOn)
            {
                Rect btnRect = list.GetRect(28f, 1f);
                if (Widgets.ButtonText(btnRect, (showModList ? "RDL_XDrive_HideModList" : "RDL_XDrive_ShowModList").Translate()))
                {
                    showModList = !showModList;
                }

                if (showModList && xfilter != null)
                {
                    List<string> allMods = AllModNames();
                    Rect scrollRect = list.GetRect(90f, 1f);
                    Widgets.BeginScrollView(scrollRect, ref modListScroll, new Rect(0f, 0f, scrollRect.width - 16f, allMods.Count * 26f));
                    Rect row = new Rect(0f, 0f, scrollRect.width - 16f, 26f);
                    List<string> current = new List<string>(xfilter.allowedMods);
                    foreach (string mod in allMods)
                    {
                        bool on = current.Contains(mod);
                        bool before = on;
                        Widgets.CheckboxLabeled(row, mod, ref on);
                        if (on != before)
                        {
                            if (on) current.Add(mod); else current.Remove(mod);
                            xfilter.SetAllowedMods(current);
                        }
                        row.y += 26f;
                    }
                    Widgets.EndScrollView();

                    Rect quickRect = list.GetRect(26f, 1f);
                    if (Widgets.ButtonText(new Rect(quickRect.x, quickRect.y, quickRect.width / 2f - 4f, quickRect.height), "RDL_XDrive_SelectAll".Translate()))
                    {
                        xfilter.SetAllowedMods(allMods);
                    }
                    if (Widgets.ButtonText(new Rect(quickRect.x + quickRect.width / 2f + 4f, quickRect.y, quickRect.width / 2f - 4f, quickRect.height), "RDL_XDrive_SelectNone".Translate()))
                    {
                        xfilter.SetAllowedMods(new List<string>());
                    }
                }
            }

            list.End();
            Widgets.EndScrollView();
        }

        private static string DefLabel(ThingDef def)
        {
            return def != null ? def.label : "?";
        }

        private static List<string> AllModNames()
        {
            return LoadedModManager.RunningMods.Select(p => p.Name).OrderBy(n => n).ToList();
        }
    }
}
