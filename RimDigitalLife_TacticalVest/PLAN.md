# RimDigitalLife TacticalVest（数码战术背心·悬浮套件）项目计划

> 版本：v1.0（2026-12-15 定稿）
> 状态：待开工（P1）
> 本文档为项目唯一事实源（Single Source of Truth），各阶段完成后回写进展。

---

## 1. 目标与范围

基于对 awc778's Rosmontis In Rimworld（Steam Workshop id 3855961773，本地只读目录 `D:\Games\steamapps\workshop\content\294100\3855961773`）的完整反编译研究（见第3节），在 RimDigitalLife 生态中实现**通用悬浮装备槽位系统**：

- 任意小人可装备悬浮战术装备，环绕小人漂浮显示
- 装备分四类：**近战攻击、远程攻击、防御、飞行**，另有**工作套件**（研究/制作/种植等 statOffset 加成）
- 按槽位独立下指令：装备/卸下/（后续）部署/回收
- 槽位载体：「数码战术背心」apparel，基础版 4 槽 / 进阶版 8 槽（Def 字段 `slotCount`）
- 背心使用自定义装备层 `RimDigital_GearVestLayer`（不占原版层，可与全身服装同穿）

**明确不做**：不做 Rosmontis 角色本体、不做角色专属脑干设定、不做全图 AS YOUR WISH（暂缓池）。

## 2. 架构决策记录

| 决策项 | 结论 | 理由 |
|---|---|---|
| 模组位置 | 同仓库新兄弟模组 `RimDigitalLife_TacticalVest/`（与 RimPay/QuantumNet 同模式） | 共享构建/本地化/git 基建；独立版本号与工坊页；更新节奏与 Core 解耦；存档安全（类型永不搬迁） |
| 依赖关系 | About.xml `<modDependencies>` 硬依赖 Core | 玩家明确感知；联动走公开通道（tag/stat/comp），不引用 Core 内部实现 |
| 命名空间 | `RimDigitalLife.TacticalVest.*` | 与 Core 隔离 |
| Def 前缀 | `TV_`（ThingDef/HediffDef/AbilityDef 等统一） | 防冲突、易辨识 |
| 槽位载体 | apparel「数码战术背心」→ 穿戴时挂隐形 Hediff → HediffComp 持槽位 | ARMIR 验证过的稳妥路径 |
| 槽位数量 | 默认 8（进阶背心），基础背心 4；`slotCount` 为 Def 字段 | 数量无技术成本；空闲收拢解决视觉密度 |
| 贴图策略 | 测试期复用 ARMIR 素材（仅本地，禁止入工坊上传包）；发布前全部换自产 | 跑通优先，避免贴图变量干扰调试 |
| 游戏内文字 | 禁真 emoji；DebugAction 用「中文 (English)」格式；枚举值/XML 值必须反编译核实（Teen 事件教训） | 全局规则 + 血泪教训 |

### 2.1 Core 联动清单（依赖的价值=放大器而非门槛）

| 优先级 | 联动 | 机制 | 归属阶段 |
|---|---|---|---|
| T0 ★ | 设备协同 | 穿戴 Core 数码设备（tag：`DigitalStorage_TerminalAccess`/`RimPhone_Communication`/`RimDigital_WatchDevice`）件数→三档协同：0件无加成 / 1-2件 +10% / ≥3件 +20%；实现：套件 hediff 预置 3 个 stage，协同 comp 每200 tick 扫 apparel 后 `Hediff.SetStageToIndex` 切档（开工前反编译核实签名） | P1 |
| T2 | 终端约束 | 部署形态 building 在 Core 终端信号范围内满效率，范围外减半（低频检测找终端） | P2 |
| T1 | 掌机入槽 | Core 4台掌机（RiDS/RONY_RSP/SwitchI/SwitchII）可装入槽位「边走边玩」（joy+，移动不休眠）；P2 后可部署为范围 joy 装置 | P3 |
| T3 | 移动 combo | Feet 部位穿 Core 滑板/悬浮板 → 投掷 range +25%、召回速度 +50%（检测链留袋鼠服扩展位） | P3 |
| 暂缓 | RimPay 维护费 / QuantumNet 传送回收 | 三模组联动彩蛋池 | P4+ |

## 3. 反编译研究精要（ARMIR 实现机制，照抄级参考）

> 反编译工具：DecompilerServer，`contextAlias='armir'`（ARMIR.dll 556KB，239 types/1398 methods）；游戏本体 1.7 用 `rw17`。**所有 API 签名开工时必须现场反编译复核，禁止凭本节记忆直接写码。**

### 3.1 槽位核心：HediffComp 而非身体部位
- 角色挂一个 Hediff（ARMIR_OriginiumBrainStem），`HediffComp_handSet`（Props: `HediffCompProperties_handSet`）持有 `List<ARMIR_HandSlot> hands`；`handCount` XML 可配。
- `ARMIR_HandSlot: IExposable`：state 状态机（Idle/Equipped/Shielding/Attacking/Thrown/Flying/FlyingPrep）、equipHediff 引用（**severity=耐久**）、cdLeft/cooling、动画插值字段、attackClaim、ExposeData。
- `ARMIR_EquipPair`：{itemDef, hediffDef, radius, damage, armorPenetration, cooldown, stunTicks}→ToProfile()。装备数值全在 pair 配置。
- 管理方法族：AssignShield/ReleaseShield/TryReinforceShield、AssignAttack/ReleaseAttack/SetHandAttacking、AutoEquip+autoMode+MarkManualOverride（手动指令后短暂锁手动超时回自动）、CompGetGizmos 出按钮、StandPosOf(pawn,handIndex) 环绕位置、TickCompact 空闲收拢、RebindHediffsAfterLoad/CleanupDanglingHediffs/ValidateFlightAfterLoad 存档防御。
- 装备流转：TryEquipFromInventory/TryUnequipToInventory/EquipDirect/UnequipToGround/DropAllEquipsToGround。

### 3.2 装备三形态 ThingDef（tacticalEquipBase.xml）
- `_item` 物品：ResourceBase 派生，stackLimit 1，CompQuality，stuffCategories=Metallic+costStuffCount 240+defaultStuff Steel；1.7 拾取需 `orderedTakeGroup`。
- `_held` 装备中：selectable=false、Mass 0.01，漂浮显示物。
- `_building` 落地：thingClass=ARMIR_TacticalBuilding（C# 记住装备+剩余耐久，碎/回收变回 _item），Impassable，tickerType Normal。
- **配方三坑**（tacticalEquipRecipes.xml 注释）：独立 RecipeDef（DLC 材料 MayRequire）；材料 ingredient 必须放 ingredients 第一位（CalculateDominantIngredient 盲取第一条）+ productHasIngredientStuff=true + fixedIngredientFilter 同步放行，三者缺一则材料加成静默失效；产品带 CompQuality 时 workSkill 必填否则 Log.Error 且无品质。

### 3.3 Hediff 装备形态与耐久（tacticalEquipHediff.xml）
- 每件装备一个 HediffDef（hediffClass HediffWithComps，part=null，isBad=false）。用 Hediff 的理由：健康面板可见、severity 当耐久、stages/capMods/statFactors 通道、HediffSet 统一存档。
- ⚠ `Hediff.Severity` setter 被 min/maxSeverity **静默截断**；删静态 maxSeverity 节点，上限运行时算（`ARMIR_EquipDurability.CeilingOf(def, quality, stuff)`，品质×材料倍率）。
- `HediffCompProperties_equipQuality{baseDurability}` 存基础耐久；损耗绝对值：投掷-10、被打碎-100、防御每100伤害-10。

### 3.4 投掷/回收（ability.xml）
- `ARMIR_handThrow` AbilityDef：gizmoClass=ARMIR_Command_handThrow、targetRequired=true、range 36、warmup 0.15、showWhenDrafted、disableGizmoWhileUndrafted、aiCanUse=false；CompProperties_handThrow→CompAbilityEffect_handThrow→ThrowEquipTo：PlayThrowAnimation（三段飞行动画+音效）→LandThrow 生成 `_building`（带耐久/品质/材料/倾斜）。
- `ARMIR_handRecall`：目标已部署 building（range 24）→PlayRecallAnimation→FinishRecallFlyIn 收回，扣耐久。
- 空手/冷却按钮置灰；Thrown 走冷却自动回 Equipped。

### 3.5 防御：全复用原版拦截器
- 力场 `_building` 挂原版 `CompProperties_ProjectileInterceptor`：radius 4.5、hitPoints 200（护盾容量，独立于建筑血量 400 与耐久）、interceptOutgoingProjectiles=false（盾内可射出）、drawWithNoSelection=true（玩家阵营拦截器默认 alpha=0 不可见，必须设此项）。
- 跟身护盾：Ethereal ThingDef（照 Verse.MechShield）+ 同拦截 comp，radius 1.6。**Props.radius 是 Def 级、CheckIntercept 非虚**，单实例改半径不可行，只能多 Def。

### 3.6 飞行：1.7 原版飞行系统
- `Pawn_FlightTracker.CanEverFly`：需 `pawn.GetStatValue(StatDefOf.MaxFlightTime) > 0`。
- 飞行 hediff stage：statOffsets MoveSpeed+5.0、MaxFlightTime 999，然后 `pawn.flight.StartFlying()`；DrawPos/动画原版全包。
- ⚠ 坑：反复挂摘 hediff 会让 MaxFlightTime 的 Stat 缓存读旧值 0 → StartFlying 静默拒绝。hediff 挂上后常驻，每 tick 检查条件，摘装备即结束飞行。

### 3.7 锁人 Job（AS YOUR WISH 用到，备用知识）
- 专用 JobDef：playerInterruptible=false + checkOverrideOnDamage=Never + job.playerForced=true（真正挡打断的是前两项；casualInterruptible=false 只挡闲聊）、neverFleeFromEnemies、sleepCanInterrupt=false、neverShowWeapon，头顶进度条。

### 3.8 徒手攻击
- `ARMIR_HandAttack` + BarehandProfile：空手 AOE（radius/damage/armorPen/cooldown/stun），带地面标记/FX。

## 4. 分期任务清单与验收标准

### P1 槽位框架 + 打样（预计最大工作量期）
**做**：
1. 模组骨架：`RimDigitalLife_TacticalVest/`（About.xml 硬依赖 Core、文件夹结构、csproj 接入仓库构建脚本、LoadingScreens/版本目录 1.6+1.7）
2. 背心：`TV_GearVest_Basic`（4槽）/`TV_GearVest_Advanced`（8槽），共用 comp，自定义层 `RimDigital_GearVestLayer`，无 wornGraphic，`developmentalStageFilter` 用**合法值 `Adult,Child`**（1.7 枚举仅 None/Newborn/Baby/Child/Adult，无 Teen！）
3. 槽位系统：`Hediff_TV_GearSlots` + `HediffComp_GearSlots`（slotCount Def 字段、`List<GearSlot>` IExposable 状态机、存档防御 Rebind/Cleanup/Validate）
4. gizmo：每槽独立装备/卸下按钮（列表取小人背包）
5. `_held` 8 方位环绕渲染 + TickCompact 空闲收拢（8 方位布局需重写，ARMIR 是 4 手角度设计）
6. 打样装备 5 件（各含 `_item`+`_held`+HediffDef）：防御力场×1、近战×1、远程×1（原版 Verb_LaunchProjectile 或生成原版 projectile）、飞行×1（原版 MaxFlightTime 通道）、**研究套件×1**（statOffsets ResearchSpeed 通道验证工作件）
7. 背心脱卸/小人倒下/死亡/编队四时机自动回收装备（背包优先，溢出落地）
8. T0 设备协同（三档 stage 切档）
9. 本地化（中英）
10. **新生儿包被 `TV_Swaddle_Newborn`**：婴儿（新生儿/婴儿，含阶段标记缺失的外星种族）专用，各种族可用，单槽，只接受 care 类套件；与战术背心同用自定义层，靠 Harmony 前缀补丁统一接管穿戴校验
11. **护理类打样 2 件**（gearCategory=care）：婴儿安抚套件（维持 Play 需求）、婴儿喂食套件（维持 Food 需求），靠 `HediffComp_TVNeedSoother` 抬升需求比例

**验收**：穿背心→hediff+8槽按钮；背包装备/卸下正确；存读档槽位与耐久完整还原；脱背心自动回收；倒下/死亡无穿模无悬空 hediff；日志无红字；儿童可穿、婴儿不可穿；包被只有婴儿可穿且只收 care 类；Dev Mode 刷物品测试（P1 无配方）。

### P2 投掷/回收 + 部署 + 配方
- handThrow/handRecall 等价实现（AbilityDef+gizmo+三段动画）
- `_building` 落地形态（含防御拦截器参数照抄）
- 配方（独立 RecipeDef，材料三坑全避开，品质 workSkill 必填）
- T2 终端约束

**验收**：投掷/回收全程动画+音效；落地件耐久继承；配方产出带品质且材料加成生效；终端范围内满效率。

### P3 效果铺量 + 掌机入槽
- 其余战斗件（眩晕控场/诱饵嘲讽/高伤轰炸等）
- 工作套件全家桶：种植（PlantWorkSpeed）、采集（MiningSpeed/DeepDrillingSpeed）、建造（ConstructionSpeed）、清洁（CleaningSpeed）；**制作类没有独立 StatDef**，走 `RecipeDef.workSpeedStat`，候选 `WorkSpeedGlobal` / `GeneralLaborSpeed`，开工照 4.1 表核实
- T1 掌机入槽（边走边玩）；T3 移动 combo

**验收**：各件效果符合设计数值；掌机入槽 joy 正常且移动不中断。

### P4 飞行 + 润色 + 发布
- 飞行件完善（StartFlying 缓存坑按 3.6 处理）
- 动画/音效/平衡
- **自产贴图替换全部 ARMIR 素材**（工坊包不得含任何 ARMIR 素材，只读区仅可读复制不得写入）
- 工坊页文案（BBCode，标题≤30字规则不适用此模组但工坊描述规范适用；禁 AI 声明标注）

**验收**：全流程无红字长测；贴图全自产；工坊发布。

## 4.1 悬浮装备类型总表（候选池）

分类字段 `gearCategory` 决定槽位能装什么：战术背心不限制分类，新生儿包被只放行 `care`。
表中 statOffsets 通道均已按 1.7 反编译核实（不存在的名字见文末黑名单）。

### combat 战斗
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 斩击臂 | 近战悬浮臂 | 近战攻击（Harmony 或生成原版近战 verb） | P1 已打样 |
| 磁轨手枪 | 远程悬浮枪 | 原版 Verb_LaunchProjectile / 原版 projectile | P1 已打样 |
| 眩晕臂 | 近战命中附加眩晕 | 攻击附 stunTicks | P2-P3 |
| EMP 脉冲臂 | 对机械族/护盾干扰 | `DamageDefOf.EMP` | P3 |
| 高爆轰炸件 | 抛射爆炸物 | 原版 projectile + explosion | P3 |
| 毒气发生器 | 释放毒气 | 1.5+ GasType 体系 | P3 |
| 诱饵嘲讽 | 强制改选靶 | 需改 AI 选靶逻辑 | P4 或砍 |

### defense 防御
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 力场投射器 | 悬浮拦截护盾 | 已打样（P2 接原版拦截器 `_building` 形态） | P1 已打样 |
| 护甲挂件 | 纯数值 | `ArmorRating_Sharp/Blunt/Heat`、`IncomingDamageFactor` | P3（零代码） |
| EMP 抗性挂件 | 减 EMP 时长 | `StaggerDurationFactor` + 抗性字段 | P3 |
| 热抗/毒抗挂件 | 环境抗性 | `Flammability`、`ToxicResistance`、`ToxicEnvironmentResistance`、`VacuumResistance` | P3 |
| 镜面护盾 | 反弹投射物 | 原版拦截器无反射字段 | P4 或砍 |

### mobility 移动
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 飞行单元 | 滞空 | `MaxFlightTime` + `MoveSpeed`（P1 已通） | P1 已打样 |
| 冲刺腿甲 | 移速 | `MoveSpeed` | P3 |
| 滑翔翼 | 爬行与坠落 | `CrawlSpeed` | P3 |
| 跳跃背包 | 跳跃 ability | 原版 jump ability（需核实 AbilityDef 组件） | P3（待核实） |

### work 生产
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 研究套件 | 研究提速（三档设备协同） | `ResearchSpeed` | P1 已打样 |
| 耕作臂 | 种植与产量 | `PlantWorkSpeed`、`PlantHarvestYield` | P3 |
| 挖掘臂 | 采矿 | `MiningSpeed`、`DeepDrillingSpeed` | P3 |
| 建造臂 | 建造 | `ConstructionSpeed`、`ConstructSuccessChance` | P3 |
| 清洁臂 | 打扫 | `CleaningSpeed`、`CleaningTimeFactor` | P3 |
| 制造/熔炼臂 | 制作类工作台 | `RecipeDef.workSpeedStat`（候选 `WorkSpeedGlobal` / `GeneralLaborSpeed`） | P3（待核实） |
| 渔具 | 捕鱼 | `FishingSpeed`、`FishingYield` | P3 |
| 屠宰/烹饪辅助 | 屠宰量与进食 | `MeatAmount`、`EatingSpeed` | P3 |
| 医疗器械臂 | 治疗与手术 | `MedicalTendSpeed`、`MedicalTendQuality`、`SurgerySuccessChanceFactor` | P3 |

### care 护理（P1 本次新增）
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 安抚套件 | 维持婴儿玩耍需求 | `BabyPlayGainFactor` + Need `Play` 抬升 | P1 已打样 |
| 喂食套件 | 维持婴儿食物需求 | `EatingSpeed` + Need `Food` 抬升 | P1 已打样 |
| 儿童启蒙套件 | 学习更快 | `GlobalLearningFactor`、`LearningRateFactor` + Need `Learning` | P2 |
| 病患护理套件 | 康复更快 | `ImmunityGainSpeedFactor`、`InjuryHealingFactor`、`BedRestEffectiveness`、`Comfort` | P2 |
| 老年保健套件 | 减缓疲劳与衰老 | `RestFallRateFactor`、`RestRateMultiplier`、`LifespanFactor` | P2 |

### 心情与状态
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 娱乐套件 | 娱乐收益 | `JoyGainFactor`、`JoyFallRateFactor` | P3 |
| 心态稳定器 | 降低精神崩溃概率 | `MentalBreakThreshold`（负偏移） | P3 |
| 奴隶抑制器 | 抑制奴隶反抗 | `SlaveSuppressionFallRate`、`ActivitySuppressionRate` | P3 |
| 囚犯安抚 | 降低越狱 | `ContainmentUtility` 曲线 | P4 或砍 |

### 感知与特殊
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 心灵增幅器 | 灵能相关 | `PsychicSensitivity`、`PsychicEntropyMax`、`PsychicEntropyRecoveryRate` | P3 |
| 社交插件 | 社交与交易 | `SocialImpact`、`NegotiationAbility`、`TradePriceImprovement` | P3 |
| 驯兽套件 | 驯服与训练 | `TameAnimalChance`、`TrainAnimalChance`、`AnimalsLearningFactor` | P3 |
| 夜视件 | 夜间命中 | **1.7 无对应 StatDef**，需另找机制 | P4 待研究 |

### 后勤
| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 载重背架 | 提高负重 | `CarryingCapacity` | P3 |
| 移动终端 | Core T2 联动 | 终端信号范围判定 | P3 |

**1.7 StatDef 黑名单（已核实不存在，禁止使用）**：CraftingSpeed、SmeltingSpeed、SmithingSpeed、DrugProductionSpeed、SculptingSpeed、StonecuttingSpeed、MedicalOperationSpeed、DodgeChance、NightVisionEfficiency、HungerRateMultiplier、ForagedFoodAmount、PainFactor、DigestionSpeed、RepairSpeed、WoolAmount、MilkQuantity、EggLayingRate、MeleeWeapon_ArmorPenetration、SuppressionResistance。意识/移动/操作类（Consciousness/Moving/Manipulation）属 CapacityDef，不是 StatDef。

## 5. 已拍板结论（2026-12-15）

| # | 问题 | 结论 |
|---|---|---|
| 1 | 装备清单明细 | **延后**，P3 前定；P1 只做 PLAN 指定的 5 件打样 |
| 2 | 数值基准 | **先对齐 ARMIR 原值**，机制跑通后再平衡 |
| 3 | 背心获取方式 | **延后**，P2 配方期定 |
| 4 | 模组正式名称 | **Rim Digital Life - Tactical Vest 边缘数码生活：数码战术背心**；packageId `maiya.RimDigitalLife.TacticalVest` |
| 5 | 1.6 双版本 | **P1 只做 1.7**，1.6 延后到 P4 再评估；csproj 保留 GameVer 机制不保证 1.6 编译 |

## 6. 工程规范

- 构建：MSBuild 双版本（GameVer=17 与 16），路径 `C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe`；游戏运行中（RimWorld.exe/RimWorldWin64.exe 任一）禁止构建
- 部署：本地 `D:\games\steamapps\common\Rimworld\Mods\`；部署后清烘焙缓存（Assets.zip/fingerprint/roles/stamps）
- git：显式路径 add（禁 -A）、简体中文提交信息「类型: 简述」、默认推送
- 工坊只读区：`D:\Games\steamapps\workshop\content\294100\` 一切目录只读
- 验证纪律：反编译（DecompilerServer）核实一切 API 与枚举值；贴图验证用像素网格色块统计；日志 `Player.log` 于 `C:\Users\Admin\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\`
- 游戏内显示字符：禁真 emoji；Dingbat 符号（✦★✓等）1.6/1.7 实测可用

## 7. 进展回写区

| 日期 | 阶段 | 内容 |
|---|---|---|
| 2026-12-15 | 计划 | v1.0 定稿，待开工 P1 |
| 2026-12-15 | 决策 | 第5节拍板：名称/数值基准/仅1.7/P1范围，P1 开工 |
| 2026-12-15 | P1 | 骨架+背心+槽位系统+gizmo+5件打样+悬浮渲染+自动回收+T0协同+中英本地化 落地并部署 |
| 2026-12-15 | P1修 | DefInjected 短键名修正、外星种族穿戴放行、gizmo 只显示装备名、健康状态补耐久与协同数值 |
| 2026-12-16 | P1 | 新增新生儿包被（婴儿专用单槽、限 care 类）与护理打样 2 件（安抚/喂食，维持 Play/Food 需求）；新增 gearCategory 分类白名单机制；新增 4.1 悬浮装备类型总表 |
