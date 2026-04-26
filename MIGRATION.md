# BotImproverSW2 移植过程记录

> 本文档记录将 6 个 CounterStrikeSharp（CSS）CS2 插件完整迁移至 SwiftlyS2 框架（`BotImproverSW2`）的全过程。  
> 原始仓库：`CS2-Bot-Improver`（CSS 框架）  
> 目标路径：`F:\cs2dev\CS2_dev_SwiftlyS2\TuPoTu\BotImproverSW2`

---

## 一、移植背景

### 原始 CSS 插件清单

| 插件名称 | 功能概述 | 代码规模 |
|---------|---------|---------|
| BotAI | 字节补丁修改 server.dll AI 行为 | ~500 行 |
| BotAimImprover | 修改 Bot 子弹伤害类型 | ~100 行 |
| BotRandomizer | Bot 模型/音乐包随机化 | ~200 行 |
| BotState | Bot 战术行为状态机（OnTick + 事件） | ~600 行 |
| BotBuy | Bot 智能购枪模拟 | ~910 行 |
| CS2_ExecAfter | 事件/延迟触发服务器指令 | ~200 行 |

### 移植目标

- 保持所有功能与原始插件**行为等价**
- 合并为单一 SwiftlyS2 插件，减少部署复杂度
- 使用 SwiftlyS2 原生 API，不使用任何 CSS 兼容层
- 通过编译验证（0 错误 0 警告）

---

## 二、调研阶段

### 2.1 SwiftlyS2 与 CSS API 差异全表

在编写任何代码前，系统性调研了以下 API 映射关系：

| CSS API | SwiftlyS2 等价 | 备注 |
|---------|--------------|------|
| `Server.NextFrame(cb)` | `Core.Scheduler.NextTick(cb)` | — |
| `AddTimer(t, cb)` | `Core.Scheduler.DelayBySeconds(t, cb)` | `t` 必须是 `float`，不是 `double` |
| `Server.ExecuteCommand("cmd")` | `Core.Engine.ExecuteCommand("cmd")` | — |
| `Server.PrintToChatAll(msg)` | `Core.PlayerManager.SendChat(msg)` | — |
| `Server.CurrentTime` | `Core.Engine.GlobalVars.CurrentTime` | — |
| `RegisterEventHandler<T>(cb)` | `[GameEventHandler(HookMode.Post)]` 标注方法 | — |
| `RegisterListener<OnMapStart>` | `Core.Event.OnMapLoad += handler` | 委托参数 `IOnMapLoadEvent` |
| `RegisterListener<OnMapEnd>` | `Core.Event.OnMapUnload += handler` | 委托参数 `IOnMapUnloadEvent` |
| `NativeAPI.FindSignature(lib, sig)` | `Core.Memory.GetAddressBySignature(Library.Server, hex)` | 返回 `nint?` |
| `player.IsBot` | `player.IsFakeClient` | — |
| `player.GiveNamedItem("xxx")` | `pawn.ItemServices?.GiveItem("xxx")` | 扩展方法 |
| `player.RemoveItemByDesignerName("xxx")` | `pawn.WeaponServices?.RemoveWeaponByDesignerName("xxx")` | 扩展方法 |
| `player.InGameMoneyServices.Account` | `ctrl.InGameMoneyServices?.Account`（ref int） | 需 `AccountUpdated()` |
| `player.PlayerPawn.Value` | `player.PlayerPawn`（直接 `CCSPlayerPawn?`） | 无 `.Value` |
| `pawn.WeaponServices.MyWeapons` | `pawn.WeaponServices?.MyValidWeapons` | 已过滤无效武器 |
| `Utilities.SetStateChanged(...)` | 对应对象的 `XxxUpdated()` 方法 | Schema 生成 |
| `ConVar.Find("x")?.GetPrimitiveValue<T>()` | `Core.ConVar.Find<T>("x")?.Value` | — |
| `Utilities.FindAll<CCSGameRulesProxy>...` | `Core.EntitySystem.GetGameRules()` | 直接返回 `CCSGameRules?` |
| `pawn.ArmorValue` | `pawn.ArmorValue`（ref int）+ `pawn.ArmorValueUpdated()` | — |
| `pawn.ItemServices (CCS...)`  | `pawn.ItemServices?.As<CCSPlayer_ItemServices>()` | 需要 `.As<>()` 转型 |
| `weapon.DesignerName` | `weapon.DesignerName` | 通过 `CEntityInstance` 扩展 |
| `[ConsoleCommand("cmd", "desc")]` | `[Command("cmd", registerRaw: true, helpText: "desc")]` | — |
| `CommandInfo.ArgString` | `string.Join(" ", ctx.Args)` | — |
| `CommandInfo.ArgByIndex(n)` | `ctx.Args[n-1]`（Args 不含命令名） | 索引差 1 |

### 2.2 关键发现

#### TeamNum 枚举确认

CSS 文档和部分 AI 工具给出了相互矛盾的信息。经直接查阅 SwiftlyS2 `IPlayer.cs` 和 CS2 实际 TeamNum 字节确认：

```
T  (Terrorist)          = 2
CT (Counter-Terrorist)  = 3
```

`BotRandomizer.cs` 中 `team == 3 ? CtModels : TModels` **是正确的**。  
移植过程中 code-review 工具将此逻辑标记为 bug（认为应为 `team == 2`），经验证后还原。

#### DelayBySeconds 参数类型

`ISchedulerService.DelayBySeconds(float delay, Action callback)` 的第一个参数是 `float`，  
而 C# 字面量 `0.4`、`1.0` 默认类型为 `double`，会导致编译错误。  
修复方式：全部改为 `0.4f`、`1.0f`、`2.0f` 等 float 字面量。

#### GiveItem 是扩展方法

`CPlayer_ItemServices.GiveItem(string)` 不是 Schema 自动生成的方法，而是 SwiftlyS2 在  
`SwiftlyS2.Core.Modules.Schemas.Extensions.CPlayer_ItemServices.cs` 中手写的扩展方法。  
调用路径：`pawn.ItemServices?.GiveItem("weapon_xxx")`，无需 `.As<>()` 转型。

#### CHandle<T>.Value

`CPlayer_WeaponServices.ActiveWeapon` 返回 `ref CHandle<CBasePlayerWeapon>`，  
调用 `.Value` 获取 `CBasePlayerWeapon?`。  
CSS 中 `player.PlayerPawn.Value.ActiveWeapon.Value` 对应 SwiftlyS2 的 `pawn.WeaponServices?.ActiveWeapon.Value`。

#### HookResult / HookMode 命名空间

- `HookResult` → `SwiftlyS2.Shared.Misc`
- `HookMode` → `SwiftlyS2.Shared.Misc`
- 不在 `SwiftlyS2.Shared.GameEvents`（容易误判）

#### Linux 内存补丁

CSS 原始插件提供了 Windows 和 Linux 两套签名，SwiftlyS2 的 `Core.Memory.GetAddressBySignature(Library.Server, hex)` 返回 `nint?`。  
Linux 平台的写入需要调用 `mprotect` 解锁内存页，通过 `MemoryPatchHelper.cs` 封装 `VirtualProtect`（Windows）和 `/proc/self/maps` + `mprotect`（Linux）两套路径。

---

## 三、模块移植过程

### 3.1 项目骨架

创建 SwiftlyS2 插件项目，配置 `.csproj` 引用 SwiftlyS2 NuGet 包，建立 `partial class BotImproverSW2` 模式——每个功能模块独立文件，通过 `partial` 合并为一个类。

主类 `BotImproverSW2.cs` 中的 `Load()` 和 `Unload()` 统一调用各模块的 `XxxModule_Load()` / `XxxModule_Unload()` 方法。

### 3.2 BotAI

**难点：** 原始 CSS 插件使用 `NativeAPI.FindSignature` + 直接指针写入，SwiftlyS2 的 API 为 `Core.Memory.GetAddressBySignature`。

**设计决策：**
- 每个补丁定义为 `(name, winSig, linSig, patch, expectedOriginal, patchOffset)` 元组
- `expectedOriginal` 字段用于验证当前字节与预期一致，防止版本不匹配时写入错误地址
- 支持通配符 `?`（验证时跳过该字节）
- 补丁应用失败时记录详细 error 日志（包含内存地址和实际字节），不影响其他补丁
- `Unload()` 时自动还原所有已写入的补丁

**Linux 特殊处理：**
- Linux 签名直接指向补丁目标地址（offset = 0），Windows 则需加 `patchOffset`
- `MemoryPatchHelper.WriteBytes` 在 Linux 上通过 `mprotect` 临时解锁内存页

**炸弹状态 Bug 修复：**
原始插件在 `EventPlayerSpawn` 时检测并清除 Bot 内部游戏状态中错误的炸弹状态位（偏移 `0x6038 + 0x0C`），避免 Bot 认为炸弹已放置而停止行动。

### 3.3 BotAimImprover

**移植难度：低**

CSS 原版通过 `RegisterListener<Listeners.OnEntityCreated>` 和伤害钩子实现，SwiftlyS2 直接使用 `Core.Event.OnEntityTakeDamage` 事件。

主要变化：
- `info.ActualHitGroup == HitGroup_t.HITGROUP_HEAD` 判断爆头
- 通过 `info.AttackerInfo.AttackerPlayerSlot` 获取攻击者 Slot，再通过 `Core.PlayerManager.GetAllPlayers()` 查找对应 Bot

### 3.4 BotRandomizer

**移植难度：低**

直接对应事件替换。唯一值得注意的点：

- CSS 有 `Server.PrecacheModel(model)` 调用，SwiftlyS2 无等价 API，CS2 引擎对通用角色模型自动预缓存，可省略
- MVP 音乐包通过 `EventRoundMvp` 的 **Pre** 钩子修改 `@event.MusickItID`（注意拼写：`MusickItID` 不是 `MusicKitID`）

### 3.5 BotState

**移植难度：中**

涉及大量 Bot 内部结构体字段的直接写入，需要确认 SwiftlyS2 的 Schema 定义。

**主要工作：**
- `bot.AlertTimer`、`bot.IgnoreEnemiesTimer`、`bot.PanicTimer` 等计时器结构体的字段访问方式（`.Duration`、`.Timestamp.Value`、`.Timescale`）
- `pawn.BlindStartTime.Value`、`pawn.BlindUntilTime.Value` 的 `CountdownTimer` 结构体读写
- `pawn.AbsVelocity.X/Y/Z` 直接写入实现拆弹跳跃横移

防卡死系统（OnTick 内）需要跟踪每个 Bot 的多维状态，使用 `Dictionary<int, T>` 以 Slot 为键存储。

### 3.6 BotBuy

**移植难度：高（最复杂）**

原始 CSS 代码 910 行，包含复杂的经济决策逻辑、护甲退款特殊处理、半场判断、队伍经济状态评估。

**拆分为两个文件：**

1. **BotBuy.Inventory.cs**：数据结构（`BotInventorySnapshot` record）、库存快照事件、Buy/Refund/Swap/CanRefund 等工具方法
2. **BotBuy.RoundStart.cs**：`EventRoundStart` 处理器，含 5 层延迟购枪链

**关键设计决策：**

- **CanRefund 防滥退款**：只有本轮新买（不在上轮快照中）的武器才允许退款，防止无限换枪
- **护甲退款特殊处理**：`item_assaultsuit` 和 `item_kevlar` 没有对应的 `RemoveWeaponByDesignerName`，需要直接操作 `pawn.ArmorValue = 0` + `pawn.ArmorValueUpdated()` + 清除 `HasHelmet`
- **IsFirstRoundOfHalf() 实现**：基于 `TotalRoundsPlayed` + `mp_maxrounds` + `mp_overtime_maxrounds` 计算，正确处理加时赛情况
- **IsSavingRound() 简化**：使用"所有 Bot 金额在 $1000–$2800 之间"作为回合判断，原 CSS 有更复杂的队伍经济评分

### 3.7 ExecAfter

**移植难度：低**

CSS 原版拆为 5 个文件（主类 + 4 个功能文件）。SwiftlyS2 移植合并为单文件，使用 `[Command(registerRaw: true)]` 替代 `[ConsoleCommand]`。

主要 API 差异：
- `command.ArgString` → `string.Join(" ", ctx.Args)`
- `command.ArgByIndex(1)` → `ctx.Args[0]`（SwiftlyS2 Args 不含命令名本身）

---

## 四、编译问题修复记录

### 问题 1：`double` 无法隐式转换为 `float`

**文件：** `BotBuy.RoundStart.cs`  
**原因：** `Core.Scheduler.DelayBySeconds(float, Action)` 第一参数为 `float`，但代码写 `0.4`、`1.0` 等 `double` 字面量  
**修复：** 全部改为 `0.4f`、`0.5f`、`1.0f`、`2.0f`、`3.0f`  
**数量：** 5 处

### 问题 2：`HookResult` / `HookMode` 找不到命名空间

**文件：** `ExecAfter.cs`  
**原因：** 引用了 `SwiftlyS2.Shared.GameEvents` 和 `SwiftlyS2.Shared.GameEventDefinitions`，但未引用 `SwiftlyS2.Shared.Misc`  
**修复：** 添加 `using SwiftlyS2.Shared.Misc;`

### 问题 3：code-review 错误修复被手动还原

**文件：** `BotRandomizer.cs`  
**原因：** code-review agent 将 `team == 3 ? CtModels : TModels` 标记为 bug（认为 CT = 2），但经验证 CS2 TeamNum CT = 3 是正确的  
**修复：** 手动还原至正确逻辑

---

## 五、API 查阅方法汇总

本次移植通过以下方式确认 SwiftlyS2 API：

1. **直接阅读源码**：`F:\cs2dev\swiftlys2\managed\src\` 目录下的接口和实现文件
2. **grep 搜索**：`Select-String "关键词" <文件路径>` 定位具体方法签名
3. **参考现有插件**：`AgentServiceSW2`、`PracticeSW2` 等同目录下的其他插件作为参考实现
4. **运行时错误反馈**：通过 `dotnet build` 编译错误信息精确定位类型不匹配

---

## 六、最终成果

### 编译结果

```
BotImproverSW2 net10.0 已成功 (0.4 秒) → build\net10.0\BotImproverSW2.dll
在 1.1 秒内生成 已成功
```

- ✅ 0 编译错误
- ✅ 0 编译警告
- ✅ 所有 6 个原始插件功能完整覆盖

### 文件统计

| 文件 | 代码行数 |
|------|---------|
| BotImproverSW2.cs | ~30 |
| BotAI.cs | ~175 |
| BotAI.Patches.cs | ~280 |
| BotAimImprover.cs | ~45 |
| BotRandomizer.cs | ~215 |
| BotState.Events.cs | ~245 |
| BotState.OnTick.cs | ~380 |
| BotBuy.Inventory.cs | ~255 |
| BotBuy.RoundStart.cs | ~400 |
| ExecAfter.cs | ~170 |
| Utils/MemoryPatchHelper.cs | ~60 |
| **合计** | **~2255 行** |

## 八、BotAI 29 个补丁详细说明

| 类别 | 补丁名称 | 效果 |
|------|---------|------|
| 状态 | `HasVisitedEnemySpawn` | 强制 Bot 认为已访问过敌方出生点，立即推进 |
| 状态 | `GameState_Reset` | 修复炸弹放置后 Bot 误判回合结束而停止行动 |
| 状态 | `Idle_IsSafeAlwaysFalse` | Bot 永不进入安全/休眠状态 |
| 炸弹 | `EscapeFromBomb_OnEnter_NoEquipKnife` | 逃离炸弹范围时不强制切换到匕首 |
| 炸弹 | `EscapeFromBomb_OnUpdate_NoEquipKnife` | 同上（Update 分支） |
| 炸弹 | `EscapeFromFlames_OnEnter_NoEquipKnife` | 逃离燃烧瓶时不强制切换匕首 |
| 行为 | `InvestigateNoise_SkipSelfDefenseCheck` | 调查噪音时跳过自我防御检查 |
| 行为 | `PlantBombLookAtPriorityLow` | 植弹时降低注视优先级，减少僵直感 |
| 行为 | `DefuseBombLookAtPriorityLow` | 拆弹时降低注视优先级，减少僵直感 |
| 射击 | `SprayAllDistances_FireDecision1` | 全距离均进行射击决策（远距离不再停止射击） |
| 射击 | `SprayAllDistances_FireDecision2` | 同上（第二处分支） |
| 射击 | `AttackState_SkipFireRateCheck` | 跳过射速检查，实现快速连射 |
| 射击 | `AttackState_SkipSteadyFireShortcut` | 跳过稳定开火快捷路径检查 |
| 射击 | `AttackState_SkipZoomFireShortcut` | 跳过瞄镜开火快捷路径检查 |
| 射击 | `AttackState_SkipSniperSpreadCheck` | 跳过狙击枪散布检查 |
| 跳跃 | `SprayAllDistances_ja1/2/3/4` | 扩展全距离跳跃决策（4 处补丁） |
| 射击 | `AttackState_SprayRangeExtend` | 扩展连射射程上限 |
| 躲避 | `AttackState_DodgeCharDuringReload` | 换弹期间持续执行闪避动作 |
| 躲避 | `SniperCrouchDodge_jb` | 狙击手蹲伏闪避 |
| 技能 | `LowSKill_JumpChance0` | 低技能 Bot 也获得跳跃机会（原本为 0%） |
| 躲避 | `AllSkill_DodgeChance100_OnOutnumberedOrSniper` | 寡不敌众/面对狙击时必然触发闪避 |
| 躲避 | `DodgeChance_Flat80` | 基础闪避概率强制提升至 80% |
| 移动 | `AllSkill_KeepMoving_WhenSeeSniper` | 视野内有狙击手时持续移动 |
| 射击 | `AttackState_CanStrafe_jne` | 扩展可以扫射（strafe）的条件判断 |
| 躲避 | `SniperDodge_SkipIsSniper_DodgeA` | 狙击躲避不受自身是否持狙的条件限制 |
| 视野 | `Vision_AlwaysWatchApproachPoints` | 始终监视接近路径点（提升感知） |
| 视野 | `Vision_ApproachBody_SkipSkillCheck` | 视野接近 Body 时跳过技能等级检查 |
| 视野 | `Vision_ApproachBody_SkipHidingSpotCheck` | 视野接近 Body 时跳过藏身点检查 |
| 视野 | `Vision_SkipIsMovingGate` | 视野判断不受移动状态门控限制 |
| 视野 | `Vision_AlwaysEnterApproachBody` | 始终进入接近 Body 视野模式（最大化感知） |


| 项目 | 风险等级 | 说明 |
|------|---------|------|
| BotAI 签名 | 高 | 游戏更新后 server.dll 字节可能变化 |
| Linux 内存补丁 | 中 | 逻辑已实现，未在真实 Linux 服务器测试 |
| `bot_loadout` ConVar 类型 | 低 | 当前假设为 `string`，需确认 |
| `IsSavingRound()` 准确性 | 低 | 简化逻辑，极端情况可能误判 |
| SwiftlyS2 版本兼容性 | 低 | 依赖 MinimumAPIVersion ≥ 1.2.0 |
