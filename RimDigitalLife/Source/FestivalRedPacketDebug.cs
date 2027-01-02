using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using LudeonTK;
using UnityEngine;
using Verse;

namespace Maiya.FestivalRedPacket
{
    internal static class FestivalRedPacketDebugActions
    {
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        [DebugAction("RimDigitalLife", "测试平日红包 (Test Normal Red Packet)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTestNormalRedPacket()
        {
            SendDebugRedPacket(false);
        }

        [DebugAction("RimDigitalLife", "测试大节全家桶 (Test Grand Bonus Red Packet)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DebugTestGrandBonusRedPacket()
        {
            SendDebugRedPacket(true);
        }

        private static void SendDebugRedPacket(bool grandBonus)
        {
            try
            {
                FestivalRedPacketConfig config = GetConfigForDebug();
                if (config == null)
                {
                    Log.Warning("[Maiya.FestivalRedPacket] 调试发送失败：无法获取红包配置。");
                    return;
                }

                FestivalRedPacketEventConfig sampleEvent = PickSampleEvent(config, grandBonus);
                List<RewardEntry> rewardPool = (sampleEvent.rewards != null && sampleEvent.rewards.Count > 0)
                    ? sampleEvent.rewards
                    : config.rewards;

                RewardEntry reward = InvokePickWeightedReward(rewardPool);
                if (reward == null || reward.def == null)
                {
                    Log.Warning("[Maiya.FestivalRedPacket] 调试发送失败：没有可用主奖励物品。");
                    return;
                }

                List<QuantityEntry> quantityOptions = ResolveQuantityOptions(config, sampleEvent, reward);
                int amount = InvokePickWeightedQuantity(quantityOptions);
                if (amount <= 0)
                {
                    Log.Warning("[Maiya.FestivalRedPacket] 调试发送失败：主奖励数量无效。");
                    return;
                }

                bool english = FestivalRedPacketManager.IsEnglishActive();
                List<string> itemTexts = new List<string>();
                itemTexts.Add(reward.def.LabelCap + " ×" + amount.ToString(CultureInfo.InvariantCulture));
                float referenceValue = Mathf.Max(0f, reward.def.BaseMarketValue * amount);

                List<string> extraDefNames = new List<string>();
                List<int> extraCounts = new List<int>();
                List<string> skippedExtras = new List<string>();

                if (grandBonus && sampleEvent.bonusRewards != null && sampleEvent.bonusRewards.Count > 0)
                {
                    for (int i = 0; i < sampleEvent.bonusRewards.Count; i++)
                    {
                        RewardEntry bonus = sampleEvent.bonusRewards[i];
                        if (bonus == null)
                        {
                            continue;
                        }
                        if (bonus.def == null)
                        {
                            if (!string.IsNullOrEmpty(bonus.thingDef))
                            {
                                skippedExtras.Add(bonus.thingDef);
                            }
                            continue;
                        }
                        if (string.Equals(bonus.thingDef, reward.thingDef, StringComparison.Ordinal))
                        {
                            continue;
                        }
                        List<QuantityEntry> bonusOptions = ResolveQuantityOptions(config, sampleEvent, bonus);
                        int bonusAmount = InvokePickWeightedQuantity(bonusOptions);
                        if (bonusAmount <= 0)
                        {
                            continue;
                        }
                        extraDefNames.Add(bonus.thingDef);
                        extraCounts.Add(bonusAmount);
                        itemTexts.Add(bonus.def.LabelCap + " ×" + bonusAmount.ToString(CultureInfo.InvariantCulture));
                        referenceValue += Mathf.Max(0f, bonus.def.BaseMarketValue * bonusAmount);
                    }
                }

                LetterDef choiceDef = InvokeEnsureChoiceLetterDef();
                if (choiceDef == null)
                {
                    Log.Warning("[Maiya.FestivalRedPacket] 调试发送失败：选择信件定义不可用。");
                    return;
                }

                string title;
                string body;
                string dropLine;
                InvokeGetEventText(sampleEvent, out title, out body, out dropLine);
                if (string.IsNullOrEmpty(title))
                {
                    title = english
                        ? (grandBonus ? "Grand Bonus Red Packet Test" : "Normal Red Packet Test")
                        : (grandBonus ? "大节全家桶测试" : "平日红包测试");
                }
                if (string.IsNullOrEmpty(body))
                {
                    body = english
                        ? "This is a debug red packet letter. Accepting it will launch a drop pod near your colony without marking today's date as claimed."
                        : "这是一封调试测试红包信件。点击接受会在殖民地附近空投物品，且不会记录今天的领取去重标记。";
                }
                if (string.IsNullOrEmpty(dropLine))
                {
                    dropLine = english
                        ? "Prepared reward: {0}."
                        : "本次准备了 {0}。";
                }

                string debugPrefix = english ? "[Debug] " : "【调试】";
                string fullTitle = debugPrefix + title;
                string itemText = string.Join(english ? ", " : "、", itemTexts.ToArray());
                string valueText = referenceValue.ToString("0.##", CultureInfo.InvariantCulture);
                string referenceLine = english
                    ? "Estimated value: about " + valueText + " silver."
                    : "参考价值：约" + valueText + "白银。";
                string tipLine = english
                    ? "Debug mode: accepting or rejecting will not affect daily red packet deduplication."
                    : "调试模式：接受或拒绝都不会影响今日正式红包的领取记录。";
                string fullBody = body + "\n\n" + dropLine.Replace("{0}", itemText) +
                    "\n\n" + referenceLine + "\n" + tipLine;

                ChoiceLetter_FestivalRedPacket letter = LetterMaker.MakeLetter(fullTitle, fullBody, choiceDef) as ChoiceLetter_FestivalRedPacket;
                if (letter == null)
                {
                    Log.Warning("[Maiya.FestivalRedPacket] 调试发送失败：信件类型不匹配。");
                    return;
                }

                letter.title = fullTitle;
                letter.eventId = "debug_" + (grandBonus ? "grand" : "normal") + "_" + sampleEvent.id;
                letter.thingDefName = reward.thingDef;
                letter.amount = amount;
                letter.referenceValue = referenceValue;
                letter.senderMod = "RimDigitalLife (Debug)";
                letter.eventDate = "DEBUG-" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
                letter.extraThingDefNames = extraDefNames;
                letter.extraAmounts = extraCounts;

                Find.LetterStack.ReceiveLetter(letter);

                string skippedText = skippedExtras.Count > 0
                    ? ("，未加载跳过：" + string.Join(", ", skippedExtras.ToArray()))
                    : "";
                Log.Message("[Maiya.FestivalRedPacket] 调试红包已发送(" + (grandBonus ? "大节全家桶" : "平日") +
                    ")：" + itemText + "，参考价值约" + valueText + "白银" + skippedText);
            }
            catch (Exception ex)
            {
                Log.Warning("[Maiya.FestivalRedPacket] 调试发送异常: " + ex);
            }
        }

        private static FestivalRedPacketConfig GetConfigForDebug()
        {
            Type managerType = typeof(FestivalRedPacketManager);
            MethodInfo ensureMethod = managerType.GetMethod("EnsureConfigReady", PrivateStatic);
            if (ensureMethod != null)
            {
                ensureMethod.Invoke(null, null);
            }

            FieldInfo activeField = managerType.GetField("activeConfig", PrivateStatic);
            FestivalRedPacketConfig config = activeField != null ? activeField.GetValue(null) as FestivalRedPacketConfig : null;
            if (config != null)
            {
                return config;
            }

            FieldInfo cachedField = managerType.GetField("cachedConfig", PrivateStatic);
            config = cachedField != null ? cachedField.GetValue(null) as FestivalRedPacketConfig : null;
            if (config != null)
            {
                return config;
            }

            MethodInfo loadCachedMethod = managerType.GetMethod("TryLoadCachedConfig", PrivateStatic);
            if (loadCachedMethod != null)
            {
                config = loadCachedMethod.Invoke(null, null) as FestivalRedPacketConfig;
                if (config != null)
                {
                    return config;
                }
            }

            MethodInfo buildDefaultMethod = managerType.GetMethod("BuildDefaultConfig", PrivateStatic);
            return buildDefaultMethod != null ? buildDefaultMethod.Invoke(null, null) as FestivalRedPacketConfig : null;
        }

        private static FestivalRedPacketEventConfig PickSampleEvent(FestivalRedPacketConfig config, bool grandBonus)
        {
            if (config.events != null)
            {
                for (int i = 0; i < config.events.Count; i++)
                {
                    FestivalRedPacketEventConfig ev = config.events[i];
                    if (ev == null || ev.letterOnly)
                    {
                        continue;
                    }
                    if (grandBonus)
                    {
                        if (ev.grantAllBonus && ev.bonusRewards != null && ev.bonusRewards.Count > 0)
                        {
                            return ev;
                        }
                    }
                    else
                    {
                        if (!ev.grantAllBonus && ev.rewards != null && ev.rewards.Count > 0)
                        {
                            return ev;
                        }
                    }
                }
            }

            FestivalRedPacketEventConfig fallback = new FestivalRedPacketEventConfig();
            fallback.id = grandBonus ? "debug_grand_bonus" : "debug_normal";
            fallback.grantAllBonus = grandBonus;
            fallback.rewards = config.rewards ?? new List<RewardEntry>();
            fallback.bonusRewards = config.bonusRewards ?? new List<RewardEntry>();
            fallback.quantityOptions = config.quantityOptions ?? new List<QuantityEntry>();
            return fallback;
        }

        private static List<QuantityEntry> ResolveQuantityOptions(
            FestivalRedPacketConfig config,
            FestivalRedPacketEventConfig ev,
            RewardEntry reward)
        {
            if (reward != null && reward.quantityOptions != null && reward.quantityOptions.Count > 0)
            {
                return reward.quantityOptions;
            }
            if (ev != null && ev.quantityOptions != null && ev.quantityOptions.Count > 0)
            {
                return ev.quantityOptions;
            }
            if (config != null && config.quantityOptions != null && config.quantityOptions.Count > 0)
            {
                return config.quantityOptions;
            }
            return new List<QuantityEntry>();
        }

        private static RewardEntry InvokePickWeightedReward(List<RewardEntry> rewards)
        {
            MethodInfo method = typeof(FestivalRedPacketManager).GetMethod("PickWeightedReward", PrivateStatic);
            return method != null ? method.Invoke(null, new object[] { rewards }) as RewardEntry : null;
        }

        private static int InvokePickWeightedQuantity(List<QuantityEntry> options)
        {
            MethodInfo method = typeof(FestivalRedPacketManager).GetMethod("PickWeightedQuantity", PrivateStatic);
            if (method == null)
            {
                return 0;
            }
            object result = method.Invoke(null, new object[] { options });
            return result is int ? (int)result : 0;
        }

        private static LetterDef InvokeEnsureChoiceLetterDef()
        {
            MethodInfo method = typeof(FestivalRedPacketManager).GetMethod("EnsureChoiceLetterDef", PrivateStatic);
            return method != null ? method.Invoke(null, null) as LetterDef : null;
        }

        private static void InvokeGetEventText(
            FestivalRedPacketEventConfig ev,
            out string title,
            out string body,
            out string dropLine)
        {
            title = "";
            body = "";
            dropLine = "";
            MethodInfo method = typeof(FestivalRedPacketManager).GetMethod("GetEventText", PrivateStatic);
            if (method == null)
            {
                return;
            }
            object[] args = new object[] { ev, null, null, null };
            method.Invoke(null, args);
            title = args[1] as string ?? "";
            body = args[2] as string ?? "";
            dropLine = args[3] as string ?? "";
        }
    }
}
