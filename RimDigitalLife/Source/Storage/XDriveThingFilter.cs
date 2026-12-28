using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖专属过滤器：保留原版 ThingFilter 的勾选树，再叠加“按模组白名单”限制。
    /// 实际 allowedDefs 始终保存“原版勾选 ∩ 模组白名单”，因此原版树里不属于所选模组的项会自动显示为未勾选；
    /// baseSelected 单独记住用户原本的原版勾选，切换/关闭模组限制时恢复，不会破坏原有分类勾选。
    /// </summary>
    public class XDriveThingFilter : ThingFilter
    {
        public List<string> allowedMods = new List<string>();
        public bool modFilterEnabled;
        public StorageSettings owner;

        private List<ThingDef> baseSelected = new List<ThingDef>();
        [Unsaved(false)] private List<ThingDef> lastEffective;

        public bool ModFilterActive => modFilterEnabled;

        public bool NeedsApplyOnSpawn => ModFilterActive && AllowedThingDefs.Any(d => !ModAllows(d));

        public XDriveThingFilter()
        {
        }

        public XDriveThingFilter(Action settingsChangedCallback) : base(settingsChangedCallback)
        {
        }

        private static List<string> cachedModNames;

        public static List<string> AllModNames()
        {
            if (cachedModNames != null)
            {
                return cachedModNames;
            }
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModContentPack pack in LoadedModManager.RunningMods)
            {
                if (pack != null && !string.IsNullOrEmpty(pack.Name))
                {
                    names.Add(pack.Name);
                }
            }
            // 只列出游戏里真的有物品的模组包，并兼容 modContentPack 为空的 Def。
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                string name = PackNameFor(def);
                if (!string.IsNullOrEmpty(name))
                {
                    names.Add(name);
                }
            }
            cachedModNames = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            return cachedModNames;
        }

        public void InitBaseFromCurrent(ThingFilter source = null)
        {
            IEnumerable<ThingDef> src = source != null ? source.AllowedThingDefs : AllowedThingDefs;
            baseSelected = src.Where(d => d != null).Distinct().ToList();
            lastEffective = AllowedThingDefs.ToList();
        }

        public override bool Allows(Thing t)
        {
            Thing inner = t?.GetInnerIfMinified();
            if (inner != null && !ModAllows(inner.def))
            {
                return false;
            }
            return base.Allows(t);
        }

        public bool ModAllows(ThingDef def)
        {
            if (!ModFilterActive)
            {
                return true;
            }
            if (def == null)
            {
                return false;
            }
            return allowedMods.Contains(PackNameFor(def));
        }

        public static string PackNameFor(ThingDef def)
        {
            ModContentPack pack = def?.modContentPack;
            if (pack != null && !string.IsNullOrEmpty(pack.Name))
            {
                return pack.Name;
            }
            return "RDL_XDrive_CoreGame".Translate().Resolve();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref allowedMods, "xdriveAllowedMods", LookMode.Value);
            Scribe_Values.Look(ref modFilterEnabled, "xdriveModFilterEnabled", false);
            Scribe_Collections.Look(ref baseSelected, "xdriveBaseSelected", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (allowedMods == null)
                {
                    allowedMods = new List<string>();
                }
                if (baseSelected == null)
                {
                    baseSelected = new List<ThingDef>();
                }
                // 兼容旧存档：旧版只有 allowedMods，勾过模组即视为已启用模组过滤。
                if (allowedMods.Count > 0 && !modFilterEnabled)
                {
                    modFilterEnabled = true;
                }
                if (baseSelected.Count == 0 && AllowedThingDefs.Any())
                {
                    baseSelected = AllowedThingDefs.ToList();
                }
                lastEffective = AllowedThingDefs.ToList();
            }
        }

        public void SetModFilterEnabled(bool enabled)
        {
            CaptureUiChanges();
            if (enabled && allowedMods.Count == 0)
            {
                allowedMods = AllModNames();
            }
            modFilterEnabled = enabled;
            ApplyModFilter();
        }

        public void SetAllowedMods(List<string> mods)
        {
            CaptureUiChanges();
            allowedMods = mods != null ? mods.Where(m => !string.IsNullOrEmpty(m)).Distinct().ToList() : new List<string>();
            ApplyModFilter();
        }

        /// <summary>把原版筛选树的最新点击合入 baseSelected，并立即叉掉白名单外的项。</summary>
        public void AfterUIFrame()
        {
            CaptureUiChanges();
            if (!ModFilterActive)
            {
                lastEffective = AllowedThingDefs.ToList();
                return;
            }
            List<ThingDef> illegal = AllowedThingDefs.Where(d => !ModAllows(d)).ToList();
            if (illegal.Count > 0)
            {
                foreach (ThingDef d in illegal)
                {
                    SetAllow(d, false);
                }
            }
            lastEffective = AllowedThingDefs.ToList();
        }

        private void CaptureUiChanges()
        {
            List<ThingDef> current = AllowedThingDefs.ToList();
            if (lastEffective == null)
            {
                lastEffective = current;
                return;
            }
            HashSet<ThingDef> currentSet = new HashSet<ThingDef>(current);
            HashSet<ThingDef> lastSet = new HashSet<ThingDef>(lastEffective);
            HashSet<ThingDef> baseSet = new HashSet<ThingDef>(baseSelected);
            foreach (ThingDef d in currentSet)
            {
                if (!lastSet.Contains(d) && ModAllows(d))
                {
                    baseSet.Add(d);
                }
            }
            foreach (ThingDef d in lastSet)
            {
                if (!currentSet.Contains(d))
                {
                    baseSet.Remove(d);
                }
            }
            baseSelected = baseSet.ToList();
            lastEffective = current;
        }

        public void ApplyModFilter()
        {
            List<ThingDef> target = baseSelected.Where(d => d != null && ModAllows(d)).Distinct().ToList();
            // 在临时过滤器中批量组装，最后复制回来，只触发一次存储设置变更通知，避免成百上千次重算搬运列表。
            ThingFilter temp = new ThingFilter();
            temp.CopyAllowancesFrom(this);
            temp.SetDisallowAll();
            foreach (ThingDef d in target)
            {
                temp.SetAllow(d, true);
            }
            CopyAllowancesFrom(temp);
            DisplayRootCategory = null;
            lastEffective = AllowedThingDefs.ToList();
        }
    }
}
