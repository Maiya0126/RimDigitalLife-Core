using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    public class CompProperties_XDriveUpgrade : CompProperties
    {
        /// <summary>中文产品名翻译键（云窖/微窖）</summary>
        public string productNameKey = "RDL_XDrive_Product";

        /// <summary>英文产品名（XDrive Vault / XDrive Mini Vault）</summary>
        public string productNameEnglish = "XDrive Vault";

        /// <summary>自发电功率（W），每tick涓流充入内置电池</summary>
        public float selfChargeWatts = 5f;

        /// <summary>冷藏功率（W），3档起生效</summary>
        public float refrigerationPower = 200f;

        /// <summary>六档容量（组）</summary>
        public List<int> tierCapacities = new List<int> { 30, 70, 110, 170, 230, 300 };

        /// <summary>升级成本：upgradeCosts[i] = 升到第 i+2 档的成本（共 tierCapacities.Count-1 项）</summary>
        public List<XDriveCostSet> upgradeCosts = new List<XDriveCostSet>();

        public CompProperties_XDriveUpgrade()
        {
            compClass = typeof(Comp_XDriveUpgrade);
        }
    }

    /// <summary>一档升级所需的一组材料</summary>
    public class XDriveCostSet
    {
        public List<ThingDefCountClass> items = new List<ThingDefCountClass>();
    }

    public class Comp_XDriveUpgrade : ThingComp
    {
        private static readonly string[] ChineseTierDigits = { "壹", "贰", "叁", "肆", "伍", "陆" };
        private static readonly string[] EnglishTierNames = { "One", "Two", "Three", "Four", "Five", "Six" };

        public CompProperties_XDriveUpgrade Props => (CompProperties_XDriveUpgrade)props;

        private int tier = 1;
        private bool refrigerationActive;
        private int refrigerationCooldown;
        private CompPowerBattery batteryComp;
        private bool batteryResolved;

        private CompPowerBattery BatteryComp
        {
            get
            {
                if (!batteryResolved)
                {
                    batteryComp = parent.GetComp<CompPowerBattery>();
                    batteryResolved = true;
                }
                return batteryComp;
            }
        }

        public int Tier => tier;
        public int CurCapacity => Mathf.Clamp(Props.tierCapacities[Mathf.Clamp(tier - 1, 0, Props.tierCapacities.Count - 1)], 1, int.MaxValue);

        public string TierLabel
        {
            get => TierName(tier);
        }

        public static bool IsChineseActiveLanguage
        {
            get
            {
                string folderName = LanguageDatabase.activeLanguage?.folderName ?? "";
                return folderName.StartsWith("ChineseSimplified") || folderName.StartsWith("ChineseTraditional");
            }
        }

        /// <summary>当前建筑的产品名：云窖/微窖，或英文 XDrive Vault / XDrive Mini Vault</summary>
        public string ProductName
        {
            get
            {
                if (IsChineseActiveLanguage)
                {
                    return Props.productNameKey.Translate();
                }
                return Props.productNameEnglish;
            }
        }

        public string TierName(int t)
        {
            // 中文：云窖/微窖 壹阶..陆阶；英文：XDrive Vault / XDrive Mini Vault One..Six
            if (IsChineseActiveLanguage)
            {
                string tierName = t >= 1 && t <= ChineseTierDigits.Length ? ChineseTierDigits[t - 1] : t.ToString();
                return Props.productNameKey.Translate() + " " + tierName + "阶";
            }
            return TierNameEnglish(t);
        }

        public string TierNameEnglish(int t)
        {
            return Props.productNameEnglish + " " + (t >= 1 && t <= EnglishTierNames.Length ? EnglishTierNames[t - 1] : t.ToString());
        }

        public Color TierColor
        {
            get
            {
                switch (tier)
                {
                    case 1: return new Color(0.85f, 0.85f, 0.85f); // 灰白 Basic
                    case 2: return new Color(0.62f, 0.78f, 0.95f); // 淡蓝
                    case 3: return new Color(0.30f, 0.55f, 0.90f); // 蓝（冷藏上线）
                    case 4: return new Color(0.15f, 0.35f, 0.75f); // 深蓝
                    case 5: return new Color(0.45f, 0.35f, 0.85f); // 蓝紫（保鲜强化）
                    case 6: return new Color(1.00f, 0.84f, 0.30f); // 金（满级）
                    default: return Color.white;
                }
            }
        }

        /// <summary>冷藏是否生效（3档起，需内置电池有电）</summary>
        public bool RefrigerationActive
        {
            get
            {
                if (tier < 3) return false;
                CompPowerBattery battery = BatteryComp;
                return battery != null && battery.StoredEnergy > 0.01f;
            }
        }

        /// <summary>5档保鲜强化是否生效（在冷藏基础上进一步降低腐坏）</summary>
        public bool EnhancedPreservation => tier >= 5 && RefrigerationActive;

        public bool CanUpgrade => tier < Props.tierCapacities.Count;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref tier, "xdriveTier", 1);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            batteryComp = null;
            batteryResolved = false;
            if (!respawningAfterLoad && Props.tierCapacities.Count > 0 && tier < 1)
            {
                tier = 1;
            }
        }

        /// <summary>自发电涓流充入内置电池；3档起冷藏持续消耗 refrigerationPower，由内置电池承担（电池空闲时由电网自动充电）。</summary>
        public override void CompTick()
        {
            base.CompTick();
            CompPowerBattery battery = BatteryComp;
            if (battery == null) return;
            if (Props.selfChargeWatts > 0f)
            {
                float generated = Props.selfChargeWatts * CompPower.WattsToWattDaysPerTick;
                if (generated > 0f && battery.AmountCanAccept > 0f)
                {
                    battery.AddEnergy(generated);
                }
            }
            if (tier < 3) return;
            float need = Props.refrigerationPower * CompPower.WattsToWattDaysPerTick;
            battery.DrawPower(Mathf.Min(need, battery.StoredEnergy));
        }

        public bool CanAffordUpgrade(out List<ThingDefCountClass> missing, Map map)
        {
            missing = new List<ThingDefCountClass>();
            if (!CanUpgrade || map == null) return false;
            if (tier - 1 < 0 || tier - 1 >= Props.upgradeCosts.Count) return false;
            List<ThingDefCountClass> cost = Props.upgradeCosts[tier - 1].items; // tier-1 = 升到 tier+1 的索引
            foreach (ThingDefCountClass c in cost)
            {
                if (c?.thingDef == null) continue;
                int have = map.resourceCounter.GetCount(c.thingDef);
                if (have < c.count)
                {
                    missing.Add(new ThingDefCountClass(c.thingDef, c.count - have));
                }
            }
            return missing.Count == 0;
        }

        public void DoUpgrade()
        {
            Map map = parent.MapHeld;
            if (map == null || tier - 1 < 0 || tier - 1 >= Props.upgradeCosts.Count) return;
            List<ThingDefCountClass> cost = Props.upgradeCosts[tier - 1].items;
            foreach (ThingDefCountClass c in cost)
            {
                if (c?.thingDef == null) continue;
                ConsumeFromMap(c.thingDef, c.count, map);
            }
            tier++;
            parent.Notify_ColorChanged();
            Messages.Message("RDL_XDrive_Upgraded".Translate(TierLabel, CurCapacity), parent, MessageTypeDefOf.PositiveEvent, false);
        }

        private static void ConsumeFromMap(ThingDef def, int count, Map map)
        {
            if (def == null) return;
            int debt = count;
            // 先复制快照：Destroy/SplitOff 会改动 listerThings 的内部集合，直接遍历会抛 Collection was modified
            List<Thing> all = new List<Thing>(map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableAlways));
            foreach (Thing t in all)
            {
                if (debt <= 0) break;
                if (t.def != def || t.IsForbidden(Faction.OfPlayer)) continue;
                int take = Mathf.Min(debt, t.stackCount);
                t.SplitOff(take).Destroy();
                debt -= take;
            }
            if (debt > 0)
            {
                Log.Warning($"RDL XDrive upgrade: consumed short of {def.defName} by {debt}");
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (CanUpgrade && DebugSettings.godMode)
            {
                yield return new Command_Action
                {
                    defaultLabel = "RDL_XDrive_DevUpgrade".Translate(ProductName),
                    action = delegate
                    {
                        tier++;
                        parent.Notify_ColorChanged();
                    }
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            // 中文环境顶部标题显示“云窖/微窖 壹阶”，存储明细固定用英文档名，如“XDrive Vault One:0/30组”。
            return "RDL_XDrive_Inspect".Translate(TierNameEnglish(tier), parent is Building_DigitalVault b ? b.CurrentStoredCount : 0, CurCapacity);
        }
    }
}
