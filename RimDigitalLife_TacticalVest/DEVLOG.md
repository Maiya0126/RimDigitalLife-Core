# RimDigitalLife TacticalVest（数码战术背心·悬浮套件）开发日志

> 更新日期：2026-12-23
> 当前阶段：P4 进行中（玩法与界面迭代，工坊发布待办）
> 本文档整合项目计划、每次更新调整记录与当前进度，作为项目唯一事实源（Single Source of Truth），每次调整后同步更新。

---

## 当前进度

| 阶段 | 内容 | 状态 | 说明 |
|---|---|---|---|
| P1 | 槽位框架、背心、打样装备、T0 设备协同、本地化 | 已完成 | 基础背心 4 槽、进阶背心 8 槽、新生儿包被、槽位管理窗口、自动回收均可用 |
| P2 | 投掷回收、部署形态、配方、T2 终端约束 | 已完成 | 部署态装备与掩体、终端信号维持、全部配方接入原版工作台 |
| P3 | 效果铺量与套装扩展 | 已完成 | 战斗、防御、移动、生产、护理、后勤装备落地；掌机本身可直接穿戴提供娱乐，悬浮娱乐套件因功能重复已移除；T3 移动协同可用 |
| P4 | 飞行、界面与美术润色、工坊发布 | 进行中 | 飞行单元已实现点选跃迁与悬浮视觉；贴图已全部自产替换；设置页、装备管理窗口与悬浮布局持续按反馈迭代；工坊发布待办 |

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
11. **护理类打样 1 件**（gearCategory=care）：悬浮护理套件 `TV_Equip_CareKit`（安抚与喂食合一，靠 `HediffComp_TVNeedSoother` 同时维持 Play 与 Food 需求，对所有发育阶段生效）

**验收**：穿背心→hediff+8槽按钮；背包装备/卸下正确；存读档槽位与耐久完整还原；脱背心自动回收；倒下/死亡无穿模无悬空 hediff；日志无红字；儿童可穿、婴儿不可穿；包被只有婴儿可穿且只收 care 类；Dev Mode 刷物品测试（P1 无配方）。

### P2 投掷/回收 + 部署 + 配方
- handThrow/handRecall 等价实现（**已实现 2026-12-16**：槽位 gizmo「部署装备」点选落点，掷出飞行件后落地成 `TV_DeployedGear` 部署态建筑，保留原有耐久、品质与材质；部署件 gizmo「回收」飞回最近有空槽且分类允许的佩戴者并塞回空槽，无空槽则退回地面物品。未走 AbilityDef，改用 gizmo+TargetingParameters，三段动画由飞行件自身绘制承担）
- `_building` 落地形态（**掩体部分已实现 2026-12-16**：部署掩体不再瞬时生成，而是掷出一个飞行投影舱从佩戴者飞向落点（正弦弧高、40 tick），落地后才生成掩体并配音效与尘雾；防御拦截器参数照抄仍待办）
- 配方（**已实现 2026-12-16**：走 ThingDef 的 `<recipeMaker>`，由 `RecipeDefGenerator.CreateRecipeDefFromMaker` 自动生成 `Make_TV_*` 配方；`SetIngredients` 在 `MadeFromStuff` 时自动把材料 ingredient 放第一位并置 `productHasIngredientStuff=true`、`fixedIngredientFilter` 全放行，故「材料三坑」天然规避；`workSkill=Crafting` 已设，品质走 `CompQuality`）
- T2 终端约束（**已实现 2026-12-16**：部署件挂 `ThingComp_TVTerminalLink`，每 250 tick 检测半径 12 内的终端建筑（Core 数码建筑名）或佩戴 `DigitalStorage_TerminalAccess` 标签装备的己方小人；范围内维持，范围外每 250 tick 流失 0.05 耐久直至消散。注意：Core 模组当前没有现成的「终端信号范围」机制，故终端来源由本模组侧定义，建筑名用字符串在 C# 里静默解析，缺 Core 时不报错）

**配方与获取方式（2026-12-16 定的，P2 首项已落地）**

| 物品 | 工作台 | 研究前置 | 制作技能 | 材料 |
|---|---|---|---|---|
| 基础背心 | 电子/手工缝纫台 | MicroelectronicsBasics | 制作 4 | Fabric/Leathery ×40 + 零部件 1 |
| 进阶背心 | 机械加工台 | Fabrication | 制作 6 | Metallic ×60 + 零部件 3 |
| 新生儿包被 | 电子/手工缝纫台 | 无 | 制作 3 | Fabric/Leathery ×25 + 零部件 1 |
| 抑制背心 | 电子/手工缝纫台 | MicroelectronicsBasics | 制作 4 | Fabric/Leathery ×40 + 零部件 1 |
| 7 件悬浮装备 | 装配台 | Fabrication | 制作 5 | Metallic ×20 + 零部件 2 |

说明：装备物品由 `TV_GearItemBase` 统一承载 `recipeMaker`（7 件同配方参数）；背心类各自带 `recipeMaker`。物品改为 `MadeFromStuff`（装备 Metallic、背心/包被 Fabric+Leathery），因此品质×材料倍率的耐久换算（`GearDurability.StuffMultiplier`）从 P2 起真正生效，物品也会被材料颜色着色。数值（材料量/工时/技能）为初版，待平衡。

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

## 4.1 悬浮装备类型总表（已收敛）

分类字段 `gearCategory` 决定槽位能装什么：战术背心不限制分类，新生儿包被只放行 `care`。
本表已于 2026-12-16 按「随身悬浮辅助」的定位收敛，砍掉的候选连同理由列在表后，避免日后重复讨论。
表中 statOffsets 通道均已按 1.7 反编译与游戏原版 XML 核实（黑名单见文末）。

### combat 战斗（3）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮斩击臂 | 悬浮近战臂 | 近战攻击 | P1 已打样 |
| 悬浮炮 | 悬浮三瓣炮组，可攻击敌对目标、野生动物、墙壁与建筑 | 原版投射物，追踪齐射 | P1 已打样 |
| 悬浮电磁打击臂 | 近战命中附带眩晕，对机械族额外 EMP（原眩晕臂与原 EMP 脉冲臂合并） | 攻击附 stunTicks 加 `DamageDefOf.EMP` | P2 |

### defense 防御（2）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮力场投射器 | 穿戴时形成跟身拦截护盾，掷出可部署范围更大的临时护盾 | 原版 `CompProperties_ProjectileInterceptor`，落地形态走终端维持 | P1 已打样 |
| 悬浮掩体投射器 | 一次性消耗，在指定位置生成半掩体，约40秒后自动消散 | `GenSpawn.Spawn` + `Find.Targeter.BeginTargeting`，投掷 mote 加 `SoundDefOf.Building_Complete` | P2 |

### mobility 移动（1）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮飞行单元 | 点选跃迁（跃过障碍跳到指定位置，消耗耐久），被动小幅提移速 | gizmo 直调 `JumpUtility.DoJump`（原版跳包飞行器）加 `MoveSpeed` | P1 已打样 |

### work 生产（4，由原 9 件合并）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮研究套件 | 研究提速（三档设备协同） | `ResearchSpeed` | P1 已打样 |
| 悬浮农业套件 | 种植、采收与捕捞 | `PlantWorkSpeed` `PlantHarvestYield` `FishingSpeed` `FishingYield`（渔业需 Odyssey） | P3 |
| 悬浮工业套件 | 挖矿、建造与制作台 | `MiningSpeed` `DeepDrillingSpeed` `MiningYield` `ConstructionSpeed` `ConstructSuccessChance` `GeneralLaborSpeed` | P3 |
| 悬浮杂务套件 | 打扫、医疗与屠宰烹饪 | `CleaningSpeed` `CleaningTimeFactor` `MedicalTendSpeed` `MedicalTendQuality` `MedicalSurgerySuccessChance` `MeatAmount` `EatingSpeed` | P3 |

### care 护理（2）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮护理套件 | 安抚与喂食合一，维持玩耍与食物需求，对所有发育阶段生效 | `BabyPlayGainFactor` `EatingSpeed` 加 Need `Play`、`Food` 抬升 | P1 已打样 |
| 悬浮康复套件 | 病患与老年合一，加速免疫、愈合与休息 | `ImmunityGainSpeedFactor` `InjuryHealingFactor` `BedRestEffectiveness` `RestFallRateFactor` `RestRateMultiplier` | P2 |

### 心情与状态（1）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮抑制背心 | 专用管控服，纯管控不带槽，穿戴自动挂压制 Hediff，奴隶侧同原版项圈维持抑制，囚犯侧缓慢降低 resistance | `SlaveSuppressionOffset 0.15` 加 `HediffComp_TVSuppression` 直接改 `Pawn_GuestTracker.resistance` | P2 |

### 后勤（1）

| 装备 | 机制 | 通道 | 阶段 |
| --- | --- | --- | --- |
| 悬浮货箱 | 跟随佩戴者悬浮在身后，提高负重，加成数值由模组设置调整 | `CarryingCapacity` | P3 |

**已砍掉的候选（连同理由，勿重复讨论）**

- 高爆轰炸件：与磁轨手枪定位重复，往自己脚边丢炸弹不符合随身定位
- 毒气发生器：需 1.5+ GasType 体系，毒气不分敌我会先伤到自己人
- 诱饵嘲讽：要改 AI 选靶逻辑，成本最高、反馈最弱
- 镜面护盾：原版拦截器只能拦下、没有反弹字段，与力场投射器机制完全相同
- EMP 抗性件：原版 EMP 只眩晕机械族与炮塔，对玩家小人无效（`EMPResistance` 仅减少 EMP 眩晕时长）
- 跳跃背包：原版 Royalty 已有跳跃背包与跳跃能力
- 冲刺腿甲：本质是移速加成，与飞行单元自带的 `MoveSpeed` 重复
- 滑翔翼：爬行速度与坠落减伤价值低
- 儿童启蒙套件：孩子靠大人教导与观察学习，悬浮件逻辑不通
- 娱乐套件、心态稳定器：必要性不足（娱乐套件曾于 2026-12-22 短暂加入，后因与 Core 掌机直接穿戴功能重复而移除）
- 社交插件：悬浮件提升谈判能力逻辑不通
- 夜视件：1.7 无夜视属性，黑暗只影响命中，带灯即可解决
- 移动终端：等 Core 终端机制定稿后再议
- 护甲挂件：悬浮在体外的挂件提供锐钝热护甲不合逻辑，已改为悬浮掩体投射器（见 defense 表）
- 悬浮压制套件：囚犯的 Faction 不是玩家派系、浮动装备 gizmo 对囚犯不显示，已改为专用悬浮抑制背心（见心情与状态表）

**品质规则（与 ARMIR 一致，已实现）**：品质只影响耐久上限，不影响效果强度。耐久上限 = 基础耐久 × 品质倍率（0.8 / 0.9 / 1.0 / 1.1 / 1.2 / 1.45 / 1.65）× 材料倍率。

**1.7 StatDef 黑名单（已核实不存在，禁止使用）**：CraftingSpeed、SmeltingSpeed、SmithingSpeed、DrugProductionSpeed、SculptingSpeed、StonecuttingSpeed、MedicalOperationSpeed、DodgeChance、NightVisionEfficiency、HungerRateMultiplier、ForagedFoodAmount、PainFactor、DigestionSpeed、RepairSpeed、WoolAmount、MilkQuantity、EggLayingRate、MeleeWeapon_ArmorPenetration、SuppressionResistance。意识、移动、操作类（Consciousness、Moving、Manipulation）属 CapacityDef，不是 StatDef。EMPResistance 存在但只对机械族有意义。

## 5. 已拍板结论（2026-12-15）

| # | 问题 | 结论 |
|---|---|---|
| 1 | 装备清单明细 | **延后**，P3 前定；P1 只做 PLAN 指定的 5 件打样 |
| 2 | 数值基准 | **先对齐 ARMIR 原值**，机制跑通后再平衡 |
| 3 | 背心获取方式 | **已定**（2026-12-16）：走原版工作台配方，见 P2 节配方表；基础/抑制背心、包被在缝纫台，进阶背心与悬浮装备在机械加工台/装配台 |
| 4 | 模组正式名称 | **Rim Digital Life - Tactical Vest 边缘数码生活：数码战术背心**；packageId `maiya.RimDigitalLife.TacticalVest` |
| 5 | 1.6 双版本 | **P1 只做 1.7**，1.6 延后到 P4 再评估；csproj 保留 GameVer 机制不保证 1.6 编译 |

## 6. 工程规范

- 构建：MSBuild 双版本（GameVer=17 与 16），路径 `C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe`；游戏运行中（RimWorld.exe/RimWorldWin64.exe 任一）禁止构建
- 部署：本地 `D:\games\steamapps\common\Rimworld\Mods\`；部署后清烘焙缓存（Assets.zip/fingerprint/roles/stamps）
- git：显式路径 add（禁 -A）、简体中文提交信息「类型: 简述」、默认推送
- 工坊只读区：`D:\Games\steamapps\workshop\content\294100\` 一切目录只读
- 验证纪律：反编译（DecompilerServer）核实一切 API 与枚举值；贴图验证用像素网格色块统计；日志 `Player.log` 于 `C:\Users\Admin\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\`
- 游戏内显示字符：禁真 emoji；Dingbat 符号（✦★✓等）1.6/1.7 实测可用

## 7. 更新记录与开发日志

| 日期 | 阶段 | 内容 |
|---|---|---|
| 2026-12-15 | 计划 | v1.0 定稿，待开工 P1 |
| 2026-12-15 | 决策 | 第5节拍板：名称/数值基准/仅1.7/P1范围，P1 开工 |
| 2026-12-15 | P1 | 骨架+背心+槽位系统+gizmo+5件打样+悬浮渲染+自动回收+T0协同+中英本地化 落地并部署 |
| 2026-12-15 | P1修 | DefInjected 短键名修正、外星种族穿戴放行、gizmo 只显示装备名、健康状态补耐久与协同数值 |
| 2026-12-16 | P1 | 新增新生儿包被（婴儿专用单槽、限 care 类）与护理打样 2 件（安抚/喂食，维持 Play/Food 需求）；新增 gearCategory 分类白名单机制；新增 4.1 悬浮装备类型总表 |
| 2026-12-16 | 设计 | 4.1 表按定位收敛：安抚与喂食合并为悬浮护理套件；砍掉高爆、毒气、嘲讽、镜面护盾、EMP 抗性、跳跃背包、冲刺腿甲、滑翔翼、儿童启蒙、娱乐、心态稳定、社交、夜视、移动终端；生产类由 9 件并为 4 件；品质确认只影响耐久 |
| 2026-12-16 | 设计 | 护甲挂件改为悬浮掩体投射器（一次性部署半掩体、约40秒消散）；压制功能改为专用悬浮抑制背心（纯管控不带槽、穿戴自动压制、降低囚犯抵抗与奴隶意志） |
| 2026-12-16 | 平衡 | 抑制背心削减节奏放慢至与原版叛乱检查同节拍（2500 tick 一次、每次 0.02，约 0.48 每天），SlaveSuppressionOffset 0.15 与原版奴隶项圈一致 |
| 2026-12-16 | 平衡 | 抑制背心奴隶侧改为只靠 SlaveSuppressionOffset（与项圈一致），移除无实际读取点的 will 削减；仅保留囚犯 resistance 缓慢下降 |
| 2026-12-16 | 修复 | 掩体投射器部署红字修复（Interact_ConstructDirt 是持续音，改为 Building_Complete 一次性音效）；部署按钮图标改用本件贴图 |
| 2026-12-16 | 重做 | 飞行单元改用原版跳包飞行器：移除对人类无效的 MaxFlightTime，改 gizmo 直调 JumpUtility.DoJump 点选跃迁并消耗耐久，保留 MoveSpeed 被动 |
| 2026-12-16 | 平衡 | 基础/进阶背心加 CarryingCapacity 12/20，抵消悬浮装备收回背包后的负重（对齐 ARMIR 跳包给 25 的做法） |
| 2026-12-16 | P2 | 配方落地：4 件服装 + 7 件悬浮装备全部接入原版工作台配方（ThingDef recipeMaker 自动生成 Make_TV_*），物品改 MadeFromStuff 使材料倍率生效；背心获取方式拍板，P2 首项完成 |
| 2026-12-16 | P2 | 掩体落地形态：部署时掷出飞行投影舱 `TV_FlyingDeployerPod`（`TV_FlyingDeployer`，正弦弧高 40 tick）从佩戴者飞向落点，落地才生成掩体并配音效与尘雾；掩体素材按「专做数码素材」先沿用占位图 |
| 2026-12-16 | 新增 | 飞行单元穿戴时悬浮视觉：Harmony 补 `Pawn.get_DrawPos` 抬升身体（正弦悬浮）并在 `PawnRenderer.DrawShadowInternal` 抵消位移使影子留地面，纯视觉不影响逻辑；定名「悬浮飞行单元」 |
| 2026-12-16 | 修正 | 配方材料名更正：`ComponentIndustrial` 游戏中正确中文名是「零部件」（非「工业组件」）；新生儿包被加 2× 零部件 使数码定位合理 |
| 2026-12-16 | P2 | 投掷/回收落地：槽位 gizmo「部署装备」掷出飞行件 → 落地成 `TV_DeployedGear` 部署态建筑（继承耐久/品质/材质）；部署件 gizmo「回收」飞回最近有空槽的佩戴者并塞回空槽；新建 `TV_DeployedGear.cs`、重写 `TV_FlyingDeployer.cs` 支持三种载荷 |
| 2026-12-16 | P2 | T2 终端约束落地：新建 `ThingComp_TVTerminalLink.cs` 与 `Defs\ThingDefs\Things_TV_Deployed.xml`；部署件在终端信号范围内维持、范围外每 250 tick 流失耐久直至消散；终端来源（Core 数码建筑名 + `DigitalStorage_TerminalAccess` 标签）本模组侧定义，缺 Core 静默降级 |
| 2026-12-16 | 平衡 | 新生儿包被零部件 2 → 1 |
| 2026-12-17 | 平衡 | 进阶背心材料改为 2× 高级零部件（`ComponentSpacer`） |
| 2026-12-17 | 美术 | 首轮自产素材 18 张：7 件装备主图、4 件服装、数码掩体、部署件、飞行投影舱、4 个 gizmo 图标（TV_Gizmo_Equip/Unequip/Deploy/Recall）；走 sakiko.dev 的 GPT Image 2.5 文生图 + 黑底抠图转透明底，成品 128×128；新增 `TVIcons.cs` 统一图标入口（缺图回退原版命令图标），装备/部署/回收按钮全部接入自有图标；`TV_DeployedGear` 与 `TV_FlyingDeployerPod` 的 texPath 由占位图改为各自新素材 |
| 2026-12-19 | 修复 | 修复 MakeThing 空材质报错（卸下、回收失败退回、调试发装备与发服装统一回退 GenStuff.DefaultStuffFor）；槽位「部署装备」按钮改为仅 TVGearItemExtension.deployable=true 的装备（当前力场投射器）显示；悬浮装备绘制层补画 PawnFlyer 飞行中的佩戴者，跳跃时不再消失 |
| 2026-12-19 | UI | 悬浮装备绘制改为固定正角度不随槽位旋转；新增 footOnly 标记（飞行单元），固定绘制在脚下且同一小人只能装一件；悬浮掩体加头顶倒计时（ThingComp_TVLimitedLife.DrawGUIOverlay + ThingDef drawGUIOverlay） |
| 2026-12-19 | UI | 装备名称按分类配色：物品（含 _Held/部署态）经 ThingComp_TVLabelColor 富文本着色，HediffDef 用 defaultLabelColor 同步；色表 combat 红橙 FF7A59、defense 青蓝 4FC3F7、mobility 明黄 FFD54F、work 翠绿 66BB6A、care 粉紫 E08CE8 |
| 2026-12-19 | UI | 悬浮装备改为单入口管理窗口（Window_TVGearSlots，gizmo 固定一个，窗口内逐槽装备/卸下并显示品质耐久），槽位部署 gizmo 仅保留 deployable 装备；悬浮装备加入独立相位的上下浮动与左右摆动（TV_GearSlotLayer，固定正角度） |
| 2026-12-19 | UI | 悬浮装备窗口改为 HUD 科技风环形布局（Window_TVGearSlots）：槽位按游戏内角度环绕当前穿戴背心/包被居中显示，槽位悬停提示可装备分类或装备描述与耐久，右侧详情面板显示图标/名称/描述/耐久条/品质并可装备或卸下，自绘青色线框、网格、扫描线、光环与动效 |
| 2026-12-19 | UI | 悬浮装备窗口支持按住顶栏拖动（draggable=false 自管理，限制窗口不完全移出屏幕），底栏新增拖动提示 |
| 2026-12-22 | UI | 悬浮装备绘制增加隐藏条件：小人死亡、倒地、被搬运、游泳、非站立姿态、睡着，以及当前工作含 bath/shower/wash 时隐藏悬浮环与脚下装备；新增 skill rimworld-imgui-tech-hud 总结纯IMGUI科技风HUD与窗口拖动实现 |
| 2026-12-22 | P2/P3 | 飞行单元换滑板风素材并改为脚下贴地（抵消悬浮抬升偏移、FootHeight 0.18）；力场投射器落地形态 `TV_DeployedFieldProjector` 挂原版 `CompProperties_ProjectileInterceptor`（半径4.5、护盾200、不拦出射）；新增悬浮电磁打击臂（近战命中眩晕150 tick，机械族额外20 EMP，Harmony 挂 `Pawn_MeleeVerbs.TryMeleeAttack`）、悬浮农业/工业/杂务套件、悬浮康复套件与悬浮载重背架共6件装备及图标；Core 4台掌机可入槽边走边玩（`TV_Hediff_Handheld_*` 缓慢提升娱乐值）；T3 移动协同：穿着 `RimDigital_MobilityItem` 移动装备时投掷与掩体范围+25%、部署态装备回收提速50%；中文 DefInjected 与图标补齐，构建部署完成 |
| 2026-12-22 | 调整 | 按第二轮反馈统一素材为正面正交视角（13 件主装备重生成并覆盖 Textures\TV，新增浮游炮花瓣小图 TV_Equip_FunnelPetal）；槽位窗口去掉节点编号徽章与详情槽位号；TV_GearSlotLayer 按功能分区绘制（脚下位贴地、斩击臂与电磁打击臂互斥且只在右手位、浮游炮三瓣成簇环绕、辅助套件缩小到 0.58 倍分布肩腰周围）；斩击臂与电磁打击臂互斥（IsArmGear/HasArmGear，装备入口与菜单过滤，Keyed TV_ArmGearAlreadyEquipped）；磁轨手枪改为浮游炮套件（保留原 defName，新增 HediffComp_FunnelLauncher 与 TV_FunnelSwarm 追踪齐射实体、ThingDef TV_FunnelSwarm、Keyed TV_Command_FireFunnels/TV_FunnelOnCooldown）；悬浮载重背架改为悬浮货箱（保留原 defName，Hediff 去掉静态负重，新增 TacticalVestSettings + 设置窗口可调负重 10 到 5000，Harmony postfix StatWorker.GetValueUnfinalized 加动态负重并清缓存），中英 Keyed 与中文 DefInjected 同步更新 |
| 2026-12-22 | 设置 | Mod 设置页改为动态科技 HUD 面板（新建 Source/TVSettingsPanel.cs：网格背景、扫描线、顶栏扫光与在线指示灯、左侧旋转刻度雷达与背心图标、分组卡片、自绘滑块与数值输入框、悬停提示、恢复默认按钮、保存闪现提示，贴图与程序纹理懒加载）；TacticalVestSettings 扩展为 11 项可调参数（负重加成、浮游炮每瓣伤害/锁定距离/充能时间/齐射耐久、飞行单元跳跃距离/冷却/耐久、电磁打击臂眩晕时间/EMP 伤害、辅助效果倍率），ExposeData 保存、ClampAll、ResetToDefaults；浮游炮、飞行单元、电磁打击臂、掌机娱乐、需求维持、压制速度均改读设置；中英 Keyed 补齐设置页文案；TacticalVestMod 设置页委托面板绘制并保留无参 PatchAll |
| 2026-12-22 | 体验 | 按第三轮反馈调整：重写 TV_GearSlotLayer 布局（复用 120 tick 悬浮节奏与相位，飞行单元贴脚随身体同步、货箱按朝向始终在身后、手臂武装在右手侧、悬浮炮在左上方、辅助套件外圈锚点分散，尺寸适度缩小）；ScaledGraphic 解包 Graphic_RandomRotated 修复游戏机红叉报错；TV_Hediff_RailPistol 与 TV_Equip_RailPistol 改名悬浮炮（保留 defName），目标放宽到任意 Thing（墙、野生动物、建筑、植物，排除自身），TV_FunnelSwarm 目标改 Thing；新增娱乐悬浮套件 TV_Equip_GameSuite/TV_Hediff_GameSuite 与 HediffComp_GameSuite，自动从背包或腰部挂载 4 款 Core 游戏机并持续提升娱乐值，支持装载/取出，卸下时归还，旧 Handheld Hediff 保留兼容而槽位菜单与装备入口跳过 Apparel 游戏机；战术背心加 defaultOutfitTags Worker/Soldier 并新增 Harmony 拦截 JobGiver_OptimizeApparel 的 RemoveApparel 任务；TVIcons.IconFor 按穿戴背心或包被贴图动态返回槽位 Gizmo 图标；Window_TVGearSlots 纹理生成改为 DoWindowContents 首帧懒加载；补齐中英 Keyed 与中文 DefInjected，新增 TV_Equip_GameSuite 贴图 |
| 2026-12-22 | 体验 | 按第四轮反馈调整：TV_GearSlotLayer 改用按朝向旋转的局部坐标（右侧、前方、高度）换算，悬浮炮移到头顶右上方，手臂与辅助套件位置随朝向旋转，货箱保持身后随朝向绕转；飞行单元扣除 pawn.def.Altitude 基准高度后真正贴脚；实现穿戴态力场投射器功能：新增 HediffComp_FieldProjector 与 Ethereal 实体 TV_PersonalField，挂 CompProperties_ProjectileInterceptor（半径1.6、拦截地面与飞行弹丸、120耐久、EMP600 tick），在佩戴者所在格维持跟身能量护盾，掷出部署的范围护盾保持原有行为；新增 Source/HediffComp_FieldProjector.cs 与 Source/TV_PersonalField.cs，TVDefOf 增加 TV_PersonalField，Things_TV_Deployed.xml 增加护盾 Def，更新力场投射器中英文描述与中文 DefInjected；辅助套件暂保持外围分散布局并随朝向旋转，头顶左上组合方案待用户确认 |
| 2026-12-22 | 体验 | 按第五轮反馈调整：辅助套件改为头顶左上方 3x3 固定组合区（每件辅助装备固定小分区，单个正常显示、多个拼成整体，仍随朝向旋转，旧存档直装掌机归入娱乐套件分区），辅助绘制缩放调整为 0.44；项目文档 PLAN.md 与 PLAN.html 更名为 DEVLOG.md 与 DEVLOG.html，整合原计划、当前进度总览与逐次更新记录并同步 HTML |
| 2026-12-22 | 体验 | 按第六轮反馈调整：辅助组合区缩减为 6 件，按 2 列 3 行两两成对排列（研究+工业、农业+杂务、护理+康复），缩放由 0.44 调到 0.52；力场投射器与掩体投射器移出辅助组合区，改为悬浮在身体左侧肩旁与左后腰旁；移除悬浮娱乐套件功能，注册表屏蔽其装备入口、ThingDef 去掉配方，旧存档读档时自动归还挂载掌机并移除套件，Def 保留兼容；更新设置倍率说明与中文 DefInjected 旧版描述，开发日志与 HTML 同步 |
| 2026-12-23 | 体验 | 按第七轮反馈调整：飞行单元改用四向对称悬浮圆盘素材（TV_Equip_FlightUnit 与 _Held 重绘），TV_GearSlotLayer 以影子落脚格为基准扣掉悬浮偏移贴地显示在小人脚下；悬浮货箱降低到身后侧腰（右侧 0.40、身后 0.70、高度 0.30）避免朝南时压在头顶；辅助六件组合区缩放 0.52 调到 0.58 并收紧列距 0.32、行距 0.21 形成紧密拼合整体；开发日志与 HTML 同步 |
| 2026-12-23 | 重绘 | 辅助六件按配对拼合形式重绘为三组双联模块贴图（研究+工业、农业+杂务、护理+康复），左右块接缝精确对齐、中央锁扣跨接缝拼成一体，同步 _Held；辅助区列锚点微调至 0.32172 像素级对位、行距改为 0.36 三行紧凑成组；飞行单元改绘为侧斜视悬浮圆盘（沿用原滑板白钢、暗甲与青色发光风格，左右对称适配各朝向），同步 _Held；开发日志与 HTML 同步 |
| 2026-12-24 | 修复 | 按第八轮反馈修复：飞行单元贴脚基准改为沿世界z下移到 DrawPos.z - 0.70 让圆盘顶面对齐脚底，并保留悬浮补丁偏移随小人一起上下浮动；重绘更扁平的侧斜视悬浮圆盘（TV_Equip_FlightUnit 与 _Held 同步）；悬浮货箱改为屏幕空间分朝向摆放（面向右 -0.70,-0.40；面向左 +0.70,-0.40；面向北 +0.40,-0.70；面向南居中 0,-0.40），朝南时藏在背后脚边由后画的小人图层遮挡；辅助六件改为屏幕对齐固定 2 列 3 行，不随朝向旋转翻折，列间距 0.32172 保持双联贴图接缝正对，行 z 偏移 1.90、1.35、0.80 分离排列；开发日志与 HTML 同步 |
| 2026-12-25 | 修复 | 按第九轮反馈调整：悬浮货箱面向南（朝屏幕）时移到小人北侧身后（z 偏移 +0.14，高度贴近地面），深度上位于小人与脚下飞行单元之后，不再盖在小人前面；辅助六件组合区缩放 0.58 调到 0.50，列间距改为 0.27734 保持双联贴图接缝对齐，三行 z 偏移改为 1.74、1.27、0.80 缩小纵向间隔；货箱与掩体投射器是否合并显示待确认；开发日志与 HTML 同步 |
| 2026-12-25 | 体验 | 按第十轮反馈重做大件视觉与机制：斩击臂（右）与电磁打击臂（左）取消互斥并重绘为青蓝科技风巨型机械臂，可同时装备；右后竖长悬浮炮箱与左后竖长掩体投射箱登场，悬浮炮箱带三道花瓣收纳槽；货箱改居中贴背悬浮背包并新增四向贴图 TV_Equip_CarryRack_North/South/East/West；三组双联辅助套件与力场投射器共四单元在身后沿椭圆轨道每小时10秒绕圈，贴图屏幕对齐不旋转；浮游炮重写为三瓣独立状态机，依次出仓、各自连续发射青色激光、目标倒下自动寻找10格内下一个敌对目标、次数用完返回炮箱，每瓣3发、单发伤害8、穿透12、每次出击耗耐久40、冷却240 tick，三瓣全部回箱前不可再次开火；掩体投射器改为箱内4发充能并显示剩余发数，耗尽才消耗装备；默认设置值同步迁移；开发日志与 HTML 同步 |
| 2026-12-25 | 调整 | 按第十一轮反馈调整：悬浮背包更名为悬浮货箱（floating cargo pod），defName保留TV_Equip_CarryRack兼容旧存档；四向贴图重绘为无背带悬浮货舱（North/South/East/West），保留青色箱体与顶部双罐并加微弱悬浮光晕，参考True RPG Backpacks四向贴图与偏移；朝南时货箱在身后走下层，朝北与朝东/西改由PawnRenderer.RenderPawnAt后置补画，避免被小人身体遮挡；CarryScale由0.58调到0.62；斩击臂与电磁打击臂改用同一镜像基础造型生成后左右分割，轮廓与体量完全对称，右手斩击臂外沿加长条青色能量刃、左手电磁臂外沿加电磁发射环与铜金线圈，本体与_Held同步更新；开发日志与HTML同步 |
| 2026-12-27 | 修复 | 按第十二轮反馈修复：货箱四向位置重调（South 藏躯干北侧 z+0.34、y0.30，East 与 West 移到背侧 x∓0.42、y0.32、z+0.02，仅 North 走 RenderPawnAt 后置补画）；左右战斗臂各外倾 7°，悬浮炮箱与掩体箱收到 x±0.46、z+0.20 并各倾斜 5°，四件大件改为独立浮动周期、相位与摆动；新增 HediffComp_ArmWeapon 自动攻击（斩击臂 2.2 格内每 90tick 造成 18 切割伤害与 30 破甲，电磁臂 2.1 格内每 150tick 造成 12 钝击伤害与 20 破甲并附带眩晕与机械族 EMP，近战命中附带效果保留），补上挥臂位移旋转与青色斩击、电磁爆闪动画；浮游炮飞行改为距离×8（36到220tick）平滑缓动、返航 0.45 降到 0.10、超时 260tick，悬停目标朝佩戴者一侧约 3.1 格扇形，尖端朝向目标并从尖端枪口出光，开火带后坐与脉冲；TV_DeployedGear 补调 CompProjectileInterceptor.PostDraw 修复部署态护盾罩不显示，TV_PersonalField 加 drawWithNoSelection 与 minAlpha 0.15；HediffComp_GearSlots 去掉倒地自动回收，仅死亡时回收；睡眠、卧床或倒地时仅保留护理与康复套件显示；同步 Def、DefInjected 中英描述与开发日志 HTML |
| 2026-12-27 | 修复 | 按第十三轮反馈调整：浮游炮激光持续时间由 6tick 提高到 28tick，命中闪光同步到 28tick，每发间隔由 8tick 提高到 36tick，三瓣齐射过程清晰可见；移除 Pawn.ExitMap 时回收全部悬浮装备的逻辑，改为只调用 TV_FunnelSwarm.DismissFor 收起旧地图上的浮游炮实体，换地图、进运输舱或加入远行队后背心内的悬浮装备继续保留；确认 MapDrawLayer 在 MapDrawer.DrawMapMesh 中先于所有小人分区绘制，睡眠、卧床、倒地时显示的护理与康复套件仍在小人图层之后，不会浮到小人前面；同步开发日志 HTML，并补回上一轮日志缺失的中文内容 |
| 2026-12-27 | 修复 | 按第十四轮反馈调整：睡眠、卧床或倒地时，护理与康复套件从基础层移到 PawnRenderer.RenderPawnAt 后置补画，绘制在小人图层之前，不再被小人遮住；同步开发日志与 HTML |
| 2026-12-28 | 修复 | 按第十五轮反馈调整：悬浮货箱朝南位置由 z+0.34、y0.30 外移到 z+0.74、y0.28，真正挪到身后；两只战斗臂外移 BigArmX 0.74 到 0.95，背后两根柱子位置维持不变；新增 RenderPawnAt 后置 overlay 统一绘制战斗臂、North 货箱与两根柱子，朝北顺序为手臂→货箱→柱子（柱子最高遮住货箱），其他朝向顺序为柱子→手臂（两臂始终最前）；TV_DeployedGear 与 TV_DeployedFieldProjector 补 drawerType MapMeshAndRealTime，修复部署力场投射器不显示护盾罩；掩体投射器耗尽不再消失，0充能时部署按钮禁用，新增补充充能 Gizmo，每次消耗15钢铁与1零部件补1次，材料从背包与12格内常规储存区扣除；同步中英 Keyed、Def、DefInjected 描述，修复上一轮开发日志乱码与 HTML 结构并追加本轮记录 |
| 2026-12-28 | 修复 | 按补充反馈调整侧面显示：朝东（镜头看到右侧）只绘制右侧斩击臂，朝西（镜头看到左侧）只绘制左侧电磁打击臂，另一侧手臂隐藏避免穿帮；侧面时手臂移到身侧靠后位置（后移0.42、近侧压低0.10），挥击动画同步使用侧面起点；两根柱子一起移到身后（后移0.52）并沿纵深错开±0.27；同步开发日志与 HTML |
| 2026-12-28 | 修复 | 按第十七轮反馈调整：斩击臂射程由2.2格提高到3.5格，电磁打击臂由2.1格提高到3.3格，同步 HediffDef、ThingDef 与中英文描述；挥击动画时长由16tick提高到28tick，改为先前拉蓄力、再加速前冲、最后较慢平滑收回的分段曲线，前冲最大0.36格，斩击与电磁旋转幅度提高到42度与34度，手臂最大放大7%，并在命中瞬间叠加白芯爆闪；正面与侧面货箱不再上移到头顶，统一按背面高度（y0.55、z-0.08）贴在小人身后，正面与侧面仍由基础层画在小人图层之下并被小人遮挡，东侧与西侧只保留各自背侧 x±0.42；侧面两根柱子后移由0.52提高到0.78，纵深错开由±0.27扩大到±0.30，避免与战斗臂挤在一起；同步开发日志与 HTML |
| 2026-12-28 | 修复 | 按第十八轮反馈调整：两只战斗臂改用i2i补画侧视贴图，新增TV_Equip_BladeArm_East与TV_Equip_EMPArm_West，朝东只画右侧斩击臂侧视图、朝西只画左侧电磁打击臂镜像侧视图，静止与挥击动画共用侧视贴图；查明正面货箱盖人的根因是自定义贴图固定使用Transparent队列，晚于小人的Cutout渲染，改为Cutout并新增RenderPawnAt前置补画正面与侧面货箱，确保被小人遮住，朝北货箱仍在后置补画；侧面两根柱子改为前后错开并减小上下偏移，不再竖着叠成一根；部署态装备新增设为玩家派系，回收按钮不再因Faction为空而消失，旧存档空派系也放开回收，回收成功新增提示；同步中英Keyed并追加开发日志与HTML |
| 2026-12-28 | 修复 | 按第十九轮反馈调整：正面与侧面货箱改回辅助套件同一基础层绘制，自定义贴图沿用装备原有Shader，朝北仍后置；两只战斗臂侧视贴图改用更明确的正侧面i2i版本；侧面两根柱子统一浮沉、摆动与倾角，只沿水平前后错开，纵向高度一致；斩击臂挥砍改为原地大幅旋转，不再整条大臂前冲，电磁打击臂动画保持不变；删除力场投射器错误调用SetFaction的代码，修复回收时报错，睡眠、卧床或倒地时隐藏护盾罩子但保留拦截功能；同步追加开发日志与HTML |
| 2026-12-28 | 修复 | 按第二十轮反馈调整：睡眠、卧床或倒地时力场护盾不再隐藏，改为进入低功耗状态，罩子半径缩到一半并大幅降低透明度，仍保留完整拦截功能；重绘货箱South贴图，改为与East、North、West一致的宽扁横向胶囊造型与高度；修正战斗臂左右手映射，电磁打击臂为右手朝东可见，斩击臂为左手朝西可见，朝北背面视角左右同步互换，新增EMPArm_East与BladeArm_West侧视贴图并移除旧BladeArm_East、EMPArm_West；删除已取消的娱乐悬浮套件残留贴图GameSuite与GameSuite_Held，保留旧存档兼容Def并将贴图路径指向研究套件避免缺图报错；同步追加开发日志与HTML |
| 2026-12-28 | 修复 | 按第二十一轮反馈重绘斩击臂朝西侧视贴图TV_Equip_BladeArm_West：参考正面斩击臂设计与电磁打击臂侧视的体量姿态，改为左向正侧面，肩甲和前臂更粗壮，手臂斜度与电磁臂侧视一致，长条青色能量刃沿前臂外侧从肘部延伸过拳面，刃尖朝左下方；复查SetFaction报错，确认力场护盾生成路径已不再调用SetFaction，日志中仅保留修复前的旧报错；同步追加开发日志与HTML |
| 2026-12-28 | 修复 | 重做斩击臂朝西侧视贴图TV_Equip_BladeArm_West：直接以正面斩击臂为唯一造型参考重绘左向3/4侧视，保留大肩甲、双液压杆、粗壮分层前臂、机械拳与腕部青色圆灯，长条青色能量刃改为紧贴前臂外侧左缘纵向延伸至腕部，刀尖朝左下，整体更粗壮且接近直立，同步追加开发日志与HTML |
| 2026-12-28 | 修复 | 再次重做斩击臂朝西侧视贴图TV_Equip_BladeArm_West：以v4预览为基准保留刀刃顺着前臂外侧纵向贴合的构图，整体手臂加粗加壮，肩甲、上臂、前臂和拳头都更宽厚，刀刃向后侧移动少许并保留腕部青色圆灯，同步追加开发日志与HTML |
| 2026-12-28 | 修复 | 正面朝南时不再绘制悬浮货箱，避免货箱挡住小人头部，侧面保留基础层，朝北仍由后置补画；两只战斗臂攻击改为沿目标方向飞出再飞回，命中阶段到达目标点并保留斩击刀光与电磁爆闪，攻击距离不变；同步追加开发日志与HTML |
| 2026-12-28 | 优化 | 性能优化：削减每帧绘制路径的GC分配。TV_GearSlotLayer将RenderItem改为结构体并复用静态列表，缩放贴图与自定义贴图缓存改用整型缩放键和结构体键，去掉货箱贴图路径的每帧字符串拼接；IsGearHidden与IsRestingOrSleeping先用GearSlots组件过滤无关小人，再用不分配字符串的序号忽略大小写匹配替换ToLowerInvariant加Contains；DrawCarryPodOverlay先取槽位组件再判状态；TV_FunnelSwarm缓存1.06倍脉动贴图并每tick只计算一次炮箱位置；HediffComp_GearSlots去掉Linq闭包，改为普通循环检查背包；同步追加开发日志与HTML |
| 2026-12-29 | 调整 | 第二十四轮反馈：悬浮推进单元移速加成由0.5提高到0.8，中文名统一为「悬浮推进单元」（Thing、Hediff、设置分组与中英文描述同步，英文改为floating thruster unit，defName保持不变以兼容旧存档）；槽位装备菜单除背包外新增从身边12格内未禁用、未燃烧且可见的地面或储存区取用悬浮装备，解决婴儿无法拾取物品导致护理套装不进新生儿包被的问题；确认护理套件对婴儿的Play与Food需求维持持续生效，目前直接维持需求且不消耗食物或营养，无需额外营养补充；同步中英文Keyed与开发日志HTML |
| 2026-12-29 | 调整 | 悬浮推进单元移速加成由0.8提高到1.8；新增右键交互：选中殖民者后右键婴儿，可从该殖民者背包或身边12格地面取护理类辅助悬浮装备装进婴儿包被（新 FloatMenuOptionProvider_TVInstallSwaddleGear，复用了 GearEquipUtility.EquipFromProvider，需在12格内且包被有空槽）；补中英文右键菜单与失败提示；同步开发日志HTML |
\r\n| 2026-12-29 | 调整 | 新生儿包被改为两个槽位，仍只允许护理类（悬浮护理套件与悬浮康复套件）；移除上一轮的殖民者右键安装交互及对应提示文案；改为自动安装：玩家婴儿穿着新生儿包被且有空的槽位时，每约250 tick 自动从当前地图储存区或殖民者背包寻找可用的悬浮护理套件、悬浮康复套件并装入，殖民地没有可用装备时保持空槽；婴儿自己的悬浮装备窗口手动装入与卸下方式继续保留；同步中文描述与开发日志HTML |\r\n
| 2026-12-29 | 新增 | 第二十七轮反馈：悬浮炮新增自动攻击，佩戴者存活且未倒地时每30 tick扫描射程内最近的非倒地敌对目标，视线畅通且冷却结束、没有活动浮游炮时自动出击，不弹冷却或活动提示；保留手动发射按钮指定优先目标；同步中英文Hediff描述与按钮文案。另在核心模组乐活膳坊出餐终端新增访客自动购买：每250 tick扫描30格内可到达、饥饿低于65%且非敌对非囚犯非奴隶的其他派系类人访客，按FoodOptimality选餐并从买家及其所属商队成员背包扣银币，0倍时免费，出餐后放置终端旁并指派进食；新增0到3倍售价滑条gizmo（步长0.1，默认1倍）和检视面板售价行，倍率存档保存 |
| 2026-12-29 | 新增 | 第二十八轮反馈：移除部署形态装备的终端信号约束并保留旧存档兼容空壳；背心新增悬浮装备显示开关并随背心存档保存，装备窗口内切换；新增装备维修包及配方、装备窗口单件维修与战术整备台批量维修（已毁装备不可修）；新增1槽轻量数码背心，不占原服装层且不减速；新增战术整备台，含制作、维修、维修包存放与配装预设入口，殖民者维修免费、访客按维修包收费并软联动RimPay结算与云金库，QuantumNet网络覆盖时提高维修效率；每个殖民者可保存三套配装预设，应用时复用背包与12格附近取用并汇总缺件提示；模组设置页新增低耐久预警开关、默认20%可调阈值与自动维修开关，低耐久时提示并自动消耗背包维修包，无包时提示前往整备台；按品质色阶为环绕悬浮装备与部署形态装备叠加发光或压暗；研究解锁按微电子基础与精密装配重新分配，整备台加入全部相关配方；同步中英文Keyed、DefInjected与开发日志HTML |
| 2026-12-29 | 调整 | 第二十九轮反馈：每槽显示改为按槽单独保存，可与背心整体全隐/全显叠加，装备窗口底部调整为维修、本槽隐藏/显示、预设、全隐/全显四个按钮；新增轻量背心与战术整备台专属贴图并接入Def；所有背心与悬浮装备设为Spacer科技、ExoticMisc贸易标签与All贸易权限并降低生成权重，商人可在Outlander、商队与轨道商人处以低概率出售；新增GenerateGearFor后置补丁，非Spacer及以上派系生成时剥离TV背心、包被与悬浮装备；同步中英文Keyed |
| 2026-12-29 | 修复 | 修复战术整备台贴图：重绘为严格正交俯视的3格宽工作台，去掉斜向透视，改为384x160透明底贴图并把Def的drawSize调回(3.5,1.5) |
| 2026-12-29 | 调整 | 第三十轮反馈：按原版精密装配台一类工作台的视角与厚重感重绘战术整备台贴图，改为宽幅正俯视重体工作台，带厚金属桌沿、暗色前立面机柜与凸起的箱体、显示屏、工具塔、台钳和零件盘，依旧为384x160透明底并保持drawSize(3.5,1.5)；给rimworld-art-style技能补充规则，绘制名称、代码或类别接近原版及DLC的素材前优先查灰机wiki对应素材再动笔；同步开发日志HTML |
| 2026-12-30 | 新增 | 新增模组封面 `About/Preview.png`，采用1024x559用户提供图量化压缩为296426字节的PNG，低于700KB；同步开发日志HTML |
| 2026-12-30 | 修复 | 修复部署脚本：`deploy.ps1` 未传 `TargetDll` 时自动取对应版本Release DLL，避免静默跳过DLL复制；About改为逐项内容复制，避免目标目录已存在时嵌套成 `About\About`；重新构建部署后封面已到Mods目录，DLL与bin一致，Defs、Languages、Textures校验一致 |
| 2026-12-30 | 优化 | 重写 `About.xml` 描述：移除过时的P1骨架说明，按已实装内容分节介绍背心槽位、悬浮装备、维修与预设、战术整备台、联动协同；加入Core、RimPay、QuantumNet及Harmony的创意工坊可点击链接；同步开发日志HTML |
| 2026-12-30 | 修复 | 第三十一轮反馈整备台三项调整：贴图重排为480x160严格3:1透明画布，原384x160美术等比缩为360x150居中，alpha边界为66至414、5至155，Def的drawSize由(3.5,1.5)改为(3,1)，素材完全落在3x1格内；为整备台5个gizmo各绘专用图标TV_Gizmo_Bench_RepairColonists、RepairVisitors、OpenPresets、StoreKits、TakeKit，TVIcons新增BenchRepairColonists、BenchRepairVisitors、BenchOpenPresets、BenchStoreKits、BenchTakeKit属性和缺图回退，整备台与内置收纳组件不再借用通用装备图标；排查确认整备台清单为空的根因是所有配方带researchPrerequisite，未研究对应科技的存档中ITab_Bills会过滤掉全部配方，现移除所有配方级研究前置，仅保留整备台自身建造前置MicroelectronicsBasics，解锁整备台后19个配方直接可见；重新构建部署DLL并同步新版About.xml；同步开发日志HTML |
| 2026-12-30 | 重绘 | 第三十二轮反馈整备台透视：原贴图左右两侧为斜线梯形，现对整备台重新绘制为正俯视矩形，左右外边改为两条平行竖线并与3x1格左右边缘贴合，alpha边界为0至480、16至143，贴图仍为480x160，drawSize保持(3,1)；已重新部署同步贴图 |
| 2026-12-30 | 调整 | 第三十二轮反馈整备台精简为2x1制作维修工作台：移除储存功能，删除ThingComp_TVBenchStorage及csproj编译项，TVIcons删除BenchStoreKits与BenchTakeKit，删除对应两个gizmo图标和双语Keyed条目，维修包改为只从附近地面、储存建筑或殖民者背包消耗；Def的size与drawSize改为(2,1)，描述、DefInjected与About同步更新；重新生成2:1正俯视矩形整备台贴图480x240透明底，左右边垂直平行贴齐画布，alpha边界为0至480、15至234，保留维修箱、背心线框屏幕、工具坞、扳手、线缆、台钳与零件盘；MSBuild Release GameVer=17构建成功，部署后DLL为148992字节，65个文件校验一致；同步开发日志HTML |
| 2026-12-30 | 重绘 | 第三十三轮整备台2x1贴图重做：前版抠图重排出现设备比例与阴影错误、左上维修箱变小，弃用重排方案，改为将1920x640的正俯视校正底图整体等比压缩为480x240的2x1贴图，左右保持垂直平行贴边，alpha边界为0至480、26至222，顶部预留透明空间让箱子、屏幕与电钻高出桌沿，底部保留抽屉与前唇高度，设备比例、阴影与透视保持原画一致；已部署并校验一致，同步开发日志HTML |
| 2026-12-30 | 文档 | 第三十四轮反馈：About移除已删除的悬浮掌机（RiDS、RSP、Riwitch、Riwitch 2）旧条目，新增装备维修包获取说明（需在战术整备台或原版精密装配台制作，每个消耗10钢铁与1零部件，制作技能3），并新增存档兼容与安装说明（支持已有存档中途加入；移除前需先卸下回收悬浮装备、拆除整备台并清空相关物品；版本更新保留槽位、预设与耐久）；英文与中文维修包描述补充制作来源；部署同步About并校验哈希一致，同步开发日志HTML |
| 2026-12-30 | 修复 | 装备维修包改用独立显式RecipeDef（Make_TV_GearRepairKit，配方在战术整备台和精密装配台可见，继续用10钢铁与1零部件、制作技能3、工作量1200），移除ThingDef的recipeMaker避免依赖隐式生成；按rimworld-art-style与gpt-image-2 skill通过sakiko.dev图生图重绘维修包专用图标TV_GearRepairKit.png（128x128透明底金属装甲维修箱，青色扳手维修徽标，alpha边界8至120、21至107）并改用该贴图，不再借用护理套件图标；About删除独立存档兼容段落，将中途加入、移除前清理与更新保留槽位预设耐久简化并入开头介绍与背心段落；部署67个文件校验一致 |
| 2026-12-30 | 调整 | 第三十五轮反馈：维修包改为每个恢复装备全部耐久（RepairFractionPerKit改为1，封顶逻辑保留），同步中英文维修提示、维修包描述与About；13件悬浮装备改为按功能差异化配方，保留任意金属基材并分别消耗不同数量的零部件、玻璃钢、高级零部件或布料，工作量1500至6000、制作技能3至6分级；新增调试操作发全部传说悬浮装备到背包用于验证品质发光；About补齐品质显色说明并清理孤立[/list]标签；MSBuild GameVer=17构建成功，部署DLL为149504字节，67个文件哈希一致 |
| 2026-12-30 | 调整 | 第三十六轮反馈：维修包恢复比例改为最大耐久的88%；推进单元与悬浮炮耐久耗尽不再销毁，改为停机在损坏耐久下限，主功能按钮禁用、窗口显示已损坏，可用维修包修复，整备台与自动维修每件每轮只消耗一个维修包；护理套件、农业套件、杂务套件、康复套件与货箱配方中的布料改为黄金或白银并保留合理工作量技能梯度；同步中英文维修提示、维修包描述、About及新增已损坏提示；MSBuild GameVer=17构建成功，部署67个文件哈希一致 |
| 2026-12-30 | 调整 | 第三十七轮反馈：损坏装备发出红色消息提醒并自动收回背包，背包放不下时掉在脚边，保留品质、材质与损坏耐久；同步中英文提醒与维修包描述、About说明；MSBuild GameVer=17构建成功（DLL 150016字节），部署67个文件哈希一致 |
| 2026-12-30 | 修复 | 第三十八轮反馈：新增战术整备台专用WorkGiverDef（Crafting工作类型），恢复工作台正常制作与右键优先制作选项；斩击臂与电磁打击臂新增背面水平镜像贴图并镜像旋转角；同一背心每种悬浮装备限装一件（装备入口、配装预设与回收投送均拦截，并同步过滤槽位菜单）；槽位装备菜单改为按具体物品实例列出品质、材质、耐久百分比与背包或附近位置，可直接装备选中的那件；中英文新增提示同步；MSBuild GameVer=17构建成功（DLL 152064字节），部署71个文件哈希一致 |
| 2026-12-30 | 修复 | 第三十九轮反馈：侧面悬浮货箱改由 RenderPawnAt 后置补画，并按货箱、柱子、两臂的顺序置于侧面悬浮件最底层，不再遮住臂和柱子；正面仍不绘制货箱，未落地时保留基础层兜底，朝北层级不变；同步更新绘制注释与开发日志；MSBuild GameVer=17构建成功（DLL 152576字节），部署71个文件哈希一致 |
| 2027-01-01 | 新增 | 第四十轮反馈：配装预设新增三套全殖民地共享的通用方案（随存档保存，旧存档读入自动补齐槽位），个人方案与通用方案共用构建与应用逻辑；所有殖民者在装备窗口的配装预设菜单中可直接保存、应用、覆盖或删除通用方案，整备台的预设入口同样可用；应用通用方案沿用优先背包、其次12格附近的取用规则，缺少装备时汇总提示；同步中英文Keyed（通用方案名称与保存、删除、应用、缺件提示，预设悬浮提示）与About说明；MSBuild GameVer=17构建成功（DLL 154112字节），部署71个文件哈希一致 |
| 2027-01-01 | 修复 | 修复悬浮货箱负重加成未生效：游戏1.7的MassUtility.Capacity直接按体型乘35计算，不再读取携带能力属性，新增Harmony补丁在Capacity上补回设置里的负重加成，保留原有携带能力属性补丁，设置调整后实际负重上限与装备页负重显示同步生效；悬浮货箱主图标与持有态贴图替换为新造型正面图；修复研究套件把severity当协同档位使用却显示耐久数值与耐久条的问题，健康提示、槽位管理窗口与悬浮提示改为显示已穿戴数码设备件数及研究速度加成；同步DEVLOG；MSBuild GameVer=17编译成功，DLL 154624字节，71个文件哈希一致 |
| 2027-01-01 | 修复 | 悬浮装备品质光效调整：一般品质不叠加任何颜色保持贴图原貌，极差与差品质压暗幅度和良好以上彩色柔光色调重新调整；悬浮推进单元的移速加成从HediffDef移到模组设置，新增移速加成滑条默认1.8范围0到5，通过Harmony补丁按设置动态加到MoveSpeed并同步清理缓存；同步中英文键值；MSBuild GameVer=17编译成功，DLL 155648字节 |
| 2027-01-01 | 设置 | 模组设置页顶栏右上角新增常驻的恢复默认按钮，不受右栏滚动影响，与底部运维卡片共用同一重置流程：清空输入缓存、恢复全部参数默认值并刷新携带能力与移速缓存、保存设置并触发保存提示；MSBuild GameVer=17编译成功，部署DLL 156160字节，哈希一致 |
| 2027-01-02 | 新增 | 新增两款背部翅膀飞行背包装备：飞翼零式EW羽翼背包（TV_Equip_WingZero / TV_Hediff_WingZero）与强袭自由光之翼背包（TV_Equip_StrikeFreedom / TV_Hediff_StrikeFreedom），并生成正面及左右侧面透视贴图（TV_Equip_*、_East、_West）。两款翅膀占1格机动槽，与悬浮推进单元同组互斥（IsFlightGear/HasFlightGear），全图低空悬浮与影子上浮生效；朝南/东西在小人图层下从背后展开，朝北在RenderPawnAt后置贴背内层显示；跳跃与浮游炮组件支持useSettings独立配置且按钮图标动态读取装备贴图；飞翼零式EW具备零式系统属性加成与18格飞跃，强袭自由具备极速、22格飞跃与8枚超级龙骑兵自动/手动齐射；同步中英文Keyed、DefInjected并完成MSBuild GameVer=17编译与1.7部署 |
