using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife_RimPay
{
    // ========================================================================
    // RimPay 信标：数字金融终端建筑
    //
    // 继承原版 Building_OrbitalTradeBeacon：
    //   1. 通电时被 QuantumNet 全图贸易判定识别（AllBuildingsColonistOfClass
    //      <Building_OrbitalTradeBeacon>），RimPay 信标 = 全图贸易信标
    //   2. 复用原版信标的轨道贸易范围判定（TradeUtility 按此类建筑枚举）
    //   3. 零跨模组类型引用（继承的是 Assembly-CSharp 原版类）
    //
    // Gizmo：
    //   1. 数字国库终端（存取白银 + 国库流水 + 殖民者名册）
    //   2. 殖民地财报总览
    //   3. 全图贸易开关（读写 QuantumNet 的 enableMapWideBeacon 设置，
    //      与 QuantumNet 设置页复选框双向同步；未安装 QuantumNet 时隐藏）
    // ========================================================================
    public class Building_RimPayBeacon : Building_OrbitalTradeBeacon
    {
        // QuantumNet 反射缓存（未装 QuantumNet 时为 null → 全图贸易 gizmo 隐藏）
        private static bool qnResolved = false;
        private static System.Type qnModType = null;
        private static System.Reflection.FieldInfo qnSettingsField = null;
        private static System.Reflection.FieldInfo qnMapBeaconField = null;
        private static System.Type qnConsoleWindowType = null;   // Window_QuantumNetConsole
        private static UnityEngine.Texture2D qnIconTex = null;   // UI/Icons/QuantumNet_Icon

        private static void ResolveQuantumNet()
        {
            if (qnResolved) return;
            qnResolved = true;
            try
            {
                qnModType = CompatPatchHelper.FindType("RimDigitalLife_QuantumNet.QuantumNetMod");
                if (qnModType == null) return;
                qnSettingsField = qnModType.GetField("settings", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (qnSettingsField == null) return;
                var settingsType = qnSettingsField.FieldType;
                qnMapBeaconField = settingsType.GetField("enableMapWideBeacon",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

                // 量子网络控制台窗口 + 图标（信标 gizmo 用，与通讯台按钮同源）
                qnConsoleWindowType = CompatPatchHelper.FindType("RimDigitalLife_QuantumNet.Window_QuantumNetConsole");
                qnIconTex = ContentFinder<Texture2D>.Get("UI/Icons/QuantumNet_Icon", false);
            }
            catch { qnModType = null; }
        }

        // 读取 QuantumNet enableMapWideBeacon；未装/字段缺失返回 null
        private static bool? GetMapWideBeaconSetting()
        {
            ResolveQuantumNet();
            if (qnModType == null || qnSettingsField == null || qnMapBeaconField == null) return null;
            object settingsObj = qnSettingsField.GetValue(null);
            if (settingsObj == null) return null;
            return (bool)qnMapBeaconField.GetValue(settingsObj);
        }

        // 写 QuantumNet enableMapWideBeacon 并立即落盘（与设置页复选框双向同步）
        private static void SetMapWideBeaconSetting(bool value)
        {
            ResolveQuantumNet();
            if (qnModType == null || qnSettingsField == null || qnMapBeaconField == null) return;
            object settingsObj = qnSettingsField.GetValue(null);
            if (settingsObj == null) return;
            qnMapBeaconField.SetValue(settingsObj, value);

            // Mod.WriteSettings 强制写盘：否则玩家不开 QuantumNet 设置页时改动重启后回滚
            // QuantumNetMod 是 Mod 子类实例，从 LoadedModManager.ModHandles 按运行时类型匹配
            Mod modInstance = null;
            foreach (Mod m in LoadedModManager.ModHandles)
            {
                if (m.GetType() == qnModType)
                {
                    modInstance = m;
                    break;
                }
            }
            if (modInstance != null)
            {
                qnModType.GetMethod("WriteSettings",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    ?.Invoke(modInstance, null);
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }

            // 1. 数字国库终端
            yield return new Command_Action
            {
                action = delegate
                {
                    Find.WindowStack.Add(new Window_TreasuryTerminal(Map));
                },
                defaultLabel = "RP_Gizmo_Treasury_Label".Translate(),
                defaultDesc = "RP_Gizmo_Treasury_Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/RimPay_Treasury", false)
                       ?? ContentFinder<Texture2D>.Get("UI/Icons/RimPay_Icon", false)
                       ?? BaseContent.BadTex,
                hotKey = KeyBindingDefOf.Misc1
            };

            // 2. 量子网络控制台（安装 QuantumNet 时显示，排在数字国库旁；与通讯台按钮同源）
            ResolveQuantumNet();
            if (qnConsoleWindowType != null)
            {
                yield return new Command_Action
                {
                    action = delegate
                    {
                        object window = Activator.CreateInstance(qnConsoleWindowType, Map);
                        Find.WindowStack.Add((Window)window);
                    },
                    defaultLabel = "QN_Gizmo_Label".Translate(),
                    defaultDesc = "QN_Gizmo_Desc".Translate(),
                    icon = qnIconTex ?? BaseContent.BadTex,
                    hotKey = KeyBindingDefOf.Misc2
                };
            }

            // 3. 殖民地财报总览
            yield return new Command_Action
            {
                action = delegate
                {
                    Find.WindowStack.Add(new Window_ColonyFinance(Map));
                },
                defaultLabel = "RP_Beacon_Finance_Label".Translate(),
                defaultDesc = "RP_Beacon_Finance_Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/RimPay_Bonus", false) ?? BaseContent.BadTex,
                hotKey = KeyBindingDefOf.Misc3
            };

            // 4. 全图贸易开关（未安装 QuantumNet 时隐藏）
            bool? mapTrade = GetMapWideBeaconSetting();
            if (mapTrade.HasValue)
            {
                Command_Toggle mapTradeToggle = new Command_Toggle
                {
                    isActive = () => (GetMapWideBeaconSetting() ?? false),
                    toggleAction = delegate
                    {
                        bool next = !(GetMapWideBeaconSetting() ?? false);
                        SetMapWideBeaconSetting(next);
                        Messages.Message(
                            (next ? "RP_Beacon_MapTrade_On".Translate() : "RP_Beacon_MapTrade_Off".Translate()),
                            MessageTypeDefOf.NeutralEvent, false);
                    },
                    defaultLabel = "RP_Beacon_MapTrade_Label".Translate(),
                    defaultDesc = "RP_Beacon_MapTrade_Desc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Icons/RimPay_Icon", false) ?? BaseContent.BadTex
                };
                yield return mapTradeToggle;
            }
        }
    }
}
