using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using RimDigitalLife;

namespace RimDigitalLife_RimPay
{
    // 单条交易流水记录
    public class TransactionRecord : IExposable
    {
        public int day = 0;
        public int year = 0;
        public long amount = 0;
        public string reason = "";
        public bool isIncome = false;

        public TransactionRecord()
        {
        }

        public TransactionRecord(int day, int year, long amount, string reason, bool isIncome)
        {
            this.day = day;
            this.year = year;
            this.amount = amount;
            this.reason = reason;
            this.isIncome = isIncome;
        }

        public string GetSummary()
        {
            string reasonText = string.IsNullOrEmpty(reason) ? reason : (string)reason.Translate();
            return (string)"RP_Settle_TxSummary".Translate(year, day, isIncome ? "+" : "", amount, reasonText);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref day, "day", 0);
            Scribe_Values.Look(ref year, "year", 0);
            Scribe_Values.Look(ref amount, "amount", 0L);
            Scribe_Values.Look(ref reason, "reason", "");
            Scribe_Values.Look(ref isIncome, "isIncome", false);
        }
    }

    // 贷款记录
    public class LoanRecord : IExposable
    {
        public string factionName = "";
        public int factionKey = -1;
        public long amount = 0;
        public double rate = 0.08;
        public int dueDay = 0;
        public int dueYear = 0;
        public bool isFromPlayer = true; // true=放贷, false=借款

        public LoanRecord() { }

        public LoanRecord(string factionName, int factionKey, long amount, double rate, int dueDay, int dueYear, bool isFromPlayer)
        {
            this.factionName = factionName;
            this.factionKey = factionKey;
            this.amount = amount;
            this.rate = rate;
            this.dueDay = dueDay;
            this.dueYear = dueYear;
            this.isFromPlayer = isFromPlayer;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref factionName, "factionName", "");
            Scribe_Values.Look(ref factionKey, "factionKey", -1);
            Scribe_Values.Look(ref amount, "amount", 0L);
            Scribe_Values.Look(ref rate, "rate", 0.08);
            Scribe_Values.Look(ref dueDay, "dueDay", 0);
            Scribe_Values.Look(ref dueYear, "dueYear", 0);
            Scribe_Values.Look(ref isFromPlayer, "isFromPlayer", true);
        }
    }

    // 定期存单
    public class DepositRecord : IExposable
    {
        public long amount = 0;
        public double rate = 0.02;
        public int termDays = 15;
        public int daysLeft = 15;

        public DepositRecord() { }

        public DepositRecord(long amount, double rate, int termDays)
        {
            this.amount = amount;
            this.rate = rate;
            this.termDays = termDays;
            this.daysLeft = termDays;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref amount, "amount", 0L);
            Scribe_Values.Look(ref rate, "rate", 0.02);
            Scribe_Values.Look(ref termDays, "termDays", 15);
            Scribe_Values.Look(ref daysLeft, "daysLeft", 15);
        }
    }

    // 股票单日K线数据 (真实股票K线看板数据)
    public class StockBar : IExposable
    {
        public float open = 0f;
        public float high = 0f;
        public float low = 0f;
        public float close = 0f;

        public StockBar() { }

        public StockBar(float open, float high, float low, float close)
        {
            this.open = open;
            this.high = high;
            this.low = low;
            this.close = close;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref open, "open", 0f);
            Scribe_Values.Look(ref high, "high", 0f);
            Scribe_Values.Look(ref low, "low", 0f);
            Scribe_Values.Look(ref close, "close", 0f);
        }
    }

    // 股票数据
    public class StockData : IExposable
    {
        public string code = "";
        public string name = "";
        public double price = 1.0;
        public double changePercent = 0.0;
        public double volatility = 0.1; // 波动率
        public double dividendYield = 0.0; // 每期股息率 (除息制, 分红同时股价等额下调)
        public int dividendDaysLeft = 15; // 距离下次除息天数
        public List<StockBar> priceHistory = new List<StockBar>(); // 近30天价格K线历史
        public int factionLoadID = -1; // 绑定的派系 loadID（>=0 表示派系股票）
        public string category = "Tech"; // 行业分类 (Tech/Entertainment/Food/Agri/Ranch/ECom/Media/Sports/Medical/Arms/Mining/Finance/Quantum/Faction)
        public string desc = ""; // 简要介绍
        public List<string> recentNews = new List<string>(); // 最近动态新闻列表 (如 "第1.15日 [+8.5%] 仿生科技突破...")
        public string lastHeadline = ""; // 最新一条新闻简讯

        public bool IsFactionStock => factionLoadID >= 0;

        public StockData() { }

        public StockData(string code, string name, double basePrice, double volatility, string category = "Tech", int factionLoadID = -1, string desc = "")
        {
            this.code = code;
            this.name = name;
            this.price = basePrice;
            this.volatility = volatility;
            this.changePercent = 0.0;
            this.category = category;
            this.factionLoadID = factionLoadID;
            this.desc = desc;
            this.recentNews = new List<string>();
            this.lastHeadline = "";
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref code, "code", "");
            Scribe_Values.Look(ref name, "name", "");
            Scribe_Values.Look(ref price, "price", 1.0);
            Scribe_Values.Look(ref changePercent, "changePercent", 0.0);
            Scribe_Values.Look(ref volatility, "volatility", 0.1);
            Scribe_Values.Look(ref dividendYield, "dividendYield", 0.0);
            Scribe_Values.Look(ref dividendDaysLeft, "dividendDaysLeft", 15);
            Scribe_Values.Look(ref factionLoadID, "factionLoadID", -1);
            Scribe_Values.Look(ref category, "category", "Tech");
            Scribe_Values.Look(ref desc, "desc", "");
            Scribe_Values.Look(ref lastHeadline, "lastHeadline", "");
            Scribe_Collections.Look(ref recentNews, "recentNews", LookMode.Value);
            Scribe_Collections.Look(ref priceHistory, "priceHistory", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (recentNews == null) recentNews = new List<string>();
            }
        }
    }

    public class GameComponent_RimPay : GameComponent
    {
        // 殖民地数字国库余额
        private long cloudTreasuryBalance = 0;
        
        // 记录小人个人账户余额的字典
        // 使用小人的 ThingID 字符串作为键，确保存档安全
        private Dictionary<string, long> personalWallets = new Dictionary<string, long>();

        // 每位小人最近 15 条交易流水
        private Dictionary<string, List<TransactionRecord>> transactionLogs = new Dictionary<string, List<TransactionRecord>>();
        private const int MaxTransactionPerPawn = 15;

        // 定期存单数量上限
        public const int MaxDeposits = 10;

        // 自定义类型覆盖
        private Dictionary<string, string> pawnCustomTypes = new Dictionary<string, string>();

        // 借贷记录
        private List<LoanRecord> loans = new List<LoanRecord>();

        // 股票数据
        private List<StockData> stocks = new List<StockData>();
        private bool stocksInitialized = false;

        // 国库持仓: code → 股数
        private Dictionary<string, long> treasuryStockHoldings = new Dictionary<string, long>();

        // 国库持仓成本: code → 总成本 (@银)，用于计算盈亏
        private Dictionary<string, double> treasuryStockCost = new Dictionary<string, double>();

        // 国库累计股息收入: code → 累计股息 (@银)
        private Dictionary<string, long> treasuryStockDividends = new Dictionary<string, long>();

        // 上次更新股票价格的 tick
        private int lastStockUpdateTick = 0;

        // 每日炒股战报上墙限流（transient）
        private int lastTradeNewsDay = -1;
        private int tradeNewsToday = 0;

        // 上次发薪水的 Tick
        private int lastPaydayTick = 0;

        // 上次发薪的游戏日期（基地 tile 经度基准，用于跨天补偿触发）
        private int lastPaydayDayOfYear = -1;
        private int lastPaydayYear = -1;

        // 宏观事件（多日持续，存读档）
        private string activeMacroEvent = "";
        private int macroEventDaysLeft = 0;
        private string macroEventLabel = "";
        private string macroEventDesc = "";

        // 开局引导信已发送标记（存读档，每存档只发一次）
        public bool introLetterSent = false;

        // RimSim 商店联动统计（入国库的店铺收入）
        private long storeSalesToday = 0;
        private long storeSalesAccumulated = 0;
        private int storeSalesDayStamp = -1;

        // 定期存单（到期自动还本付息）
        private List<DepositRecord> deposits = new List<DepositRecord>();

        // 已达成的国库里程碑（存档记录，防重复发信）
        private List<string> achievedMilestones = new List<string>();

        // 财政危机状态
        private int fiscalCrisisDays = 0;
        private bool fiscalCrisisActive = false;

        // 开局迎新任务与逐步引导状态
        private bool starterMissionSent = false;
        private bool starterDelivered = false;
        private bool guideDepositHintSent = false;
        private bool guidePaydayHintSent = false;
        private bool guideLoanHintSent = false;

        // 股市事件驱动系统（动态事件缓存，每日结算后衰减/清空）
        private List<string> recentResearchTags = new List<string>();
        private List<int> recentRaidFactionIDs = new List<int>();
        private Dictionary<int, long> recentBigTradeFactions = new Dictionary<int, long>();

        public GameComponent_RimPay(Game game)
        {
        }

        // ======== 开局引导信（新档发一封；老档若从未发过也补发一次） ========
        public override void StartedNewGame()
        {
            base.StartedNewGame();
            TrySendStarterMission();
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            // 老档迁移：RimPay 信标上线前的存档没有发过引导信，补发一次
            TrySendIntroLetter();
        }

        // 新档开通服务信：边缘银联告知将在第3天免费空投信标
        private void TrySendStarterMission()
        {
            if (starterMissionSent) return;
            starterMissionSent = true;
            Find.LetterStack.ReceiveLetter(
                "RP_Starter_MissionTitle".Translate(),
                "RP_Starter_MissionBody".Translate(),
                LetterDefOf.PositiveEvent, (LookTargets)null);
        }

        private void TrySendIntroLetter()
        {
            if (introLetterSent) return;
            introLetterSent = true;
            Find.LetterStack.ReceiveLetter(
                "RP_Intro_LetterTitle".Translate(),
                "RP_Intro_LetterBody".Translate(),
                LetterDefOf.NeutralEvent);
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();

            // 每 1000 tick (大约 16 秒) 检查一次发薪
            if (Find.TickManager.TicksGame % 1000 == 0)
            {
                CheckAndProcessPayroll();
            }
        }

        private void CheckAndProcessPayroll()
        {
            // 日期基准统一用基地地图的 tile（经度）——
            // GenLocalDate 的小时/日期按各地图经度计算，RPG 任务地图与基地经度不同，
            // 用 CurrentMap 会导致"0 点窗口"与基地时间错位（跨图跨午夜 → 当天集体不发薪）。
            Map baseMap = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            if (baseMap == null) return;

            int today = GenLocalDate.DayOfYear(baseMap);
            int thisYear = GenLocalDate.Year(baseMap);

            // 跨天补偿触发：基地日期与上次发薪日不同 → 立即补发（下一个 1000-tick 检查点），
            // 不再依赖 hour==0 的 1 小时窗口——暂停、换图、时差、睡过头全部免疫。
            // 注意：不能用 tick 差值做防重——补发后紧接着的跨天（tick 差 < 30000）会被挡住，
            // 导致下一次发薪延迟约 8 游戏小时；dayChanged 本身已保证"一天只发一次"
            // （发薪日期在 ProcessDailyPayroll 成功末尾才记录，中途异常会自动重试）。
            bool dayChanged = today != lastPaydayDayOfYear || thisYear != lastPaydayYear;
            if (dayChanged)
            {
                ProcessDailyPayroll();
                lastPaydayTick = Find.TickManager.TicksGame; // 仅存档展示用途，不再参与触发判定
            }
        }

        private void ProcessDailyPayroll()
        {
            Map map = Find.AnyPlayerHomeMap;
            if (map == null) return;

            // 0. AI 经济：若开启，请求今日 AI 倍率（失败自动回退 1.0）
            float aiRentMult = 1f;
            float aiInterestDelta = 0f;
            if (RimPayMod.settings?.enableEconomyAI ?? false)
            {
                RimPayAIProvider.RequestDailyEconomyIfNeeded();
                aiRentMult = RimPayAIProvider.rentMultiplier;
                aiInterestDelta = RimPayAIProvider.interestRateDelta;
            }

            long totalPaid = 0;
            long totalRent = 0;
            long totalInterest = 0;
            int totalColonists = 0;

            // 范围：全体玩家殖民者（所有地图 + 车队 + 运输舱 + 奴隶），
            // 排除冷冻舱睡眠（Suspended）与任务借用小人（quest lodger）——
            // RPG 远征/任务地图上的小人同样领工资、按基地房间收租。
            List<Pawn> payrollPawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;

            foreach (Pawn pawn in payrollPawns)
            {
                if (pawn == null || pawn.Dead || pawn.Suspended || pawn.IsQuestLodger()) continue;
                totalColonists++;

                // 1. 发放工资（与名册显示同一出口：手动档位 + AI 倍率）
                int dailySalary = GetDailySalary(pawn);
                if (dailySalary > 0)
                {
                    if (cloudTreasuryBalance >= dailySalary)
                    {
                        ModifyTreasury(-dailySalary, "RP_Reason_Payday");
                        ModifyBalance(pawn, dailySalary, "RP_Reason_DailyWage");
                        totalPaid += dailySalary;
                    }
                    else
                    {
                        // 欠薪
                        var unpaidThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_UnpaidWage");
                        if (unpaidThought != null)
                            pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(unpaidThought);
                    }
                }

                // 2. 收取当日房租 (CalculateRent 内部已应用设备折扣)
                int rent = Mathf.RoundToInt(CalculateRent(pawn) * aiRentMult);

                long currentBalance = GetBalanceLong(pawn);
                if (currentBalance >= rent)
                {
                    ModifyBalance(pawn, -rent, "RP_Reason_LodgingRent");
                    ModifyTreasury(rent, "RP_Reason_RentIncome");
                    totalRent += rent;
                }
                else
                {
                    // 钱不够付房租，强制清空，但不扣负数
                    long actualPaid = currentBalance;
                    ModifyBalance(pawn, -actualPaid, "RP_Reason_LodgingRentArrears");
                    ModifyTreasury(actualPaid, "RP_Reason_RentArrears");
                    totalRent += actualPaid;
                }

                // 3. 星际基金“余额宝”利息发放 (由系统凭空产生，不扣国库)
                var S_interest = RimPayMod.settings;
                if (S_interest != null && S_interest.enableInterest)
                {
                    long newBalance = GetBalanceLong(pawn);
                    if (newBalance > S_interest.interestMinBalance) // 达到门槛才计息
                    {
                        float effRate = S_interest.interestRate + aiInterestDelta / 100f; // 基础利率 + AI 浮动增量
                        long interest = (long)(newBalance * effRate);
                        if (interest > 0)
                        {
                            ModifyBalance(pawn, interest, "RP_Reason_FundInterest");
                            totalInterest += interest;
                            
                            // 定期给小人一点好心情，概率从设置读取
                            if (Rand.Chance(S_interest.interestMoodChance)) 
                            {
                                var interestThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_InterestYield");
                                if (interestThought != null)
                                    pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(interestThought);
                            }
                        }
                    }
                }
            }

            if (totalPaid > 0 || totalRent > 0)
            {
                Messages.Message("RP_Settle_DailyDone".Translate(totalColonists, totalPaid, totalRent, totalInterest), MessageTypeDefOf.NeutralEvent, false);
                if (totalPaid > 0 && !guidePaydayHintSent) NotifyFirstPayday();
            }

            // 4. 处理贷款利息
            ProcessLoanInterest();

            // 4.5 宏观事件推进：接收/派生新事件，或推进剩余天数
            ProcessMacroEvent();

            // 5. 更新股票价格 + 小人自动炒股
            UpdateStockPrices();
            ProcessPawnAutoTrading();

            // 5.5 定期存单到期结算
            ProcessDeposits();

            // 5.5 股票股息除息结算
            ProcessStockDividends();

            // 5.6 财政危机监测
            ProcessFiscalCrisis(map);

            // 5.7 国库里程碑检测
            CheckTreasuryMilestones();

            // 5.8 边缘银联免费交付信标（第3天）
            ProcessStarterMission(map);

            // 6. 每日财经日报信封 (默认开启，可在 RimPay 设置中关闭)
            if (RimPayMod.settings?.showDailyEconomyLetter ?? false)
            {
                SendDailyEconomyLetter(totalPaid, totalRent);
            }

            // 7. AI 财经事件 → RimTalk 播报 (让小人聊天提到今天的财经大事)
            BroadcastEconomyAiToRimTalk();

            // 8. NPC 数字钱包开户（按科技档随机，访客/商队一次性发放）
            NpcWalletGenerator.SeedDailyWallets();

            // 9. 记录本次发薪的基地日期（跨天补偿触发的基准）
            lastPaydayDayOfYear = GenLocalDate.DayOfYear(map);
            lastPaydayYear = GenLocalDate.Year(map);
        }

        // ---- AI 财经事件播报给 RimTalk（随机一名殖民者触发一段对话） ----
        private void BroadcastEconomyAiToRimTalk()
        {
            var S = RimPayMod.settings;
            if (S == null || !S.enableEconomyAI || !S.enableAiRimTalkBroadcast) return;
            if (!RimPayAIProvider.hasAIResult) return;
            string evt = RimPayAIProvider.eventText;
            if (string.IsNullOrEmpty(evt)) return;
            if (!RimTalkBridge.IsRimTalkAvailable) return;

            Map map = Find.AnyPlayerHomeMap;
            if (map == null) return;
            var colonists = map.mapPawns.FreeColonists.Where(p => !p.Dead).ToList();
            if (colonists.Count == 0) return;

            Pawn speaker = colonists[Rand.Range(0, colonists.Count)];
            string msg = $"看了今天的边缘财经消息：{evt}，大家怎么看？";
            RimTalkBridge.TriggerDialogue(speaker, speaker, "AI财经头条", msg, false, AssistantPersona.Rimi);
        }

        // ---- 宏观事件推进：每日调用一次 ----
        // 优先采用 AI 返回的 macroEvent；若 AI 未指定，则按市场情绪以一定概率派生一个随机宏观事件。
        private void ProcessMacroEvent()
        {
            var S = RimPayMod.settings;
            bool aiOn = S != null && S.enableEconomyAI;

            // 如果旧事件还在，先推进天数
            if (!string.IsNullOrEmpty(activeMacroEvent))
            {
                macroEventDaysLeft--;
                if (macroEventDaysLeft <= 0)
                {
                    Verse.Log.Message($"[RimPay AI] Macro event [{activeMacroEvent}] ended.");
                    activeMacroEvent = "";
                    macroEventLabel = "";
                    macroEventDesc = "";
                }
            }

            // AI 已关闭：不接收也不派生新事件
            if (!aiOn || !RimPayAIProvider.hasAIResult) return;

            // AI 显式指定了宏观事件
            string aiMacro = RimPayAIProvider.macroEvent;
            if (!string.IsNullOrEmpty(aiMacro) && aiMacro != "none" && aiMacro != activeMacroEvent)
            {
                StartMacroEvent(aiMacro);
                return;
            }

            // AI 未指定 → 按市场情绪随机派生（有事件期间不再叠加新事件）
            if (!string.IsNullOrEmpty(activeMacroEvent)) return;

            string tone = RimPayAIProvider.marketTone;
            float chance = tone == "bull" || tone == "bear" ? 0.30f : 0.12f;
            if (Rand.Chance(chance))
            {
                string[] pool;
                if (tone == "bull") pool = new[] { "tech_boom", "gold_rush" };
                else if (tone == "bear") pool = new[] { "market_crash", "shortage" };
                else pool = new[] { "tech_boom", "gold_rush", "market_crash", "shortage" };
                StartMacroEvent(pool[Rand.Range(0, pool.Length)]);
            }
        }

        private void StartMacroEvent(string key)
        {
            activeMacroEvent = key;
            macroEventDaysLeft = 3;
            macroEventLabel = GetMacroEventLabel(key);
            macroEventDesc = GetMacroEventDesc(key);
            Verse.Log.Message($"[RimPay AI] Macro event [{macroEventLabel}] triggered, lasts {macroEventDaysLeft} days.");

            Map map = Find.AnyPlayerHomeMap;
            if (map == null) return;
            Find.LetterStack.ReceiveLetter("RP_Macro_LetterTitle".Translate((string)macroEventLabel.Translate()),
                macroEventDesc + "\n\n" + (string)"RP_Macro_LetterBodySuffix".Translate(macroEventDaysLeft),
                LetterDefOf.PositiveEvent, (LookTargets)null);

            // RimTuber 动态墙联动：大事件自动上墙
            TryPostRimTuberFinanceFeed("RP_Macro_FeedTitle".Translate((string)macroEventLabel.Translate()), macroEventDesc, "RP_Macro_FeedTag");
        }

        private static void TryPostRimTuberFinanceFeed(string title, string body, string tag = "RP_Tuber_FinanceTag")
        {
            if (!IsRimTuberActive()) return;
            try
            {
                var asm = System.AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RimTuber");
                if (asm == null) return;
                var apiType = asm.GetType("RimTuber.RimTuberAPI");
                if (apiType == null) return;
                var postMethod = apiType.GetMethod("PostFinanceFeed", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (postMethod != null)
                {
                    postMethod.Invoke(null, new object[] { title, body, (string)tag.Translate() });
                }
            }
            catch { }
        }

        private static string GetMacroEventLabel(string key)
        {
            switch (key)
            {
                case "market_crash": return "RP_Macro_Crash";
                case "gold_rush": return "RP_Macro_GoldRush";
                case "shortage": return "RP_Macro_Shortage";
                case "tech_boom": return "RP_Macro_TechBoom";
                default: return "RP_Macro_Unknown";
            }
        }

        private static string GetMacroEventDesc(string key)
        {
            switch (key)
            {
                case "market_crash": return (string)"RP_Macro_CrashDesc".Translate();
                case "gold_rush": return (string)"RP_Macro_GoldRushDesc".Translate();
                case "shortage": return (string)"RP_Macro_ShortageDesc".Translate();
                case "tech_boom": return (string)"RP_Macro_TechBoomDesc".Translate();
                default: return "";
            }
        }

        // 状态面板/其他模块读取当前宏观事件（字段存翻译键，取用时转译；旧档中文原文 Translate 失败原样返回，天然兼容）
        public string ActiveMacroEvent => activeMacroEvent;
        public string MacroEventLabel => macroEventLabel.Translate();
        public int MacroEventDaysLeft => macroEventDaysLeft;

        // ======== RimSim 商店联动统计 ========
        public void RecordStoreSale(int amount)
        {
            if (amount <= 0) return;
            Map map = Find.AnyPlayerHomeMap;
            if (map != null)
            {
                int day = GenLocalDate.DayOfYear(map);
                if (storeSalesDayStamp != day)
                {
                    storeSalesDayStamp = day;
                    storeSalesToday = 0;
                }
            }
            storeSalesToday += amount;
            storeSalesAccumulated += amount;
        }

        public int StoreSalesToday => storeSalesToday > int.MaxValue ? int.MaxValue : (int)storeSalesToday;
        public int StoreSalesAccumulated => storeSalesAccumulated > int.MaxValue ? int.MaxValue : (int)storeSalesAccumulated;

        // ---- 发送每日财经日报信封 ----
        private void SendDailyEconomyLetter(long totalPaid, long totalRent)
        {
            try
            {
                Map map = Find.AnyPlayerHomeMap;
                if (map == null) return;

                int day = GenLocalDate.DayOfYear(map);
                int year = GenLocalDate.Year(map);

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("RP_Daily_Header".Translate(year, day));
                sb.AppendLine();

                // 国库概览
                int physical = map.resourceCounter.GetCount(ThingDefOf.Silver);
                sb.AppendLine("RP_Daily_TreasuryLine".Translate(physical, cloudTreasuryBalance));

                // 股市今日概览 (找涨幅与跌幅最大的股票)
                if (stocks.Count > 0)
                {
                    StockData best = null, worst = null;
                    foreach (StockData s in stocks)
                    {
                        if (best == null || s.changePercent > best.changePercent) best = s;
                        if (worst == null || s.changePercent < worst.changePercent) worst = s;
                    }
                    if (best != null && worst != null)
                    {
                        string bSign = best.changePercent >= 0 ? "+" : "";
                        sb.AppendLine("RP_Daily_MarketLine".Translate((string)best.name.Translate(), bSign + best.changePercent.ToString("F1"), (string)worst.name.Translate(), worst.changePercent.ToString("F1")));
                        if (!string.IsNullOrEmpty(best.lastHeadline))
                        {
                            sb.AppendLine("RP_Daily_MarketGood".Translate((string)best.name.Translate(), (string)best.lastHeadline.Translate()));
                        }
                        if (!string.IsNullOrEmpty(worst.lastHeadline))
                        {
                            sb.AppendLine("RP_Daily_MarketBad".Translate((string)worst.name.Translate(), (string)worst.lastHeadline.Translate()));
                        }
                    }
                }

                // 借贷概览
                long playerLent = 0, playerBorrowed = 0;
                foreach (LoanRecord lr in loans)
                {
                    if (lr.amount <= 0) continue;
                    if (lr.isFromPlayer) playerLent += lr.amount;
                    else playerBorrowed += lr.amount;
                }
                if (playerLent > 0 || playerBorrowed > 0)
                {
                    sb.AppendLine("RP_Daily_LoanActive".Translate(playerLent, playerBorrowed));
                }
                else
                {
                    sb.AppendLine("RP_Daily_LoanNone".Translate());
                }

                // 工资与纳税概览
                if (totalPaid > 0)
                {
                    sb.AppendLine("RP_Daily_PayrollLine".Translate(totalPaid, totalRent));
                }

                // 昨日全天账单（从国库流水账汇总：餐费/搜刮/贸易/存取款/利息等）
                string yesterdayBill = SummarizeTreasuryDay(day - 1, year);
                if (!string.IsNullOrEmpty(yesterdayBill))
                {
                    sb.AppendLine(yesterdayBill);
                }

                // AI 财经头条 (AI 开启且成功时追加)
                if ((RimPayMod.settings?.enableEconomyAI ?? false) && RimPayAIProvider.hasAIResult && !string.IsNullOrEmpty(RimPayAIProvider.eventText))
                {
                    sb.AppendLine("RP_Daily_AiHeadline".Translate(RimPayAIProvider.eventText));
                }

                sb.AppendLine();
                sb.AppendLine("RP_Daily_Footer".Translate());

                Find.LetterStack.ReceiveLetter(
                    "RP_Daily_LetterTitle".Translate(),
                    sb.ToString(),
                    LetterDefOf.NeutralEvent,
                    (LookTargets)null);
            }
            catch (System.Exception ex)
            {
                if (RimPayMod.settings?.enableEconomyAI ?? false)
                {
                    Verse.Log.Message($"[RimPay] Daily finance letter failed: {ex.Message}");
                }
            }
        }

        // 从国库流水账汇总指定日期的收支分类（供日报"昨日账单"使用）。
        // 无任何流水时返回 null（日报中省略该行）。
        private string SummarizeTreasuryDay(int day, int year)
        {
            if (day < 1) return null;

            long income = 0, expense = 0;
            Dictionary<string, long> incomeByReason = new Dictionary<string, long>();
            Dictionary<string, long> expenseByReason = new Dictionary<string, long>();

            foreach (TreasuryLogEntry e in treasuryLogs)
            {
                if (e.day != day || e.year != year) continue;
                if (e.amount > 0)
                {
                    income += e.amount;
                    if (!incomeByReason.ContainsKey(e.reason)) incomeByReason[e.reason] = 0;
                    incomeByReason[e.reason] += e.amount;
                }
                else if (e.amount < 0)
                {
                    expense += -e.amount;
                    if (!expenseByReason.ContainsKey(e.reason)) expenseByReason[e.reason] = 0;
                    expenseByReason[e.reason] += -e.amount;
                }
            }

            if (income == 0 && expense == 0) return null;

            string incomeStr = income > 0 ? string.Join("、", incomeByReason.Select(kv => $"{(kv.Key.NullOrEmpty() ? kv.Key : (string)kv.Key.Translate())}+{kv.Value}")) : (string)"RP_Daily_None".Translate();
            string expenseStr = expense > 0 ? string.Join("、", expenseByReason.Select(kv => $"{(kv.Key.NullOrEmpty() ? kv.Key : (string)kv.Key.Translate())}-{kv.Value}")) : (string)"RP_Daily_None".Translate();
            return (string)"RP_Daily_YesterdayBill".Translate(income, incomeStr, expense, expenseStr);
        }

        private int CalculateRent(Pawn pawn)
        {
            var S = RimPayMod.settings;
            if (S == null || !S.enableRent) return 0;

            // 佩戴数码设备享受房租折扣
            float discount = HasDigitalDevice(pawn) ? S.deviceRentDiscount : 1f;

            int rent;
            if (pawn.ownership != null && pawn.ownership.OwnedRoom != null)
            {
                Room room = pawn.ownership.OwnedRoom;
                float impressiveness = room.GetStat(RoomStatDefOf.Impressiveness);
                
                if (impressiveness > 120) rent = S.rentLuxury; // 极其奢华
                else if (impressiveness > 80) rent = S.rentHigh;
                else if (impressiveness > 50) rent = S.rentMid;
                else if (impressiveness > 20) rent = S.rentLow;
                else rent = S.rentMin; // 简陋房间
            }
            else
            {
                rent = 1; // 睡地板或无专属房间
            }

            return Mathf.Max(0, Mathf.RoundToInt(rent * discount));
        }

        private bool HasDigitalDevice(Pawn pawn)
        {
            if (pawn.apparel == null) return false;
            foreach (var app in pawn.apparel.WornApparel)
            {
                if (app.def.apparel != null && app.def.apparel.tags != null)
                {
                    if (app.def.apparel.tags.Contains("DigitalStorage_TerminalAccess") || 
                        app.def.apparel.tags.Contains("RimDigital_WatchDevice") ||
                        app.def.defName.Contains("iShen") || 
                        app.def.defName.Contains("Nokirim"))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private int CalculateDailySalary(Pawn pawn)
        {
            var S = RimPayMod.settings;
            if (S == null || !S.enableSalary) return 0;

            // 第零层：国库终端名册手动指定的档位（优先于自动判定，扣款与显示一致）
            string custom = GetPawnCustomType(pawn);
            if (custom == "Child") return S.childSalary;
            if (custom == "Slave") return S.slaveSalary;
            if (custom == "Expert") return S.baseSalary + S.expertBonus;
            if (custom == "Skilled") return S.baseSalary + S.skilledBonus;
            if (custom == "Basic") return S.baseSalary + S.basicBonus;
            if (custom == "Novice") return S.baseSalary;
            // custom == null 或未知值 → 落回下面的自动判定

            // 第一层：基础零花钱/保底
            int salary = S.baseSalary;

            // 第二层：儿童/婴儿只拿零花钱
            if (pawn.DevelopmentalStage == DevelopmentalStage.Baby || pawn.DevelopmentalStage == DevelopmentalStage.Child)
            {
                return S.childSalary;
            }

            // 奴隶政策
            if (pawn.IsSlaveOfColony)
            {
                return S.slaveSalary; // 安抚津贴
            }

            // 第三层：技能绩效 (挑最高的技能加成)
            int bestSkill = 0;
            if (pawn.skills != null)
            {
                foreach (var skill in pawn.skills.skills)
                {
                    if (skill.Level > bestSkill) bestSkill = skill.Level;
                }
            }
            
            if (bestSkill >= 15) salary += S.expertBonus;      // 顶级专家
            else if (bestSkill >= 10) salary += S.skilledBonus; // 熟练工
            else if (bestSkill >= 6) salary += S.basicBonus;  // 普通工人

            return salary;
        }

        // 当前实际日薪（手动档位/自动判定 × AI 工资倍率）——
        // 发薪扣款、终端名册、财经日报统一使用此出口，保证显示与扣款一致
        public int GetDailySalary(Pawn pawn)
        {
            float mult = (RimPayMod.settings?.enableEconomyAI ?? false) ? RimPayAIProvider.salaryMultiplier : 1f;
            return Mathf.RoundToInt(CalculateDailySalary(pawn) * mult);
        }

        // 数字国库余额（int 兼容层：RimTuber / Rim Pawnshop / QuantumNet 反射
        // 会检查 `val is int`，此属性必须保持 int —— 超 21 亿时截断显示为 int.MaxValue，
        // 本模组内部与需要全精度的地方改用 CloudTreasuryBalanceLong）
        public int CloudTreasuryBalance
        {
            get { return cloudTreasuryBalance > int.MaxValue ? int.MaxValue : (int)cloudTreasuryBalance; }
        }

        // 数字国库余额（long 全精度，本模组内部 UI 与大额逻辑使用）
        public long CloudTreasuryBalanceLong
        {
            get { return cloudTreasuryBalance; }
        }

        // 国家资产（建筑）：殖民地玩家建筑（含地板）的账面财富值，不计入袭击威胁点
        public float GetNationalBuildingWealth(Map map)
        {
            if (map == null || map.wealthWatcher == null) return 0f;
            return map.wealthWatcher.WealthBuildings;
        }

        // 托管资产（随身装备）：小人/动物身上的武器、衣物、背包物品账面值（不含本体与机械体）
        public float GetEscrowedPawnEquipmentWealth(Map map)
        {
            if (map == null) return 0f;
            float total = 0f;
            List<Pawn> pawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Destroyed) continue;
                if (p.IsQuestLodger()) continue;
                if (p.IsColonyMech) continue;
                total += WealthWatcher.GetEquipmentApparelAndInventoryWealth(p);
            }
            return total;
        }

        // 修改数字国库余额
        public void ModifyTreasury(int amount)
        {
            ModifyTreasuryCore(amount, null);
        }

        // 修改数字国库余额（带流水原因，供“昨日国库收支”统计）
        // 注意：int 签名被 RimTuber / Rim Pawnshop / QuantumNet 反射锁定，必须保留
        public void ModifyTreasury(int amount, string reason)
        {
            ModifyTreasuryCore(amount, reason);
        }

        // long 重载（仅本模组内部大额操作使用；外部 GetMethod 按显式类型查找，不会产生歧义）
        public void ModifyTreasury(long amount, string reason = "")
        {
            ModifyTreasuryCore(amount, reason);
        }

        // 内部统一入口：long 存储 + clamp 护栏到 [0, long.MaxValue]
        private void ModifyTreasuryCore(long amount, string reason)
        {
            long sum = cloudTreasuryBalance + amount;
            // 正向溢出饱和（余额恒 >= 0，负向不会下溢 long，仅需防 <0 归零）
            if (amount > 0 && sum < cloudTreasuryBalance) sum = long.MaxValue;
            cloudTreasuryBalance = sum;
            if (cloudTreasuryBalance < 0) cloudTreasuryBalance = 0;

            if (!string.IsNullOrEmpty(reason) && amount != 0)
            {
                RecordTreasuryLog(amount, reason);
            }
        }

        // 从数字国库支付一笔费用（供其他模组/RimTuber 调用）。
        // 余额足够则扣款成功返回 true；不足则返回 false，不动国库。
        public bool TryPayFromTreasury(int amount, string reason = "")
        {
            if (amount <= 0) return true;
            if (cloudTreasuryBalance < amount) return false;
            ModifyTreasury(-amount, string.IsNullOrEmpty(reason) ? "RP_Reason_ModPayment" : reason);
            return true;
        }

        // 完整的"兜底支付"接口（供其他模组集成 RimPay 使用）：
        // 先扣除地图物理白银，不足部分自动从数字国库补齐。
        // 总价（物理银+国库）足够则支付成功并返回实际从国库扣的数额；否则返回 -1 且分文不动。
        // 这是 RimPay 作为数字经济基础设施提供给模组的标准支付入口。
        public int TryPayTotal(int amount, Map map, string reason = "")
        {
            if (amount <= 0) return 0;

            int physical = map != null
                ? map.resourceCounter.GetCount(ThingDefOf.Silver)
                : 0;
            if (physical + cloudTreasuryBalance < amount) return -1;

            int physicalToUse = Mathf.Min(physical, amount);
            int treasuryToUse = amount - physicalToUse;

            if (physicalToUse > 0 && map != null)
            {
                int remaining = physicalToUse;
                var stacks = map.listerThings.ThingsOfDef(ThingDefOf.Silver).ToList();
                foreach (Thing stack in stacks)
                {
                    if (remaining <= 0) break;
                    int take = Mathf.Min(stack.stackCount, remaining);
                    Thing piece = stack.SplitOff(take);
                    if (piece != null) { piece.Destroy(); remaining -= take; }
                }
                map.resourceCounter.UpdateResourceCounts();
            }

            if (treasuryToUse > 0)
            {
                ModifyTreasury(-treasuryToUse, string.IsNullOrEmpty(reason) ? "RP_Reason_ModPayment" : reason);
            }

            return treasuryToUse;
        }

        // ======== 国库流水账（昨日收支统计的真实数据源） ========
        public class TreasuryLogEntry : IExposable
        {
            public int day = 0;
            public int year = 0;
            public long amount = 0;
            public string reason = "";

            public TreasuryLogEntry() { }

            public TreasuryLogEntry(int day, int year, long amount, string reason)
            {
                this.day = day;
                this.year = year;
                this.amount = amount;
                this.reason = reason;
            }

            public void ExposeData()
            {
                Scribe_Values.Look(ref day, "day", 0);
                Scribe_Values.Look(ref year, "year", 0);
                Scribe_Values.Look(ref amount, "amount", 0L);
                Scribe_Values.Look(ref reason, "reason", "");
            }
        }

        private List<TreasuryLogEntry> treasuryLogs = new List<TreasuryLogEntry>();

        private void RecordTreasuryLog(long amount, string reason)
        {
            Map map = Find.AnyPlayerHomeMap;
            if (map == null) return;
            int day = GenLocalDate.DayOfYear(map);
            int year = GenLocalDate.Year(map);
            treasuryLogs.Add(new TreasuryLogEntry(day, year, amount, reason));

            // 只保留最近约 90 条，避免无限膨胀
            while (treasuryLogs.Count > 90)
            {
                treasuryLogs.RemoveAt(0);
            }
        }

        // 获取小人个人余额（int 兼容层：Rim Pawnshop 强转 (int)，保持返回类型；
        // 余额超 21 亿时截断为 int.MaxValue，全精度请用 GetBalanceLong）
        public int GetBalance(Pawn pawn)
        {
            return (int)System.Math.Min(GetBalanceLong(pawn), int.MaxValue);
        }

        // 获取小人个人余额（long 全精度）
        public long GetBalanceLong(Pawn pawn)
        {
            if (pawn == null) return 0;
            string key = pawn.ThingID;
            if (personalWallets.ContainsKey(key))
            {
                return personalWallets[key];
            }
            return 0;
        }

        // 修改小人个人余额（不记流水 - 低层调用）
        public void ModifyBalance(Pawn pawn, int amount)
        {
            ModifyBalanceCore(pawn, amount, null);
        }

        // 修改小人个人余额（带流水记录）
        // 注意：int 签名 (Pawn, int, string) 被 RimTuber / Rim Pawnshop / QuantumNet 反射锁定，必须保留
        public void ModifyBalance(Pawn pawn, int amount, string reason)
        {
            ModifyBalanceCore(pawn, amount, reason);
        }

        // long 重载（仅本模组内部大额操作使用）
        public void ModifyBalance(Pawn pawn, long amount, string reason = "")
        {
            ModifyBalanceCore(pawn, amount, reason);
        }

        // 内部统一入口：long 存储 + clamp 护栏到 [0, long.MaxValue]
        private void ModifyBalanceCore(Pawn pawn, long amount, string reason)
        {
            if (pawn == null) return;
            string key = pawn.ThingID;

            if (!personalWallets.ContainsKey(key))
            {
                personalWallets[key] = 0;
            }

            long sum = personalWallets[key] + amount;
            if (amount > 0 && sum < personalWallets[key]) sum = long.MaxValue; // 正向溢出饱和护栏
            personalWallets[key] = sum;
            if (personalWallets[key] < 0) personalWallets[key] = 0;

            // 记录流水
            if (!string.IsNullOrEmpty(reason))
            {
                RecordTransaction(pawn, amount, reason);
            }
        }

        // 仅记一条支出流水（余额已由调用方先行调整，供联动"预垫付-对账"两段式记账用）
        public void RecordWalletExpense(Pawn pawn, long amount, string reason)
        {
            if (pawn == null || amount <= 0 || string.IsNullOrEmpty(reason)) return;
            RecordTransaction(pawn, -amount, reason);
        }

        // 查询某人最近的交易流水
        public List<TransactionRecord> GetTransactions(Pawn pawn)
        {
            if (pawn == null) return new List<TransactionRecord>();
            string key = pawn.ThingID;
            if (transactionLogs.ContainsKey(key))
            {
                return transactionLogs[key];
            }
            return new List<TransactionRecord>();
        }

        // 记录一条交易（有界存储，最多 MaxTransactionPerPawn 条）
        private void RecordTransaction(Pawn pawn, long amount, string reason)
        {
            if (pawn == null) return;
            string key = pawn.ThingID;

            if (!transactionLogs.ContainsKey(key))
            {
                transactionLogs[key] = new List<TransactionRecord>();
            }

            var list = transactionLogs[key];
            // 日期统一按基地 tile 经度（任务地图与基地经度不同，各自"同一天"会错位，
            // 统一基准后个人钱包流水与日报/国库流水账的日期判定完全一致）
            Map txMap = Find.AnyPlayerHomeMap ?? pawn.MapHeld ?? Find.CurrentMap;
            if (txMap == null) return; // 无任何地图时无法记日期，跳过流水
            int currentDay = GenLocalDate.DayOfYear(txMap);
            int currentYear = GenLocalDate.Year(txMap);

            list.Insert(0, new TransactionRecord(currentDay, currentYear, amount, reason, amount > 0));

            // 最多保留 15 条
            while (list.Count > MaxTransactionPerPawn)
            {
                list.RemoveAt(list.Count - 1);
            }
        }

        // ======== 自定义类型 ========
        public void SetPawnCustomType(Pawn pawn, string type)
        {
            if (pawn == null) return;
            string key = pawn.ThingID;
            if (type == null) pawnCustomTypes.Remove(key);
            else pawnCustomTypes[key] = type;
        }

        public string GetPawnCustomType(Pawn pawn)
        {
            if (pawn == null) return null;
            string key = pawn.ThingID;
            if (pawnCustomTypes.ContainsKey(key)) return pawnCustomTypes[key];
            return null;
        }

        // ======== 借贷系统 ========
        public long GetNetFactionDebt(int factionLoadID)
        {
            long net = 0;
            foreach (LoanRecord lr in loans)
            {
                if (lr.factionKey == factionLoadID && lr.amount > 0)
                {
                    if (lr.isFromPlayer) net += lr.amount; // 玩家放出的债 (正账)
                    else net -= lr.amount; // 玩家欠的债 (负账)
                }
            }
            return net;
        }

        public void AddLoan(Faction faction, int amount, double rate)
        {
            var S = RimPayMod.settings;
            int period = (S != null && S.enableLoan && S.loanDefaultPeriod > 0) ? S.loanDefaultPeriod : 15;
            Map dateMap = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            if (dateMap == null) return;
            int day = GenLocalDate.DayOfYear(dateMap);
            int year = GenLocalDate.Year(dateMap);
            loans.Add(new LoanRecord(faction.Name, faction.loadID, amount, rate, day + period, year, true));
        }

        public void AddBorrow(Faction faction, int amount, double rate)
        {
            var S = RimPayMod.settings;
            int period = (S != null && S.enableLoan && S.loanDefaultPeriod > 0) ? S.loanDefaultPeriod : 15;
            Map dateMap = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            if (dateMap == null) return;
            int day = GenLocalDate.DayOfYear(dateMap);
            int year = GenLocalDate.Year(dateMap);
            loans.Add(new LoanRecord(faction.Name, faction.loadID, amount, rate, day + period, year, false));
            NotifyFirstLoan();
        }

        public List<LoanRecord> GetActiveLoans()
        {
            return loans.Where(l => l.amount > 0).ToList();
        }

        public void ProcessLoanInterest()
        {
            List<LoanRecord> toRemove = new List<LoanRecord>();
            Map dateMap = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            if (dateMap == null) return;
            int currentDay = GenLocalDate.DayOfYear(dateMap);
            int currentYear = GenLocalDate.Year(dateMap);

            foreach (LoanRecord lr in loans)
            {
                if (lr.amount <= 0) continue;
                if (currentYear > lr.dueYear || (currentYear == lr.dueYear && currentDay >= lr.dueDay))
                {
                    long interest = (long)(lr.amount * lr.rate);
                    if (lr.isFromPlayer)
                    {
                        // 放贷 → 收到利息
                        ModifyTreasury(interest, "RP_Reason_LendInterest");
                        Messages.Message("RP_Settle_LendInterestIn".Translate(lr.factionName, interest), MessageTypeDefOf.PositiveEvent, false);
                        lr.dueDay = currentDay + 15;
                    }
                    else
                    {
                        // 借款 → 支付利息
                        if (cloudTreasuryBalance >= interest)
                        {
                            ModifyTreasury(-interest, "RP_Reason_BorrowInterest");
                            Messages.Message("RP_Settle_LendInterestOut".Translate(lr.factionName, interest), MessageTypeDefOf.NegativeEvent, false);
                            lr.dueDay = currentDay + 15;
                        }
                        else
                        {
                            // 国库不足 → 标记坏账
                            Messages.Message("RP_Settle_LendBadDebt".Translate(lr.factionName, interest), MessageTypeDefOf.ThreatBig, false);
                            // 寻找派系并降低好感
                            Faction faction = Find.FactionManager.AllFactions.FirstOrDefault(f => f.loadID == lr.factionKey);
                            if (faction != null) faction.TryAffectGoodwillWith(Faction.OfPlayer, -15);
                            toRemove.Add(lr);
                        }
                    }
                }
            }
            foreach (LoanRecord lr in toRemove) loans.Remove(lr);
        }

        // ======== 定期存单 ========
        public enum DepositOpenResult { Ok, InvalidAmount, InvalidTerm, InsufficientFunds, LimitReached }

        // 存期 → 年化利率
        private static double GetDepositRate(int termDays)
        {
            switch (termDays)
            {
                case 15: return 0.02;
                case 30: return 0.05;
                case 60: return 0.12;
                default: return 0;
            }
        }

        public int DepositCount
        {
            get { return deposits == null ? 0 : deposits.Count; }
        }

        public List<DepositRecord> GetDeposits()
        {
            return deposits;
        }

        public DepositRecord GetDeposit(int index)
        {
            if (deposits == null || index < 0 || index >= deposits.Count) return null;
            return deposits[index];
        }

        // 锁定在存单中的总额（不计利息）
        public long DepositsLocked
        {
            get
            {
                if (deposits == null) return 0;
                long sum = 0;
                foreach (DepositRecord d in deposits) sum += d.amount;
                return sum;
            }
        }

        public DepositOpenResult OpenDeposit(long amount, int termDays)
        {
            if (amount <= 0) return DepositOpenResult.InvalidAmount;
            if (deposits != null && deposits.Count >= MaxDeposits) return DepositOpenResult.LimitReached;
            double rate = GetDepositRate(termDays);
            if (rate <= 0) return DepositOpenResult.InvalidTerm;
            if (amount > cloudTreasuryBalance) return DepositOpenResult.InsufficientFunds;

            ModifyTreasuryCore(-amount, "RP_Reason_DepositOpen");
            deposits.Add(new DepositRecord(amount, rate, termDays));
            return DepositOpenResult.Ok;
        }

        public bool WithdrawDepositEarly(int index)
        {
            DepositRecord d = GetDeposit(index);
            if (d == null) return false;
            ModifyTreasuryCore(d.amount, "RP_Reason_DepositEarly");
            deposits.Remove(d);
            Messages.Message("RP_Deposit_EarlyMsg".Translate(d.amount), MessageTypeDefOf.NegativeEvent, false);
            return true;
        }

        private void ProcessDeposits()
        {
            if (deposits == null || deposits.Count == 0) return;
            List<DepositRecord> matured = new List<DepositRecord>();
            foreach (DepositRecord d in deposits)
            {
                d.daysLeft--;
                if (d.daysLeft <= 0) matured.Add(d);
            }
            foreach (DepositRecord d in matured)
            {
                long interest = (long)(d.amount * d.rate);
                deposits.Remove(d);
                ModifyTreasuryCore(d.amount, "RP_Reason_DepositRepay");
                if (interest > 0) ModifyTreasuryCore(interest, "RP_Reason_DepositInterest");
                Messages.Message("RP_Deposit_Matured".Translate(d.amount, interest), MessageTypeDefOf.PositiveEvent, false);
            }
        }


        // ======== 国库里程碑 ========
        private static readonly long[] MilestoneThresholds = { 100000L, 1000000L, 10000000L, 100000000L, 1000000000L, 10000000000L };

        private void CheckTreasuryMilestones()
        {
            if (achievedMilestones == null) achievedMilestones = new List<string>();
            if (cloudTreasuryBalance <= 0) return;
            for (int i = 0; i < MilestoneThresholds.Length; i++)
            {
                if (cloudTreasuryBalance >= MilestoneThresholds[i] && !achievedMilestones.Contains(i.ToString()))
                {
                    achievedMilestones.Add(i.ToString());
                    string amt = MilestoneThresholds[i].ToString("N0");
                    Find.LetterStack.ReceiveLetter("RP_Milestone_LetterTitle".Translate(amt), "RP_Milestone_LetterBody".Translate(amt), LetterDefOf.PositiveEvent, (LookTargets)null);
                    TryPostRimTuberFinanceFeed("RP_Milestone_FeedTitle".Translate(amt), "RP_Milestone_FeedBody".Translate(amt), "RP_Milestone_FeedTag");
                }
            }
        }

        // ======== 财政危机（国库空置 3 天以上） ========
        private void ProcessFiscalCrisis(Map map)
        {
            if (cloudTreasuryBalance <= 0)
            {
                fiscalCrisisDays++;
                if (fiscalCrisisDays >= 3)
                {
                    bool firstLetter = !fiscalCrisisActive;
                    fiscalCrisisActive = true;
                    if (map != null && (firstLetter || (fiscalCrisisDays - 3) % 3 == 0))
                    {
                        Find.LetterStack.ReceiveLetter("RP_Crisis_LetterTitle".Translate(), "RP_Crisis_LetterBody".Translate(fiscalCrisisDays), LetterDefOf.ThreatBig, (LookTargets)null);
                    }
                    if (firstLetter)
                    {
                        TryPostRimTuberFinanceFeed("RP_Crisis_FeedTitle".Translate(), "RP_Crisis_FeedBody".Translate(fiscalCrisisDays), "RP_Crisis_FeedTag");
                    }
                    foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists)
                    {
                        if (pawn == null || pawn.Dead || pawn.Suspended || pawn.IsQuestLodger()) continue;
                        var crisisThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_FiscalCrisis");
                        if (crisisThought != null)
                            pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(crisisThought);
                    }
                }
            }
            else
            {
                if (fiscalCrisisActive)
                {
                    fiscalCrisisActive = false;
                    if (map != null)
                    {
                        foreach (Pawn pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists)
                        {
                            if (pawn == null || pawn.Dead || pawn.Suspended || pawn.IsQuestLodger()) continue;
                            var reliefThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_CrisisRelief");
                            if (reliefThought != null)
                                pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(reliefThought);
                        }
                        Find.LetterStack.ReceiveLetter("RP_Crisis_RecoveryTitle".Translate(), "RP_Crisis_RecoveryBody".Translate(), LetterDefOf.PositiveEvent, (LookTargets)null);
                    }
                }
                fiscalCrisisDays = 0;
            }
        }

        // ======== 边缘银联免费交付信标（第3天自动空投） ========

        // 免费信标送达时刻：第3天开始（每个殖民地日 = 60000 tick）
        public const int StarterBeaconDelayTicks = GenDate.TicksPerDay * 2;

        public bool StarterKitDelivered
        {
            get { return starterDelivered; }
        }

        private void ProcessStarterMission(Map map)
        {
            if (starterDelivered) return;
            if (map == null) return;
            ThingDef beaconDef = DefDatabase<ThingDef>.GetNamed("RimPayBeacon", false);
            if (beaconDef == null) return;

            // 边缘银联免费交付：不设任务门槛，第3天自动空投
            if (Find.TickManager == null || Find.TickManager.TicksGame < StarterBeaconDelayTicks) return;

            // 已有信标则无需空投（老档兼容），任务视为直接完成
            if (map.listerThings.ThingsOfDef(beaconDef).Count > 0)
            {
                starterDelivered = true;
                return;
            }

            // 空投迷你形态的信标，玩家需拾取并安装到任意位置
            Thing beacon = ThingMaker.MakeThing(beaconDef);
            Thing dropThing = beacon;
            if (beaconDef.minifiedDef != null)
            {
                var minified = (MinifiedThing)ThingMaker.MakeThing(beaconDef.minifiedDef);
                minified.InnerThing = beacon;
                dropThing = minified;
            }
            IntVec3 pos = DropCellFinder.TradeDropSpot(map);
            bool placed = GenPlace.TryPlaceThing(dropThing, pos, map, ThingPlaceMode.Near);
            if (!placed) Verse.Log.Warning("[RimPay] Starter beacon airdrop failed to place.");

            starterDelivered = true;
            Find.LetterStack.ReceiveLetter("RP_Starter_DeliveredTitle".Translate(),
                "RP_Starter_DeliveredBody".Translate(), LetterDefOf.PositiveEvent, new LookTargets(dropThing));
            TryPostRimTuberFinanceFeed("RP_Starter_FeedTitle".Translate(), "RP_Starter_FeedBody".Translate(), "RP_Starter_FeedTag");
        }

        // 引导链钩子：首次存款
        public void NotifyFirstTreasuryDeposit()
        {
            if (guideDepositHintSent) return;
            guideDepositHintSent = true;
            Find.LetterStack.ReceiveLetter("RP_Guide_DepositTitle".Translate(),
                "RP_Guide_DepositBody".Translate(), LetterDefOf.PositiveEvent, (LookTargets)null);
        }

        // 引导链钩子：首次成功发薪
        public void NotifyFirstPayday()
        {
            if (guidePaydayHintSent) return;
            guidePaydayHintSent = true;
            Find.LetterStack.ReceiveLetter("RP_Guide_PaydayTitle".Translate(),
                "RP_Guide_PaydayBody".Translate(), LetterDefOf.PositiveEvent, (LookTargets)null);
        }

        // 引导链钩子：首次借贷
        public void NotifyFirstLoan()
        {
            if (guideLoanHintSent) return;
            guideLoanHintSent = true;
            Find.LetterStack.ReceiveLetter("RP_Guide_LoanTitle".Translate(),
                "RP_Guide_LoanBody".Translate(), LetterDefOf.PositiveEvent, (LookTargets)null);
        }

        // ======== 股票系统（全行业板块 + 动态派系 + 现实/气候/科研/直播事件驱动） ========

        private struct StockTemplate
        {
            public string code;
            public string name;
            public double basePrice;
            public double volatility;
            public string category;
            public string desc;

            public StockTemplate(string code, string name, double basePrice, double volatility, string category, string desc)
            {
                this.code = code;
                this.name = name;
                this.basePrice = basePrice;
                this.volatility = volatility;
                this.category = category;
                this.desc = desc;
            }
        }

        private static readonly List<StockTemplate> CoreFixedStocks = new List<StockTemplate>
        {
            // --- 消费电子与数码科技 (Tech) ---
            new StockTemplate("$ISHN", "RP_Corp_iShen", 12.5, 0.05, "Tech", "RP_Corp_iShen_Desc"),
            new StockTemplate("$MSFT", "RP_Corp_Macrosoft", 15.0, 0.03, "Tech", "RP_Corp_Macrosoft_Desc"),
            new StockTemplate("$NOKI", "RP_Corp_Nokirim", 18.5, 0.02, "Tech", "RP_Corp_Nokirim_Desc"),
            new StockTemplate("$DAMI", "RP_Corp_DaMi", 4.5, 0.12, "Tech", "RP_Corp_DaMi_Desc"),
            new StockTemplate("$BOOS", "RP_Corp_BoosDead", 0.8, 0.25, "Tech", "RP_Corp_BoosDead_Desc"),

            // --- 文化娱乐与大众消费 (Entertainment & Food) ---
            new StockTemplate("$RIMT", "RP_Corp_Rimtendo", 8.2, 0.08, "Entertainment", "RP_Corp_Rimtendo_Desc"),
            new StockTemplate("$RONY", "RP_Corp_RONY", 7.8, 0.07, "Entertainment", "RP_Corp_RONY_Desc"),
            new StockTemplate("$STAR", "RP_Corp_StarveMe", 3.2, 0.18, "Food", "RP_Corp_StarveMe_Desc"),

            // --- 现代现实主力行业 (Agri, Ranch, ECom, Media, Sports, Medical, Arms, Mining) ---
            new StockTemplate("$AGRI", "RP_Corp_GreenSprout", 5.2, 0.10, "Agri", "RP_Corp_GreenSprout_Desc"),
            new StockTemplate("$MUFF", "RP_Corp_MuffaloCorp", 4.8, 0.11, "Ranch", "RP_Corp_MuffaloCorp_Desc"),
            new StockTemplate("$ECOM", "RP_Corp_OrbitalBay", 8.8, 0.08, "ECom", "RP_Corp_OrbitalBay_Desc"),
            new StockTemplate("$TUBR", "RP_Corp_TuberNet", 6.5, 0.15, "Media", "RP_Corp_TuberNet_Desc"),
            new StockTemplate("$NEWS", "RP_Corp_RimTribune", 7.2, 0.06, "Media", "RP_Corp_RimTribune_Desc"),
            new StockTemplate("$GLAD", "RP_Corp_ApexArena", 6.0, 0.12, "Sports", "RP_Corp_ApexArena_Desc"),
            new StockTemplate("$GLTR", "RP_Corp_GlitterPharm", 16.0, 0.06, "Medical", "RP_Corp_GlitterPharm_Desc"),
            new StockTemplate("$MEDX", "RP_Corp_MedEx", 9.5, 0.10, "Medical", "RP_Corp_MedEx_Desc"),
            new StockTemplate("$APEX", "RP_Corp_ApexArms", 14.0, 0.09, "Arms", "RP_Corp_ApexArms_Desc"),
            new StockTemplate("$PLST", "RP_Corp_PlasteelDyn", 11.0, 0.08, "Arms", "RP_Corp_PlasteelDyn_Desc"),
            new StockTemplate("$URAN", "RP_Corp_UranCorp", 13.5, 0.12, "Mining", "RP_Corp_UranCorp_Desc"),

            // --- 投机衍生基金 (Finance) ---
            new StockTemplate("$DSF", "RP_Corp_DigitalSilverFund", 10.0, 0.30, "Finance", "RP_Corp_DigitalSilverFund_Desc")
        };

        private static readonly List<StockTemplate> QuantumNetOperatorStocks = new List<StockTemplate>
        {
            new StockTemplate("$SCOM", "RP_Corp_StarCom", 12.0, 0.08, "Quantum", "RP_Corp_StarCom_Desc"),
            new StockTemplate("$NEBU", "RP_Corp_NebulaCloud", 15.5, 0.07, "Quantum", "RP_Corp_NebulaCloud_Desc"),
            new StockTemplate("$CART", "RP_Corp_CartoBoard", 7.5, 0.10, "Quantum", "RP_Corp_CartoBoard_Desc"),
            new StockTemplate("$BAZR", "RP_Corp_CyberBazaar", 9.0, 0.09, "Quantum", "RP_Corp_CyberBazaar_Desc"),
            new StockTemplate("$SCAN", "RP_Corp_MineScan", 11.0, 0.08, "Quantum", "RP_Corp_MineScan_Desc")
        };

        public void InitializeStocks()
        {
            if (stocksInitialized && stocks != null && stocks.Count > 0)
            {
                EnsureAllStocksPresent(force: true);
                return;
            }
            stocksInitialized = true;
            if (stocks == null) stocks = new List<StockData>();
            stocks.Clear();
            EnsureAllStocksPresent(force: true);
        }

        // 节流：GetStockPrices 会被证券界面每帧调用，Ensure 全量扫描 O(n²) 且遍历派系，
        // 非强制时每 2500 tick（约 40 秒）才真正扫描一次，避免每帧开销。
        private int lastStockEnsureTick = -999999;

        public void EnsureAllStocksPresent(bool force = false)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (!force && now - lastStockEnsureTick < 2500) return;
            lastStockEnsureTick = now;

            if (stocks == null) stocks = new List<StockData>();

            // 1. 检查核心固定股票
            foreach (var t in CoreFixedStocks)
            {
                double vol = (t.code == "$DSF") ? (RimPayMod.settings?.stocksFundVolatility ?? 0.30f) : t.volatility;
                var existing = stocks.FirstOrDefault(s => s.code == t.code);
                if (existing == null)
                {
                    stocks.Add(CreateStock(t.code, t.name, t.basePrice, vol, t.category, -1, t.desc));
                }
                else
                {
                    if (string.IsNullOrEmpty(existing.category)) existing.category = t.category;
                    if (string.IsNullOrEmpty(existing.desc)) existing.desc = t.desc;
                    if (existing.dividendYield <= 0) existing.dividendYield = GetDividendYieldForCategory(existing.category);
                }
            }

            // 2. 若安装量子网络，检查运营商股票
            if (IsQuantumNetActive())
            {
                foreach (var t in QuantumNetOperatorStocks)
                {
                    var existing = stocks.FirstOrDefault(s => s.code == t.code);
                    if (existing == null)
                    {
                        stocks.Add(CreateStock(t.code, t.name, t.basePrice, t.volatility, t.category, -1, t.desc));
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(existing.category)) existing.category = t.category;
                        if (string.IsNullOrEmpty(existing.desc)) existing.desc = t.desc;
                        if (existing.dividendYield <= 0) existing.dividendYield = GetDividendYieldForCategory(existing.category);
                    }
                }
            }

            // 3. 动态派系股票
            if (Find.FactionManager != null)
            {
                foreach (Faction f in Find.FactionManager.AllFactionsVisible)
                {
                    if (f.IsPlayer || f.temporary) continue;
                    string code = "$" + (f.Name.Length >= 3 ? f.Name.Substring(0, 3).ToUpper() : f.Name.ToUpper());
                    var existing = stocks.FirstOrDefault(s => s.code == code || s.factionLoadID == f.loadID);
                    if (existing == null)
                    {
                        double basePrice = (f.def.techLevel == TechLevel.Animal ? 0.5 : f.def.techLevel == TechLevel.Neolithic ? 1.0 : f.def.techLevel == TechLevel.Medieval ? 2.0 : f.def.techLevel == TechLevel.Industrial ? 4.0 : f.def.techLevel == TechLevel.Spacer ? 8.0 : f.def.techLevel == TechLevel.Ultra ? 12.0 : 16.0);
                        double vol = 0.08 + (double)f.def.techLevel * 0.01;
                        stocks.Add(CreateStock(code, f.Name, basePrice, vol, "Faction", f.loadID, "RP_Corp_Faction_Desc".Translate(f.Name, f.def.techLevel.ToString())));
                    }
                    else
                    {
                        existing.factionLoadID = f.loadID;
                        existing.category = "Faction";
                    }
                }
            }
        }

        private static readonly Dictionary<string, double> DividendYieldByCategory = new Dictionary<string, double>
        {
            // 每期股息率，均低于存单利率(15天2%)，保持无风险收益上限
            { "Finance", 0.008 },
            { "Food", 0.008 },
            { "Agri", 0.008 },
            { "Mining", 0.008 },
            { "Media", 0.005 },
            { "Sports", 0.005 },
            { "ECom", 0.005 },
            { "Entertainment", 0.005 },
            { "Tech", 0.003 },
            { "Arms", 0.003 },
            { "Medical", 0.003 },
            { "Ranch", 0.003 }
            // Quantum 和 Faction 默认 0，纯成长股不分红
        };

        private static double GetDividendYieldForCategory(string category)
        {
            double yield;
            return DividendYieldByCategory.TryGetValue(category ?? "", out yield) ? yield : 0.0;
        }

        // 创建股票并预生成一段初始历史价格 (蜡烛K线图)
        private static StockData CreateStock(string code, string name, double basePrice, double volatility, string category = "Tech", int factionLoadID = -1, string desc = "")
        {
            StockData s = new StockData(code, name, basePrice, volatility, category, factionLoadID, desc);
            s.dividendYield = GetDividendYieldForCategory(category);
            s.dividendDaysLeft = 15;
            float prevClose = (float)basePrice;
            int genDays = RimPayMod.settings?.stockHistoryDays > 0 ? RimPayMod.settings.stockHistoryDays : 15;
            for (int i = 0; i < genDays; i++)
            {
                float open = prevClose;
                float change = (float)((Rand.Value * 2.0 - 1.0) * volatility * 0.5);
                float close = open * (1f + change);
                if (close < 0.1f) close = 0.1f;
                float high = Mathf.Max(open, close) + (float)(Rand.Value * open * volatility * 0.3);
                float low = Mathf.Min(open, close) - (float)(Rand.Value * open * volatility * 0.3);
                if (low < 0.05f) low = 0.05f;

                s.priceHistory.Add(new StockBar(open, high, low, close));
                prevClose = close;
            }
            s.price = s.priceHistory[s.priceHistory.Count - 1].close;
            return s;
        }


        public List<StockData> GetStockPrices()
        {
            if (stocks == null || stocks.Count == 0)
            {
                stocksInitialized = false;
                InitializeStocks();
            }

            EnsureAllStocksPresent();

            // 额外保险 (自愈机制)：如果任何股票的价格历史损坏、为空或不足 15 天
            // 立刻在内存中为其虚拟补充生成完整的 15 天 K线，确保任何新老存档都能立刻看到完美的大盘
            foreach (StockData s in stocks)
            {
                if (s.priceHistory == null || s.priceHistory.Count < 15)
                {
                    RegenerateHistoryFor(s);
                }
            }

            return stocks;
        }

        private void RegenerateHistoryFor(StockData s)
        {
            if (s.priceHistory == null)
            {
                s.priceHistory = new List<StockBar>();
            }
            s.priceHistory.Clear();

            float prevClose = (float)s.price;
            // 倒推生成历史 (确保最后一天价格刚好等于当前真实价格)
            int regenDays = RimPayMod.settings?.stockHistoryDays > 0 ? RimPayMod.settings.stockHistoryDays : 15;
            for (int i = 0; i < regenDays; i++)
            {
                float open = prevClose;
                float change = (float)((Rand.Value * 2.0 - 1.0) * s.volatility * 0.5);
                float close = open * (1f + change);
                if (close < 0.1f) close = 0.1f;
                float high = Mathf.Max(open, close) + (float)(Rand.Value * open * s.volatility * 0.3);
                float low = Mathf.Min(open, close) - (float)(Rand.Value * open * s.volatility * 0.3);
                if (low < 0.05f) low = 0.05f;

                s.priceHistory.Add(new StockBar(open, high, low, close));
                prevClose = close;
            }
            s.price = s.priceHistory[s.priceHistory.Count - 1].close;
        }

        // ======== 外部事件通知接口 ========
        public void NotifyResearchFinished(ResearchProjectDef proj)
        {
            if (proj == null) return;
            string tag = (proj.defName ?? "").ToLowerInvariant();
            if (!recentResearchTags.Contains(tag)) recentResearchTags.Add(tag);
        }

        public void NotifyRaidStarted(int factionLoadID)
        {
            if (factionLoadID >= 0 && !recentRaidFactionIDs.Contains(factionLoadID))
            {
                recentRaidFactionIDs.Add(factionLoadID);
            }
        }

        public void NotifyBigTrade(int factionLoadID, int silverAmount)
        {
            if (factionLoadID < 0 || silverAmount <= 0) return;
            if (!recentBigTradeFactions.ContainsKey(factionLoadID)) recentBigTradeFactions[factionLoadID] = 0;
            recentBigTradeFactions[factionLoadID] += silverAmount;
        }

        private bool HasRecentResearchMatch(params string[] keywords)
        {
            if (recentResearchTags == null || recentResearchTags.Count == 0) return false;
            foreach (var tag in recentResearchTags)
            {
                foreach (var kw in keywords)
                {
                    if (tag.Contains(kw)) return true;
                }
            }
            return false;
        }

        private static bool IsConditionActive(Map map, string defName)
        {
            if (map?.gameConditionManager == null) return false;
            var def = DefDatabase<GameConditionDef>.GetNamedSilentFail(defName);
            return def != null && map.gameConditionManager.ConditionIsActive(def);
        }

        private static bool IsRimTuberActive()
        {
            return ModLister.GetActiveModWithIdentifier("maiya.rimtuber", true) != null ||
                   ModLister.GetActiveModWithIdentifier("maiya.rimtuber_steam", true) != null;
        }

        private static bool CheckRimTuberLiveStatus(out bool isSelling, out float heat)
        {
            isSelling = false;
            heat = 0f;
            if (!IsRimTuberActive()) return false;
            try
            {
                var asm = System.AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RimTuber");
                if (asm == null) return false;
                var apiType = asm.GetType("RimTuber.RimTuberAPI");
                if (apiType == null) return false;
                var isLiveMethod = apiType.GetMethod("IsLive", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (isLiveMethod != null && (bool)isLiveMethod.Invoke(null, null))
                {
                    var heatMethod = apiType.GetMethod("GetHeatLevel", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (heatMethod != null) heat = (float)heatMethod.Invoke(null, null);

                    var salesType = asm.GetType("RimTuber.LivestreamSalesManager");
                    if (salesType != null)
                    {
                        var instProp = salesType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                        var inst = instProp?.GetValue(null, null);
                        if (inst != null)
                        {
                            var isSellingField = salesType.GetField("isSelling", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                            if (isSellingField != null) isSelling = (bool)isSellingField.GetValue(inst);
                        }
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool IsQuantumNetActive()
        {
            return ModLister.GetActiveModWithIdentifier("maiya.RimDigitalLife.QuantumNet", true) != null ||
                   ModLister.GetActiveModWithIdentifier("maiya.RimDigitalLife.QuantumNet_steam", true) != null ||
                   ModLister.GetActiveModWithIdentifier("chezhou.RimDigitalLife.QuantumNet", true) != null;
        }

        private static bool CheckQuantumNetEvent(string eventId)
        {
            if (!IsQuantumNetActive()) return false;
            try
            {
                var asm = System.AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RimDigitalLife_QuantumNet");
                if (asm == null) return false;
                var mgrType = asm.GetType("RimDigitalLife_QuantumNet.NetworkEventManager");
                if (mgrType == null) return false;
                var isEventMethod = mgrType.GetMethod("IsEventActive", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (isEventMethod != null)
                {
                    return (bool)isEventMethod.Invoke(null, new object[] { eventId });
                }
            }
            catch { }
            return false;
        }

        public void UpdateStockPrices()
        {
            int currentTick = Find.TickManager.TicksGame;
            int interval = RimPayMod.settings?.stockPriceUpdateTicks > 0 ? RimPayMod.settings.stockPriceUpdateTicks : 60000;
            if (currentTick - lastStockUpdateTick < interval) return;
            lastStockUpdateTick = currentTick;

            // 与股价更新联动：股价刷新时同时检查是否需要重新请求 AI（由刷新间隔控制频率）
            if (RimPayMod.settings?.enableEconomyAI ?? false)
            {
                RimPayAIProvider.RequestDailyEconomyIfNeeded();
            }

            if (!stocksInitialized) InitializeStocks();
            EnsureAllStocksPresent();

            // 1. AI 市场情绪影响当日涨跌方向（bull 普涨 / bear 普跌 / neutral 随机）
            float toneBias = 0f;
            if (RimPayMod.settings?.enableEconomyAI ?? false)
            {
                if (RimPayAIProvider.marketTone == "bull") toneBias = 0.20f;
                else if (RimPayAIProvider.marketTone == "bear") toneBias = -0.20f;
            }

            // 2. 宏观事件额外影响：崩盘强烈下压且波动加剧，繁荣强烈上推
            float macroBias = 0f;
            float macroVolMult = 1f;
            if (activeMacroEvent == "market_crash") { macroBias = -0.35f; macroVolMult = 1.5f; }
            else if (activeMacroEvent == "tech_boom") { macroBias = 0.28f; macroVolMult = 1.2f; }

            // 3. 探测全球气候与天灾环境
            Map map = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
            bool hasHeatWave = IsConditionActive(map, "HeatWave");
            bool hasColdSnap = IsConditionActive(map, "ColdSnap");
            bool hasSolarFlare = IsConditionActive(map, "SolarFlare");
            bool hasVolcanicWinter = IsConditionActive(map, "VolcanicWinter") || IsConditionActive(map, "ToxicFallout");

            // 4. 探测 RimTuber 直播状态
            bool isTuberLive = CheckRimTuberLiveStatus(out bool isSelling, out float tuberHeat);

            // 5. 遍历计算每只股票的新价格
            foreach (StockData s in stocks)
            {
                float specificBias = 0f;
                float stockVolMult = macroVolMult;
                Faction f = s.IsFactionStock ? Find.FactionManager?.AllFactions?.FirstOrDefault(x => x.loadID == s.factionLoadID) : null;

                // --- 派系股票联动 ---
                if (s.IsFactionStock)
                {
                    if (f != null)
                    {
                        // 外交好感度影响
                        float goodwill = f.PlayerGoodwill;
                        if (goodwill >= 75) specificBias += 0.08f; // 盟友溢价
                        else if (goodwill >= 20) specificBias += 0.04f;
                        else if (goodwill < 0)
                        {
                            specificBias -= 0.06f;
                            stockVolMult *= 1.25f;
                        }

                        // 近期发动袭击：战败重创
                        if (recentRaidFactionIDs.Contains(f.loadID))
                        {
                            specificBias -= 0.12f;
                            stockVolMult *= 1.4f;
                        }

                        // 近期大宗贸易提振
                        if (recentBigTradeFactions.ContainsKey(f.loadID) && recentBigTradeFactions[f.loadID] >= 2000)
                        {
                            specificBias += 0.07f;
                        }
                    }
                }
                else
                {
                    // --- 行业股票现实/事件联动 ---
                    switch (s.category)
                    {
                        case "Agri": // 绿芽农业
                            if (hasHeatWave || hasVolcanicWinter) specificBias -= 0.10f; // 干旱大灾
                            if (HasRecentResearchMatch("hydroponics", "agriculture", "tree", "plant")) specificBias += 0.10f;
                            break;

                        case "Ranch": // 耗牛畜牧
                            if (hasColdSnap) specificBias += 0.08f; // 严寒保暖需求
                            if (hasVolcanicWinter) specificBias -= 0.08f;
                            break;

                        case "Food": // StarveMe 应急合成食品
                            if (hasHeatWave || hasVolcanicWinter) specificBias += 0.12f; // 大饥荒推高应急食品需求！
                            break;

                        case "Medical": // 闪耀制药 / MedEx生物
                            if (HasRecentResearchMatch("medicine", "bionics", "prosthetics", "xenogerm", "gene", "vital")) specificBias += 0.12f;
                            break;

                        case "Arms": // 顶峰军工 / 玻璃钢重工
                            if (recentRaidFactionIDs.Count > 0)
                            {
                                specificBias += 0.10f; // 战事爆发拉动军火采购
                                stockVolMult *= 1.3f;
                            }
                            if (HasRecentResearchMatch("gun", "armor", "mortar", "turret", "precision", "charge", "defense")) specificBias += 0.10f;
                            break;

                        case "Mining": // 泛星系铀能
                            if (hasSolarFlare) specificBias -= 0.08f;
                            if (HasRecentResearchMatch("deepdrill", "geothermal", "nuclear", "energy")) specificBias += 0.11f;
                            break;

                        case "Tech": // iShen, 微硬, 诺基林, 大米等
                            if (hasSolarFlare) specificBias -= 0.09f;
                            if (HasRecentResearchMatch("microelectronics", "fabrication", "shield", "computer", "digital", "battery")) specificBias += 0.09f;
                            if (isSelling && (s.code == "$DAMI" || s.code == "$ISHN")) specificBias += 0.08f; // 带货热销
                            break;

                        case "Entertainment": // 任天缘, 缘尼
                            if (isTuberLive) specificBias += 0.05f;
                            break;

                        case "ECom": // 轨道淘客电商
                            if (isSelling) specificBias += 0.10f; // 直播带货直接利好电商
                            if (CheckQuantumNetEvent("cyber_sale")) specificBias += 0.12f;
                            break;

                        case "Media": // 块茎传媒, 先驱报
                            if (isTuberLive)
                            {
                                specificBias += 0.06f;
                                if (tuberHeat > 0.4f) stockVolMult *= 1.4f; // 弹幕热度高推升传媒投机
                            }
                            break;

                        case "Sports": // 巅峰竞技
                            if (hasHeatWave || hasVolcanicWinter) specificBias -= 0.06f;
                            break;

                        case "Quantum": // 量子网络运营商股票
                            if (CheckQuantumNetEvent("starlink_storm") && s.code == "$SCOM") { specificBias -= 0.15f; stockVolMult *= 1.5f; }
                            if (CheckQuantumNetEvent("cyber_sale") && s.code == "$BAZR") specificBias += 0.12f;
                            if (CheckQuantumNetEvent("minescan_calib") && s.code == "$SCAN") specificBias += 0.10f;
                            if (CheckQuantumNetEvent("network_congested") && s.code == "$NEBU") specificBias -= 0.07f;
                            break;

                        case "Finance": // $DSF 杠杆基金
                            if (isTuberLive && tuberHeat > 0.5f) stockVolMult *= 1.6f; // 散户游资狂热炒作
                            break;
                    }
                }

                // 6. 随机机构做空与游资拉盘事件（极低概率发生微小突发冲击）
                bool wasShock = false;
                if (Rand.Chance(0.04f))
                {
                    wasShock = true;
                    bool isLong = Rand.Bool;
                    specificBias += isLong ? Rand.Range(0.08f, 0.14f) : Rand.Range(-0.14f, -0.08f);
                    stockVolMult *= 1.3f;
                }

                // 综合偏置（折中力度控制在 ±0.25 范围以内）
                float combinedBias = Mathf.Clamp((toneBias + macroBias) * 0.5f + specificBias, -0.25f, 0.25f);
                float open = (float)s.price;
                double change = (Rand.Value * 2.0 - 1.0) * s.volatility * stockVolMult + combinedBias * s.volatility;
                float close = open * (1f + (float)change);
                if (close < 0.1f) close = 0.1f;
                float high = Mathf.Max(open, close) + (float)(Rand.Value * open * s.volatility * 0.3);
                float low = Mathf.Min(open, close) - (float)(Rand.Value * open * s.volatility * 0.3);
                if (low < 0.05f) low = 0.05f;

                s.price = close;
                s.changePercent = change * 100.0;

                // 记录历史价格 K 线
                int historyDays = RimPayMod.settings?.stockHistoryDays > 0 ? RimPayMod.settings.stockHistoryDays : 15;
                s.priceHistory.Add(new StockBar(open, high, low, close));
                while (s.priceHistory.Count > historyDays)
                {
                    s.priceHistory.RemoveAt(0);
                }

                // 7. 动态生成并记录该股票今日现实级财经新闻简讯
                int day = map != null ? GenLocalDate.DayOfYear(map) : 1;
                int year = map != null ? GenLocalDate.Year(map) : 5500;
                string headline = GenerateStockNewsHeadline(s, s.changePercent, map, hasHeatWave, hasColdSnap, hasSolarFlare, hasVolcanicWinter, isSelling, isTuberLive, tuberHeat, f, specificBias, wasShock);
                s.lastHeadline = headline;
                string signTag = s.changePercent >= 0 ? (string)"RP_News_SignUp".Translate() : (string)"RP_News_SignDown".Translate();
                string signNum = s.changePercent >= 0 ? "+" : "";
                if (s.recentNews == null) s.recentNews = new List<string>();
                s.recentNews.Insert(0, "RP_News_HistoryLine".Translate(year, day, signTag, signNum + s.changePercent.ToString("F1"), (string)headline.Translate()));
                while (s.recentNews.Count > 5) s.recentNews.RemoveAt(s.recentNews.Count - 1);
            }

            // RimTuber 动态墙联动：若有股票单日剧烈异动（>=18%），发热搜卡片
            var topStock = stocks.OrderByDescending(x => Mathf.Abs((float)x.changePercent)).FirstOrDefault();
            if (topStock != null && Mathf.Abs((float)topStock.changePercent) >= 18f)
            {
                string sign = topStock.changePercent >= 0 ? "+" : "";
                string action = topStock.changePercent >= 0 ? "RP_Tuber_Surge".Translate() : "RP_Tuber_FlashCrash".Translate();
                string newsDetail = !string.IsNullOrEmpty(topStock.lastHeadline) ? (string)topStock.lastHeadline.Translate() : (string)"RP_News_VolatileDefault".Translate();
                TryPostRimTuberFinanceFeed("RP_Tuber_MarketAlert".Translate(topStock.code, action, sign + topStock.changePercent.ToString("F1")),
                    "RP_Tuber_MarketAlertBody".Translate(newsDetail, topStock.price.ToString("F2")), "RP_Tuber_MarketTag");
            }

            // 更新周期结束：重置近期短期事件缓存，准备下一周期
            recentResearchTags.Clear();
            recentRaidFactionIDs.Clear();
            recentBigTradeFactions.Clear();
        }

        // ======== 现实级生动财经新闻生成器 ========
        private string GenerateStockNewsHeadline(StockData s, double changePct, Map map,
            bool hasHeatWave, bool hasColdSnap, bool hasSolarFlare, bool hasVolcanicWinter,
            bool isSelling, bool isTuberLive, float tuberHeat, Faction f, float specificBias, bool wasShock)
        {
            bool isUp = changePct >= 0;

            // 1. 突发机构做空与游资扫货
            if (wasShock)
            {
                if (isUp)
                    return "RP_News_ShockBuy";
                else
                    return "RP_News_ShockShort";
            }

            // 2. 派系股票
            if (s.IsFactionStock)
            {
                if (f != null && recentRaidFactionIDs.Contains(f.loadID))
                {
                    return "RP_News_Faction_1";
                }
                if (f != null && recentBigTradeFactions.ContainsKey(f.loadID) && recentBigTradeFactions[f.loadID] >= 2000)
                {
                    return "RP_News_Faction_2";
                }
                if (f != null)
                {
                    if (f.PlayerGoodwill >= 75)
                        return "RP_News_Faction_3";
                    if (f.PlayerGoodwill < 0)
                        return isUp ? "RP_News_Faction_4" : "RP_News_Faction_5";
                }
                return isUp ? "RP_News_Faction_6" : "RP_News_Faction_7";
            }

            // 3. 行业股票
            switch (s.category)
            {
                case "Agri":
                    if (hasHeatWave || hasVolcanicWinter)
                        return "RP_News_Agri_1";
                    if (HasRecentResearchMatch("hydroponics", "agriculture", "tree", "plant"))
                        return "RP_News_Agri_2";
                    return isUp ? "RP_News_Agri_3" : "RP_News_Agri_4";

                case "Ranch":
                    if (hasColdSnap)
                        return "RP_News_Ranch_1";
                    if (hasVolcanicWinter)
                        return "RP_News_Ranch_2";
                    return isUp ? "RP_News_Ranch_3" : "RP_News_Ranch_4";

                case "Food":
                    if (hasHeatWave || hasVolcanicWinter)
                        return "RP_News_Food_1";
                    return isUp ? "RP_News_Food_2" : "RP_News_Food_3";

                case "Medical":
                    if (HasRecentResearchMatch("medicine", "bionics", "prosthetics", "xenogerm", "gene", "vital"))
                        return "RP_News_Medical_1";
                    return isUp ? "RP_News_Medical_2" : "RP_News_Medical_3";

                case "Arms":
                    if (recentRaidFactionIDs.Count > 0)
                        return "RP_News_Arms_1";
                    if (HasRecentResearchMatch("gun", "armor", "mortar", "turret", "precision", "charge", "defense"))
                        return "RP_News_Arms_2";
                    return isUp ? "RP_News_Arms_3" : "RP_News_Arms_4";

                case "Mining":
                    if (hasSolarFlare)
                        return "RP_News_Mining_1";
                    if (HasRecentResearchMatch("deepdrill", "geothermal", "nuclear", "energy"))
                        return "RP_News_Mining_2";
                    return isUp ? "RP_News_Mining_3" : "RP_News_Mining_4";

                case "Tech":
                    if (hasSolarFlare)
                        return "RP_News_Tech_1";
                    if (HasRecentResearchMatch("microelectronics", "fabrication", "shield", "computer", "digital", "battery"))
                        return "RP_News_Tech_2";
                    if (s.code == "$BOOS")
                        return isUp ? "RP_News_Tech_3" : "RP_News_Tech_4";
                    if (s.code == "$DAMI")
                        return isSelling ? "RP_News_Tech_5" : (isUp ? "RP_News_Tech_6" : "RP_News_Tech_7");
                    if (s.code == "$ISHN")
                        return isSelling ? "RP_News_Tech_8" : (isUp ? "RP_News_Tech_9" : "RP_News_Tech_10");
                    return isUp ? "RP_News_Tech_11" : "RP_News_Tech_12";

                case "Entertainment":
                    if (isTuberLive)
                        return "RP_News_Ent_1";
                    return isUp ? "RP_News_Ent_2" : "RP_News_Ent_3";

                case "ECom":
                    if (isSelling)
                        return "RP_News_ECom_1";
                    if (CheckQuantumNetEvent("cyber_sale"))
                        return "RP_News_ECom_2";
                    return isUp ? "RP_News_ECom_3" : "RP_News_ECom_4";

                case "Media":
                    if (isTuberLive && tuberHeat > 0.4f)
                        return "RP_News_Media_1";
                    return isUp ? "RP_News_Media_2" : "RP_News_Media_3";

                case "Sports":
                    return isUp ? "RP_News_Sports_1" : "RP_News_Sports_2";

                case "Quantum":
                    if (CheckQuantumNetEvent("starlink_storm") && s.code == "$SCOM")
                        return "RP_News_Quantum_1";
                    if (CheckQuantumNetEvent("cyber_sale") && s.code == "$BAZR")
                        return "RP_News_Quantum_2";
                    if (CheckQuantumNetEvent("minescan_calib") && s.code == "$SCAN")
                        return "RP_News_Quantum_3";
                    if (CheckQuantumNetEvent("network_congested") && s.code == "$NEBU")
                        return "RP_News_Quantum_4";
                    return isUp ? "RP_News_Quantum_5" : "RP_News_Quantum_6";

                case "Finance":
                    return isUp ? "RP_News_Finance_1" : "RP_News_Finance_2";
            }

            return isUp ? "RP_News_General_1" : "RP_News_General_2";
        }

        // 国库持仓
        public long GetStockHeld(string code)
        {
            return treasuryStockHoldings.ContainsKey(code) ? treasuryStockHoldings[code] : 0;
        }

        public void BuyStock(string code, long shares, double price)
        {
            if (!treasuryStockHoldings.ContainsKey(code)) treasuryStockHoldings[code] = 0;
            treasuryStockHoldings[code] += shares;
            if (!treasuryStockCost.ContainsKey(code)) treasuryStockCost[code] = 0.0;
            treasuryStockCost[code] += shares * price;
        }

        public void SellStock(string code, long shares, double price)
        {
            if (!treasuryStockHoldings.ContainsKey(code)) treasuryStockHoldings[code] = 0;
            long heldBefore = treasuryStockHoldings[code];
            treasuryStockHoldings[code] -= shares;
            if (treasuryStockHoldings[code] < 0) treasuryStockHoldings[code] = 0;

            // 按比例冲减成本
            if (!treasuryStockCost.ContainsKey(code)) treasuryStockCost[code] = 0.0;
            if (heldBefore > 0)
            {
                double ratio = (double)System.Math.Min(shares, heldBefore) / heldBefore;
                treasuryStockCost[code] -= treasuryStockCost[code] * ratio;
                if (treasuryStockCost[code] < 0) treasuryStockCost[code] = 0.0;
            }
        }

        // 国库某支股票的持仓盈亏（正=盈利，负=亏损）
        public long GetStockProfit(string code)
        {
            long held = GetStockHeld(code);
            if (held <= 0) return 0;
            StockData s = stocks?.FirstOrDefault(x => x.code == code);
            if (s == null) return 0;
            double marketValue = held * s.price;
            double cost = treasuryStockCost.ContainsKey(code) ? treasuryStockCost[code] : 0.0;
            double dividends = treasuryStockDividends.ContainsKey(code) ? treasuryStockDividends[code] : 0.0;
            // 含累计股息：避免除息日股价下调被误认为亏损
            return (long)(marketValue + dividends - cost);
        }

// ======== 股票股息（除息制） ========
        public void ProcessStockDividends()
        {
            if (stocks == null || stocks.Count == 0) return;
            foreach (StockData s in stocks)
            {
                if (s.dividendYield <= 0) continue;
                if (s.dividendDaysLeft > 0) { s.dividendDaysLeft--; continue; }

                long held = GetStockHeld(s.code);
                if (held > 0)
                {
                    long total = (long)System.Math.Round(held * s.price * s.dividendYield);
                    if (total > 0)
                    {
                        if (!treasuryStockDividends.ContainsKey(s.code)) treasuryStockDividends[s.code] = 0;
                        treasuryStockDividends[s.code] += total;
                        ModifyTreasuryCore(total, "RP_Reason_StockDividend");
                    }
                }

                float perShare = (float)(s.price * s.dividendYield);
                if (perShare > 0f && s.priceHistory != null && s.priceHistory.Count > 0)
                {
                    StockBar last = s.priceHistory[s.priceHistory.Count - 1];
                    float newClose = Mathf.Max(0.01f, last.close - perShare);
                    float newHigh = Mathf.Max(Mathf.Max(last.open, newClose), last.high - perShare);
                    float newLow = Mathf.Max(0.01f, Mathf.Min(Mathf.Min(last.open, newClose), last.low - perShare));
                    s.priceHistory[s.priceHistory.Count - 1] = new StockBar(last.open, newHigh, newLow, newClose);
                }
                s.price = System.Math.Max(0.01, s.price - perShare);
                s.dividendDaysLeft = 15;
            }
        }

        // 国库某支股票累计已收股息
        public long GetStockDividend(string code)
        {
            return treasuryStockDividends.ContainsKey(code) ? treasuryStockDividends[code] : 0;
        }

        // 小人自动炒股
        public void ProcessPawnAutoTrading()
        {
            if (!stocksInitialized) InitializeStocks();
            UpdateStockPrices();

            Map map = Find.AnyPlayerHomeMap;
            if (map == null) return;

            // 每日炒股战报上墙限流（避免一次结算刷屏）
            int tradeDay = GenLocalDate.DayOfYear(map);
            if (lastTradeNewsDay != tradeDay) { lastTradeNewsDay = tradeDay; tradeNewsToday = 0; }

            foreach (Pawn pawn in map.mapPawns.FreeColonists)
            {
                if (pawn.Dead) continue;
                var S_trade = RimPayMod.settings;
                if (S_trade == null || !S_trade.enablePawnTrading) return;

                int balance = GetBalance(pawn);
                if (balance < S_trade.pawnTradeMinBalance) continue;
                if (pawn.needs?.mood?.CurLevelPercentage < S_trade.pawnTradeMoodRequirement) continue;

                // 性格影响
                bool isGreedy = pawn.story?.traits?.HasTrait(TraitDefOf.Greedy) ?? false;
                bool isRisky = pawn.story?.traits?.HasTrait(TraitDefOf.Bloodlust) ?? false;
                bool isCareful = !isGreedy && !isRisky;
                int skill = pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;

                // 选择一个高波动或低波动股票
                List<StockData> candidates = new List<StockData>();
                foreach (StockData s in stocks)
                {
                    if (isGreedy || isRisky) { if (s.volatility > 0.1) candidates.Add(s); }
                    else if (isCareful) { if (s.volatility < 0.08) candidates.Add(s); }
                    else candidates.Add(s);
                }
                if (candidates.Count == 0) candidates = stocks;

                StockData target = candidates[Rand.Range(0, candidates.Count)];
                int investAmt = Mathf.Min((int)(balance * S_trade.pawnTradeInvestRatio), S_trade.pawnTradeInvestCap);
                if (investAmt < 10) continue;

                int shares = Mathf.Max(1, (int)(investAmt / target.price));
                double cost = shares * target.price;
                int intCost = Mathf.RoundToInt((float)cost);

                if (intCost <= 0) continue;

                // 技能命中率
                float hitChance = S_trade.pawnTradeBaseHitChance + skill * S_trade.pawnTradeHitPerSkill;
                bool positive = Rand.Value < hitChance;
                double change = (positive ? 1.0 : -1.0) * target.volatility * 0.5f;
                double profitPerShare = target.price * change;
                int totalProfit = Mathf.RoundToInt((float)(shares * profitPerShare));

                if (totalProfit > 0)
                {
                    // 赚钱
                    ModifyBalance(pawn, totalProfit, "RP_Reason_TradeProfit");
                    var profitThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_Profit");
                    if (profitThought != null)
                        pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(profitThought);
                    if (totalProfit > S_trade.pawnTradeRimTalkThreshold && RimTalkBridge.IsRimTalkAvailable)
                    {
                        string msg = $"嗨！我买的 {target.code} ({target.name.Translate()}) 今天涨了，赚了 {totalProfit} @银！运气不错！";
                        RimTalkBridge.TriggerDialogue(pawn, pawn, "炒股收益", msg, false, AssistantPersona.Rimi);
                    }
                    if (totalProfit >= 100 && tradeNewsToday < 2)
                    {
                        tradeNewsToday++;
                        TryPostRimTuberFinanceFeed("RP_Tuber_StockGodTitle".Translate(pawn.LabelShort),
                            "RP_Tuber_StockGodBody".Translate(pawn.LabelShort, target.code, (string)target.name.Translate(), totalProfit), "RP_Tuber_StockGodTag");
                    }
                }
                else if (totalProfit < 0)
                {
                    // 亏钱
                    int loss = -totalProfit;
                    ModifyBalance(pawn, -loss, "RP_Reason_TradeLoss");
                    var lossThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("RimDigital_Loss");
                    if (lossThought != null)
                        pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(lossThought);
                    if (loss > S_trade.pawnTradeRimTalkThreshold && RimTalkBridge.IsRimTalkAvailable)
                    {
                        string msg = $"唉...买的 {target.code} ({target.name.Translate()}) 跌了，亏了 {loss} @银...再也不信了！";
                        RimTalkBridge.TriggerDialogue(pawn, pawn, "炒股亏损", msg, false, AssistantPersona.Sirim);
                    }
                    if (loss >= 100 && tradeNewsToday < 2)
                    {
                        tradeNewsToday++;
                        TryPostRimTuberFinanceFeed("RP_Tuber_RooftopTitle".Translate(pawn.LabelShort),
                            "RP_Tuber_RooftopBody".Translate(pawn.LabelShort, target.code, (string)target.name.Translate(), loss), "RP_Tuber_RooftopTag");
                    }
                }
            }
        }

        // ======== 每日国库收支汇总 ========
        public string GetDailyTreasurySummary(int day, int year)
        {
            // 从国库流水账汇总（真实记录国库每一笔收支）
            long income = 0, expense = 0;
            Dictionary<string, long> incomeByReason = new Dictionary<string, long>();
            Dictionary<string, long> expenseByReason = new Dictionary<string, long>();

            foreach (TreasuryLogEntry e in treasuryLogs)
            {
                if (e.day != day || e.year != year) continue;
                if (e.amount > 0)
                {
                    income += e.amount;
                    if (!incomeByReason.ContainsKey(e.reason)) incomeByReason[e.reason] = 0;
                    incomeByReason[e.reason] += e.amount;
                }
                else
                {
                    expense += -e.amount;
                    if (!expenseByReason.ContainsKey(e.reason)) expenseByReason[e.reason] = 0;
                    expenseByReason[e.reason] += -e.amount;
                }
            }

            string incomeStr = income > 0 ? string.Join(" | ", incomeByReason.Select(kv => $"{(kv.Key.NullOrEmpty() ? kv.Key : (string)kv.Key.Translate())}+{kv.Value}")) : (string)"RP_Daily_None".Translate();
            string expenseStr = expense > 0 ? string.Join(" | ", expenseByReason.Select(kv => $"{(kv.Key.NullOrEmpty() ? kv.Key : (string)kv.Key.Translate())}-{kv.Value}")) : (string)"RP_Daily_None".Translate();
            return (string)"RP_Daily_TreasurySummary".Translate(income, incomeStr, expense, expenseStr);
        }

        // 存档与读档
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref cloudTreasuryBalance, "cloudTreasuryBalance", 0L);
            Scribe_Values.Look(ref lastPaydayTick, "lastPaydayTick", 0);
            Scribe_Values.Look(ref lastPaydayDayOfYear, "lastPaydayDayOfYear", -1);
            Scribe_Values.Look(ref lastPaydayYear, "lastPaydayYear", -1);
            Scribe_Values.Look(ref stocksInitialized, "stocksInitialized", false);
            Scribe_Values.Look(ref lastStockUpdateTick, "lastStockUpdateTick", 0);
            Scribe_Collections.Look(ref personalWallets, "personalWallets", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref transactionLogs, "transactionLogs", LookMode.Value, LookMode.Deep);
            Scribe_Collections.Look(ref pawnCustomTypes, "pawnCustomTypes", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref loans, "loans", LookMode.Deep);
            Scribe_Collections.Look(ref stocks, "stocks", LookMode.Deep);
            Scribe_Collections.Look(ref treasuryStockHoldings, "treasuryStockHoldings", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref treasuryStockCost, "treasuryStockCost", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref treasuryStockDividends, "treasuryStockDividends", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref treasuryLogs, "treasuryLogs", LookMode.Deep);
            Scribe_Values.Look(ref activeMacroEvent, "activeMacroEvent", "");
            Scribe_Values.Look(ref macroEventDaysLeft, "macroEventDaysLeft", 0);
            Scribe_Values.Look(ref macroEventLabel, "macroEventLabel", "");
            Scribe_Values.Look(ref macroEventDesc, "macroEventDesc", "");
            Scribe_Values.Look(ref introLetterSent, "introLetterSent", false);
            Scribe_Values.Look(ref starterMissionSent, "starterMissionSent", false);
            Scribe_Values.Look(ref starterDelivered, "starterDelivered", false);
            Scribe_Values.Look(ref guideDepositHintSent, "guideDepositHintSent", false);
            Scribe_Values.Look(ref guidePaydayHintSent, "guidePaydayHintSent", false);
            Scribe_Values.Look(ref guideLoanHintSent, "guideLoanHintSent", false);
            Scribe_Values.Look(ref storeSalesToday, "storeSalesToday", 0);
            Scribe_Values.Look(ref storeSalesAccumulated, "storeSalesAccumulated", 0);
            Scribe_Values.Look(ref storeSalesDayStamp, "storeSalesDayStamp", -1);
            Scribe_Collections.Look(ref recentResearchTags, "recentResearchTags", LookMode.Value);
            Scribe_Collections.Look(ref recentRaidFactionIDs, "recentRaidFactionIDs", LookMode.Value);
            Scribe_Collections.Look(ref recentBigTradeFactions, "recentBigTradeFactions", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref deposits, "deposits", LookMode.Deep);
            Scribe_Collections.Look(ref achievedMilestones, "achievedMilestones", LookMode.Value);

            // NPC 钱包开户记录（防花光后重复开户刷钱）
            NpcWalletGenerator.ExposeData();
            
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (personalWallets == null) personalWallets = new Dictionary<string, long>();
                if (transactionLogs == null) transactionLogs = new Dictionary<string, List<TransactionRecord>>();
                if (pawnCustomTypes == null) pawnCustomTypes = new Dictionary<string, string>();
                if (treasuryStockHoldings == null) treasuryStockHoldings = new Dictionary<string, long>();
                if (treasuryStockCost == null) treasuryStockCost = new Dictionary<string, double>();
                if (treasuryStockDividends == null) treasuryStockDividends = new Dictionary<string, long>();
                if (treasuryLogs == null) treasuryLogs = new List<TreasuryLogEntry>();
                if (recentResearchTags == null) recentResearchTags = new List<string>();
                if (recentRaidFactionIDs == null) recentRaidFactionIDs = new List<int>();
                if (recentBigTradeFactions == null) recentBigTradeFactions = new Dictionary<int, long>();
                if (deposits == null) deposits = new List<DepositRecord>();
                if (achievedMilestones == null) achievedMilestones = new List<string>();

                // 旧档迁移：有持仓但无成本记录（成本追踪上线前的购买），
                // 按当前股价回填成本，使盈亏从 0 起步、之后随价格真实浮动。
                foreach (var kvp in treasuryStockHoldings)
                {
                    if (kvp.Value <= 0 || treasuryStockCost.ContainsKey(kvp.Key)) continue;
                    StockData sd = stocks?.FirstOrDefault(x => x.code == kvp.Key);
                    if (sd != null)
                    {
                        treasuryStockCost[kvp.Key] = kvp.Value * sd.price;
                        Verse.Log.Message($"[RimPay] Migrated holding cost: {kvp.Key} x{kvp.Value} @ {sd.price:F2} (legacy save backfill)");
                    }
                }
            }
        }
    }
}
