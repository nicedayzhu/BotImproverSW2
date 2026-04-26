# BotImproverSW2

CS2 SwiftlyS2 插件 — 全方位提升服务器 Bot 表现，包含 AI 增强、瞄准改进、外观随机化、智能购枪和定时指令执行。

> 本插件是对 6 个原 CounterStrikeSharp (CSS) 插件的合并移植：  
> `BotAI` · `BotAimImprover` · `BotRandomizer` · `BotState` · `BotBuy` · `CS2_ExecAfter`

---

## 环境要求

| 依赖 | 版本 |
|------|------|
| CS2 服务器 | 最新版 |
| SwiftlyS2 | MinimumAPIVersion ≥ 1.2.0 |
| .NET | 10.0+ |
| 操作系统 | Windows（主要）/ Linux（部分功能需验证） |

---

## 安装

### 方式 A：使用构建脚本（推荐）

```bat
cd F:\cs2dev\CS2_dev_SwiftlyS2\TuPoTu\BotImproverSW2
build_and_deploy.bat
```

脚本会自动执行 Release 构建并将 `BotImproverSW2.dll` 复制到：

```
F:\csgoserver_win\cs2\game\csgo\addons\swiftlys2\plugins\BotImproverSW2\
```

### 方式 B：手动构建

```bat
dotnet build .\BotImproverSW2.csproj --configuration Release -o publish
copy publish\BotImproverSW2.dll <服务器路径>\addons\swiftlys2\plugins\BotImproverSW2\
```

---

## 功能模块

### 🤖 BotAI — Bot AI 核心增强

通过内存字节补丁修改 CS2 `server.dll`，解除 Bot AI 的内置限制。

**效果（29 个补丁分类）：**

| 类别 | 补丁名称 | 效果 |
|------|---------|------|
| 状态 | `HasVisitedEnemySpawn` | 强制 Bot 认为已访问过敌方出生点，立即推进 |
| 状态 | `GameState_Reset` | 修复 Bot 误判回合已结束而停止行动 |
| 状态 | `Idle_IsSafeAlwaysFalse` | Bot 永不进入安全/休眠状态 |
| 炸弹 | `EscapeFromBomb_OnEnter_NoEquipKnife` | 逃离炸弹时不强制切换到匕首 |
| 炸弹 | `EscapeFromBomb_OnUpdate_NoEquipKnife` | 同上（Update 分支） |
| 炸弹 | `EscapeFromFlames_OnEnter_NoEquipKnife` | 逃离燃烧瓶时不强制切换匕首 |
| 行为 | `InvestigateNoise_SkipSelfDefenseCheck` | 调查噪音时跳过自我防御检查 |
| 行为 | `PlantBombLookAtPriorityLow` / `DefuseBombLookAtPriorityLow` | 植/拆弹时降低注视优先级（减少僵直） |
| 射击 | `SprayAllDistances_FireDecision1/2` | 全距离均进行射击决策（不因距离远而停止） |
| 射击 | `AttackState_SkipFireRateCheck` | 跳过射速检查，实现快速连射 |
| 射击 | `AttackState_SkipSteadyFireShortcut` | 跳过稳定开火快捷路径检查 |
| 射击 | `AttackState_SkipZoomFireShortcut` | 跳过瞄镜开火快捷路径检查 |
| 射击 | `AttackState_SkipSniperSpreadCheck` | 跳过狙击枪散布检查 |
| 跳跃 | `SprayAllDistances_ja1/2/3/4` | 扩展全距离跳跃决策 |
| 射击 | `AttackState_SprayRangeExtend` | 扩展连射范围 |
| 躲避 | `AttackState_DodgeCharDuringReload` | 换弹时持续闪避 |
| 躲避 | `SniperCrouchDodge_jb` | 狙击手蹲伏闪避 |
| 技能 | `LowSKill_JumpChance0` | 低技能 Bot 也有跳跃机会 |
| 躲避 | `AllSkill_DodgeChance100_OnOutnumberedOrSniper` | 寡不敌众/面对狙击时必然闪避 |
| 躲避 | `DodgeChance_Flat80` | 基础闪避概率提升至 80% |
| 移动 | `AllSkill_KeepMoving_WhenSeeSniper` | 看见狙击手时持续移动 |
| 射击 | `AttackState_CanStrafe_jne` | 扩展扫射条件 |
| 躲避 | `SniperDodge_SkipIsSniper_DodgeA` | 狙击躲避不受自身是否持狙的限制 |
| 视野 | `Vision_AlwaysWatchApproachPoints` | 始终监视接近路径点 |
| 视野 | `Vision_ApproachBody_SkipSkillCheck` | 视野接近 Body 时跳过技能等级检查 |
| 视野 | `Vision_ApproachBody_SkipHidingSpotCheck` | 视野接近 Body 时跳过藏身点检查 |
| 视野 | `Vision_SkipIsMovingGate` | 视野不受移动状态限制 |
| 视野 | `Vision_AlwaysEnterApproachBody` | 始终进入接近 Body 视野模式 |

**平台说明：**
- Windows：通过十六进制签名定位目标字节后 `VirtualProtect` + `Marshal.Copy` 写入
- Linux：通过独立签名 + `/proc/self/maps` 解析 mmap 后写入

**日志示例：**
```
[BotAI] Applied 29/29 patches.
```

> ⚠️ 游戏更新后如果 `server.dll` 版本变化，部分签名可能失效。  
> 失效补丁会记录 error 日志但不影响其他补丁和插件启动。

---

### 🎯 BotAimImprover — Bot 瞄准强化

通过钩挂 `OnEntityTakeDamage` 事件，将 Bot 造成的非爆头子弹伤害标记类型从 `DMG_BULLET` 改为 `DMG_GENERIC`，绕过 CS2 对子弹伤害的距离衰减计算，使 Bot 在中远距离也能造成标准伤害。

> 爆头伤害不受影响，保留原始机制。

---

### 🎭 BotRandomizer — Bot 外观 & 音乐包随机化

每当 Bot 生成（`EventPlayerSpawn`）时自动分配：

- **角色模型**（每局地图固定，换队后重新随机）
  - CT 侧：35 种模型（Diver / FBI / Gendarmerie / SAS / SEAL Team 6 / SWAT）
  - T 侧：43 种模型（Balkan / Jungle Raider / Leet / Phoenix / Professional）
- **音乐包 ID**（1–96，跳过部分未使用 ID）
  - MVP 播放时通过 Pre 钩子注入正确 MusicKitID

---

### 🧠 BotState — Bot 战术行为状态机

在每帧 `OnTick` 中强制写入 Bot 的内部状态字段，配合多个游戏事件钩子实现复杂战术行为。

**每帧持续写入：**
| 字段 | 值 | 效果 |
|------|----|------|
| `IsSleeping` | `false` | 永不休眠 |
| `AllowActive` | `true` | 保持激活 |
| `IsRapidFiring` | `true` | 快速开火 |
| `PeripheralTimestamp` | `0` | 无周边感知延迟 |
| `FireWeaponTimestamp` | `0` | 立即开火 |
| `AlertTimer` | `600s` | 持续警觉 |
| `IgnoreEnemiesTimer` | `0` | 不忽视敌人 |
| `PanicTimer` | `0` | 不慌乱 |
| `IsEnemySniperVisible` | `true` | 触发闪避行为 |

**事件驱动行为：**

| 事件 | 行为 |
|------|------|
| `EventPlayerHurt`（Bot受伤） | 临时扩展烟雾透视距离（100→4000，1秒后复原），解决 Bot 被击中后不会透过烟雾的问题 |
| `EventPlayerBlind`（Bot被闪） | 60% 概率清除闪光效果（减少闪光对 Bot 的不公平影响） |
| `EventWeaponFire`（Bot开枪） | 按武器类型概率触发下蹲（Negev 90%、步枪 50%、手枪 20%–30%） |
| `EventBombPlanted`（炸弹放置） | 给所有存活 Bot 设置 40 秒追赶计时器并强制跑步 |
| `EventBombBegindefuse`（开始拆弹） | 66% 概率让 Bot 跳跃横移，模拟人类拆弹防被击杀行为 |
| `EventDoorOpen/Close` | 设置 1 秒冷却，防止 Bot 被门卡住时反复触发移动事件 |
| `EventPlayerSpawn` / `EventRoundFreezeEnd` | 重置 `SafeTime = 0`，清除 `HasVisitedEnemySpawn = true` |

**防卡死系统（OnTick 内）：**
- 静止 > 2 秒检测：强制跳跃或随机移动
- 梯子退出检测：离开梯子后锁定向前 0.5 秒防止回头
- 周期性重新规划（`repath`）：每 8 秒触发一次

---

### 💰 BotBuy — 智能购枪系统

模拟人类玩家经济决策，在 `EventRoundStart` 触发后以 5 个时间延迟层执行购枪逻辑。

#### 购枪流程

| 延迟 | 内容 |
|------|------|
| 立即 | HKP2000 → USP-S（CT，80%），AUG → M4A1/M4A1-S（47/47/6%）|
| 0.4s | 经济回合检测、手枪轮购枪、P90/XM1014 变体替换 |
| 0.5s | 大优势升级（$5200+，10% 自动狙，4% M249）、SSG08 替换 |
| 1.0s | 护甲保留（40–99 护甲值时退款当轮新购护甲并还原旧值） |
| 2.0s | CT Bot 购买拆弹器（需余额 ≥ $2800） |
| 3.0s | 有钱 Bot（>$2900）向穷 Bot（<$2800）分枪 |

#### 库存记忆系统

- 每局回合结束时快照所有 Bot 的武器列表、金钱和护甲值
- 只有**本回合新买**的武器才允许退款（防止免费换装）
- Bot 死亡或断线时自动清除快照

#### 特殊模式兼容

- 检测 `bot_loadout` ConVar：非空时（如 Scouts 模式）跳过所有购枪逻辑

#### 手枪轮详情

**竞技模式（$800）：**
- CT：50% 防弹衣，15% 双枪，10% P250，8% 沙鹰，8% CZ75，7% 五七，2% 左轮
- T：45% 防弹衣，15% Tec-9，12% P250，10% 沙鹰，8% CZ75，6% MAC-10，2% 左轮

**休闲模式（$1000）：** 比例略有调整，偏向防弹衣

---

### 🎚️ BotDifficulty — Bot 难度动态切换

无需重启服务器或手动替换 VPK 文件，通过服务器命令即可切换 Bot 难度，**下次换图后生效**。

#### 工作原理

CS2 每次换图时 `CCSBotManager::ServerActivate` 都会重新从 `GAME` 搜索路径加载 `botprofile.db`。插件启动时通过 `GameFileSystem.AddSearchPath` 将选定难度的 `botprofile.db` 目录注入到搜索链最前端（优先级高于 `overrides/botprofile.vpk`），因此换图后会自动读取到我们的版本。

#### 难度档位

| 档位 | 描述 |
|------|------|
| `easy` | 低难度 Bot（对应原 `overrides/Low/botprofile.db`，~118 KB） |
| `medium` | 中等难度 Bot（对应原 `overrides/Medium/botprofile.db`，~415 KB）**（默认）** |
| `hard` | 高难度 Bot（对应原 `overrides/High/botprofile.db`，~119 KB） |

#### 命令（仅服务器控制台/RCON）

> 为避免与 CS2 内置 `bot_difficulty` 命令冲突，插件命令使用 `bi_` 前缀。

| 命令 | 说明 |
|------|------|
| `bi_botdifficulty` | 查询当前生效的难度档位 |
| `bi_botdifficulty easy` | 切换为简单难度（下次换图生效） |
| `bi_botdifficulty medium` | 切换为中等难度（下次换图生效） |
| `bi_botdifficulty hard` | 切换为困难难度（下次换图生效） |
| `bi_botdifficulty_debug` | 输出当前档位、激活目录、目标 `botprofile.db` 与 GAME 搜索路径前 6 项 |
| `bi_botdifficulty_paths` | 将完整搜索路径打印到服务器控制台日志 |

#### 配置持久化

难度选择保存在 `{ConfigRoot}/plugins/BotImproverSW2/bot_difficulty.json`，服务器重启后自动恢复上次设置。

#### 部署说明

`build_and_deploy.bat` 会自动将三份 `botprofile.db` 文件部署到插件目录下：

```
BotImproverSW2/
└── resources/
    └── difficulty/
        ├── easy/botprofile.db
        ├── medium/botprofile.db
        └── hard/botprofile.db
```

#### 服务器实测步骤

1. 执行 `bi_botdifficulty hard`
2. 执行 `bi_botdifficulty_debug`
3. 换图一次（如 `changelevel de_dust2`）
4. 再次执行 `bi_botdifficulty_debug`
5. 如需完整排查，执行 `bi_botdifficulty_paths` 并在服务器日志中确认：
   - 插件目录下 `resources\difficulty\hard` 已出现在 `GAME` 搜索路径前部
   - 其位置应先于 `overrides\botprofile.vpk`

若 `bi_botdifficulty_debug` 中的激活目录正确、目标 `botprofile.db` 存在且换图后搜索路径顺序正确，则下一次 `CCSBotManager::ServerActivate` 会读取该档位的 botprofile。

---

### ⏱️ ExecAfter — 定时指令执行

在特定游戏事件后执行服务器指令。所有命令均为服务器控制台命令（`registerRaw`）。

#### 命令列表

| 命令 | 说明 |
|------|------|
| `exec_after` | 显示所有可用命令 |
| `exec_after_map_start "<cmd>"` | 每次地图加载后执行指令 |
| `exec_after_map_start_once "<cmd>"` | 下次地图加载后执行一次 |
| `exec_after_map_end "<cmd>"` | 每次地图结束后执行指令 |
| `exec_after_map_end_once "<cmd>"` | 下次地图结束后执行一次 |
| `exec_after_round_start "<cmd>"` | 每局回合开始后执行指令 |
| `exec_after_round_start_once "<cmd>"` | 下局回合开始后执行一次 |
| `exec_after_delay <秒> "<cmd>"` | 延迟指定秒数后执行指令 |

#### 使用示例

```
// 每张地图加载后自动执行配置
exec_after_map_start "exec myconfig.cfg"

// 5 秒后执行指令
exec_after_delay 5 "bot_add_ct"

// 下一回合开始后重置金钱
exec_after_round_start_once "mp_restartgame 1"
```

---

## 项目结构

```
BotImproverSW2/
├── BotImproverSW2.csproj
├── BotImproverSW2.sln
├── build_and_deploy.bat         # 一键构建部署脚本
├── README.md
├── resources/
│   ├── gamedata/
│   │   ├── signatures.jsonc         # BotAI 补丁签名（SwiftlyS2 GameData）
│   │   ├── patches.jsonc            # BotAI 补丁字节（SwiftlyS2 GameData）
│   │   ├── offsets.jsonc            # BotAI 内部结构偏移
│   │   └── botai.manifest.jsonc     # BotAI 校验/offset 元数据
│   └── difficulty/
│       ├── easy/botprofile.db       # 低难度 Bot 配置
│       ├── medium/botprofile.db     # 中等难度 Bot 配置（默认）
│       └── hard/botprofile.db       # 高难度 Bot 配置
└── src/
    ├── BotImproverSW2.cs        # 主插件入口（Load/Unload）
    ├── Utils/
    │   └── MemoryPatchHelper.cs # 手动写内存/恢复补丁
    ├── BotAI/
    │   ├── BotAI.cs             # 补丁应用/还原引擎
    │   └── BotAI.Patches.cs     # GameData 补丁装载 + 校验元数据解析
    ├── BotAimImprover/
    │   └── BotAimImprover.cs    # 伤害类型钩子
    ├── BotRandomizer/
    │   └── BotRandomizer.cs     # 模型/音乐包随机化
    ├── BotState/
    │   ├── BotState.Events.cs   # 事件驱动行为
    │   └── BotState.OnTick.cs   # 每帧状态写入 + 防卡死系统
    ├── BotBuy/
    │   ├── BotBuy.Inventory.cs  # 库存快照 + Buy/Refund/Swap
    │   └── BotBuy.RoundStart.cs # 5层延迟购枪逻辑
    ├── BotDifficulty/
    │   └── BotDifficulty.cs     # 动态难度切换（bi_botdifficulty 命令）
    └── ExecAfter/
        └── ExecAfter.cs         # 定时指令执行（7个命令）
```

---

## 已知限制与待验证事项

1. **BotAI 签名匹配**：游戏版本更新后 `server.dll` 字节可能变化，需重新扫描签名。失效补丁会记录 error 但不影响插件加载。

2. **`bot_loadout` ConVar 类型**：BotBuy 通过 `Core.ConVar.Find<string>("bot_loadout")` 读取，若 CS2 版本变化导致类型不匹配，需调整为 `Find<int>` 或通过 `ExecuteCommand` 读取。

3. **`IsSavingRound()` 简化实现**：当前判断逻辑为"所有 Bot 金额均在 $1000–$2800 之间"，原 CSS 插件使用更复杂的队伍经济评分系统，极端情况下可能行为不同。

5. **BotDifficulty 跨 Map 持久性**：`AddSearchPath` 注入的路径预期在换图后持续有效（Source 2 文件系统搜索链不随 map 重置），首次部署后建议查看服务器日志确认路径注入成功，并在换图后验证 Bot 行为符合预期。

6. **BotDifficulty 松散文件优先级**：当 `overrides/botprofile.vpk` 已被挂载时，`LOOSE_FILES` 优先级的松散文件理论上会覆盖 VPK 内同名文件，但如果实测发现无效，可尝试将三份 `botprofile.db` 打包成独立 VPK 再注入路径。

---

## 原始插件来源


| 原 CSS 插件 | 作者 |
|------------|------|
| BotAI | [ed0ard](https://github.com/ed0ard/CS2-Bot-Improver/tree/main/addons/counterstrikesharp/plugins/BotAI) |
| BotAimImprover | [ed0ard](https://github.com/ed0ard/CS2-Bot-Improver/tree/main/addons/counterstrikesharp/plugins/BotAimImprover)  |
| BotRandomizer | [ed0ard](https://github.com/ed0ard/CS2-Bot-Improver/tree/main/addons/counterstrikesharp/plugins/BotRandomizer)  |
| BotState | [ed0ard](https://github.com/ed0ard/CS2-Bot-Improver/tree/main/addons/counterstrikesharp/plugins/BotState)  |
| BotBuy | [ed0ard](https://github.com/ed0ard/CS2-Bot-Improver/tree/main/addons/counterstrikesharp/plugins/BotBuy)  |
| CS2_ExecAfter | Kus (Modified by ed0ard) |

---

## License

MIT
