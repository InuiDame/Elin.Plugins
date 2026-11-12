# 斗地主挑战 (DDZ Challenge)

> 右键任意敌对角色，拉上一名随机队友，来一场决定生死的斗地主。

本 Mod 为游戏 **Elin** 提供一个「斗地主挑战」技能：右键对方即可让自己、对方、以及一名随机队友（无队友则抓路人 / 生成临时角色）开始一场三人斗地主；只要玩家一方获胜，就按规则削弱对手血量（金属特性→秒杀，Boss 标签→减半，否则降至 1 滴血）。

---

## 一、多阶段组织 / 派发 / 对抗审核流程

本项目严格按用户要求的 **多阶段组织派发 + 对抗审核（adversarial review）** 方法论推进，每个阶段都有明确的交付物与验收标准。

### 阶段 0 · 调研（Research）
- **游戏架构调研**：通过 `ilspycmd` 反编译 `Elin.dll`（v0.23.355.0），确认关键 API：
  - 角色类 `Chara : Card : BaseCard`，`Chara.hp`、`MaxHP`、`Die(Element, Card, AttackSource, Chara)`；
  - 金属特性 = 元素 `1218`（`enemy.Evalue(1218) > 0`）；
  - Boss 标记 = `enemy.c_bossType != BossType.none`；
  - **基础互动 / 全动作菜单由 `ActPlan` 构建**（`ActPlan.ShowContextMenu()` 渲染按钮，指针指向的角色用 `EClass.scene.mouseTarget.TargetChara` 获取）；
  - **`LayerInteraction` 在基础游戏中并无调用方**（属 CWL 层），故其 `GetPage` 补丁对基础游戏无效 —— 改用 `ActPlan.ShowContextMenu` Harmony Prefix 注入；
  - 棋盘面板改用 **纯 uGUI 自建**（`UnityEngine.UI` 的 `Canvas` / `Image` / `Text` / `Button`）：自建全屏遮罩 Canvas（ScreenSpaceOverlay，高 sortingOrder）承载角色面板式布局，避免依赖 Elin 内部 UI 组件；
  - 扑克牌面 / 卡背图片由 Mod 自带（见 `package/cards/`、`package/cardbacks/`，启动时从 DLL 所在目录读取并缓存为 `Sprite`）；
  - **角色头像直接使用 Elin 自带的 `Portrait` 控件**（`Portrait : UIButton`，位于 Elin 程序集内）：在面板里 `AddComponent<Portrait>()` 并补上 `portrait`/`overlay` 两个子 Image，再调用 `Portrait.SetChara(Chara)`，其内部正是 `Portrait.modPortraits.GetItem(id).GetObject()` 取立绘（PCC 自捏角色自动回退到角色地图精灵）。这样头像与游戏内完全一致，且无需手动拼资源路径。
  - 中文文本字体使用 `Font.CreateDynamicFontFromOSFont("Microsoft YaHei")`，失败回退 Arial，保证 CJK 正常显示；
  - 队友生成 `CharaGen.Create(id, -1)`、地图角色集合 `EClass._map.charas`、临时落点 `pos.GetNearestPoint(...)`。
- **仓库结构调研**：`Elin.Plugins` 采用 `Directory.Build.props` 统一注入游戏 DLL 引用；每个 Mod 独立 `.csproj`，输出到 `$(ElinGamePath)\Package\Mod_<AssemblyName>\`，并通过 `CopyAssets` 复制 `package\`。
- **决策**：放弃 `ElinContextMenuEntry`（注入主菜单而非角色菜单）；也放弃 `LayerInteraction.GetPage`（基础游戏不调用）。最终采用 `ActPlan.ShowContextMenu` Prefix（对准角色按 R / 全动作键弹出的菜单）作为菜单入口，并保留 `F8` 快捷键（读取光标指向角色）。

### 阶段 1 · 组织派发（Organize & Dispatch）
将实现拆解为 5 个职责单一的模块，分别派发实现：

| 模块 | 职责 | 文件 |
|------|------|------|
| 规则引擎 | 纯逻辑斗地主（发牌 / 牌型解析 / 比牌 / AI / 胜负判定），零 Elin 依赖 | `DDZEngine.cs` |
| 队友选取 | 队友三级兜底：PC 队友 → 路人 → 临时生成（自动清理） | `DDZCompanion.cs` |
| 对局编排 | 入口 / AI 推进 / 出牌操作 / 胜负结算 / 血量效果；驱动棋盘 | `DDZGame.cs` |
| 棋盘 UI | **纯 uGUI 角色面板式布局**：三角排布三头像 + 真实卡牌图片 + 手牌点选 + 操作按钮 | `DDZBoard.cs` |
| 资源加载 | 扑克牌面 / 卡背 / 角色头像 `Sprite` 加载与缓存 | `DDZAssets.cs` |
| 触发入口（菜单） | 在 `ActPlan.ShowContextMenu` 注入「斗地主挑战」动作（Harmony Prefix） | `DDZMenuPatch.cs` |
| 触发入口（兼容） | `LayerInteraction.GetPage` 补丁（仅对装有 CWL 的环境有效，基础游戏无调用方） | `DDZPatches.cs` |
| 控制台 & 插件 | ReflexCLI 命令（`ddz challenge/status`）、BepInEx 入口、快捷键、Harmony 注册、世界回合冻结 | `DDZCommands.cs` / `Plugin.cs` / `DDZMoveBlock.cs` |

### 阶段 2 · 对抗审核（Adversarial Review）
对每个模块进行“红队”式挑刺，识别边界条件与潜在崩溃点，并给出缓解（详见文末「对抗审核清单」）。重点审查项：
- 对局进行中重复触发（用 `active` 互斥锁）；
- 队友 / 路人缺失时降级（生成临时体，结束清理）；
- 金属 vs Boss 优先级（金属秒杀优先于 Boss 减半）；
- 所有 Harmony / UI / 生成逻辑均包 `try/catch`，异常只写入日志不崩游戏。

---

## 二、功能说明

### 触发方式
> 说明：**右键是 Elin 的“攻击”动作，无法安全改为斗地主**（否则会丧失正常攻击能力），因此“斗地主挑战”放在互动 / 全动作菜单与快捷键中。

1. **互动菜单（主入口）**：用光标指向敌对 / 中立方角色，按 `R`（或游戏内的“全动作 / 互动”键）调出菜单 → 出现「斗地主挑战」→ 点击开始。
2. **快捷键（最便捷）**：直接用鼠标光标指向目标角色（无需选中），按 `F8`（可在 BepInEx 配置 `DDZChallenge.cfg` 中改键 / 关闭）即向其发起挑战。
3. **控制台命令**：光标指向目标后输入 `ddz challenge` 发起；`ddz status` 查看对局状态。

### 对局规则
- 三人：索引 `0=玩家(pc)`、`1=对手(右键目标)`、`2=队友`。
- 54 张牌随机发给三人各 17 张 + 3 张底牌；**地主随机产生**，地主额外获得底牌。
- 支持牌型：单、对、三、三带一、三带二、顺子(≥5)、连对(≥3)、炸弹、火箭(双王)。
- 玩家通过交互菜单选牌后「出牌 / 不出 / 提示 / 认输」；AI 自动行动。
- 一方先出完手牌即结束，**玩家所在阵营（地主或农民）获胜**即判定胜利。

### 胜利效果（作用于「对手」= 右键目标）
| 对手特征 | 效果 |
|----------|------|
| 拥有 **金属(Metal) 特性**（元素 1218） | 直接视为击杀（`Die`） |
| 拥有 **Boss 标签**（c_bossType ≠ none） | 当前血量减半（至少保留 1 点） |
| 其他 | 血量降至 **1 滴血** |

> 优先级：金属秒杀 > Boss 减半 > 降至 1 血。

### 棋盘界面（角色面板式布局）
- 牌桌为**浅蓝色桌面 + 深蓝外框 + 内层更浅面板 + 阴影层次**，视觉上像一张扑克桌。
- 采用类似 Elin 角色面板的排布：**自身头像在左下、名称在头像下方**；**对手在左侧、队友在右侧**（三者呈三角分布）。三方头像均使用 Elin 自带 `Portrait` 控件（`SetChara`），与游戏内立绘完全一致。
- 每个角色面板显示：头像、名称、身份（地主 / 农民）、剩余手牌数，以及「最近一手」（出过的牌数 / “不出”）；对手与队友面板还会以卡背扇形展示剩余张数。
- 中央为**牌桌出牌区**，展示当前桌面上最近一手出牌及出牌者。
- 底部为**玩家可点选手牌（真实扑克牌图片）**：宽度自适应、绝不出屏；点击即选中 / 取消，**被选中的牌会向上抬起并显示绿色描边（不再用实心绿块覆盖牌面）**。
- 操作按钮：`出牌` / `不出` / `提示`（自动帮你选好一手合法牌）/ `认输`。

### 对局节奏（AI 驱动）
- 开局若玩家不是地主，**由 `DDZGame.Tick` 按 ~0.7s 节奏自动驱动 AI 出牌**，轮到玩家时停下等待；彻底解决“永远轮不到玩家、无法出牌”的问题。

### 屏蔽移动与世界回合
- 斗地主进行中通过 Harmony 前缀补丁（`DDZMoveBlock`，作用于 **`Chara.TryMove(Point, bool)`** —— 这是 Elin 点击 / 跟随寻路的统一入口，`AI_Goto` 也走它）**屏蔽玩家（PC）点击移动**，对 NPC / 队友无影响；对局结束后自动解除。
- 同时**冻结游戏世界回合**：开局设置 `Game.isPaused = true`（静态字段），并在每帧重设以抵抗 ESC 暂停层的开关；对局结束恢复 `false`。这样斗地主期间背景时间、敌人行动等“回合流逝”被彻底停住，避免危险。

### 更换卡背
- **棋盘内**：右上角「卡背：xxx ▾」按钮，点击展开**下拉菜单**选择 5 种默认卡背之一，选择即时生效（对手未出的牌会换成新卡背）并写入配置。
- 也可直接编辑 BepInEx 配置文件 `DDZChallenge.cfg` 中的 `CardBack`（0–4）固定默认卡背。

---

## 三、开发与部署

### 环境要求
- .NET SDK（仓库已用 `dotnet 10.0.401` 验证）；
- 已安装并运行过的 **Elin**（Steam 版），需设置环境变量 `ElinGamePath` 指向游戏根目录，例如：
  ```
  ElinGamePath=E:\SteamLibrary\steamapps\common\Elin
  ```
- `Directory.Build.props` 会从 `$(ElinGamePath)` 自动引用 `Elin.dll`、`0Harmony.dll`、`BepInEx.*`、`UnityEngine*`、`Reflex.dll` 等。

### 构建
在项目根（`Elin.Plugins`）下执行：
```bash
dotnet build DDZChallenge/DDZChallenge.csproj
```
构建成功后，DLL 与 `package/` 资源（含 `cards/`、`cardbacks/`）会被复制到：
```
<ElinGamePath>\Package\Mod_DDZChallenge\
├── DDZChallenge.dll
├── cards\            # 54 张扑克牌面
├── cardbacks\       # 5 种默认卡背
└── package\package.xml
```

### 测试 / 部署
1. 启动 Elin，确认 BepInEx 控制台出现 `[DDZChallenge] 插件 ... 加载完成` 与 `Harmony 补丁已应用`。
2. 对准任意敌人，按 `R`（互动 / 全动作菜单）确认出现「斗地主挑战」；或用光标指向敌人按 `F8` 直接发起。
3. 进行完整对局，验证三种胜利效果（普通敌人→1 血；金属敌人→秒杀；Boss→减半）。
4. 验证队友缺失场景（空地图）→ 应自动生成临时队友并在结束后清理（无残留 NPC）。

---

## 四、对抗审核清单（Adversarial Review Notes）

| # | 风险 / 边界 | 缓解措施 |
|---|-----------|----------|
| 1 | 对局中再次右键或按快捷键重复触发 | `DDZGame.active` 互斥锁；`CanChallenge` 在对局中返回 false |
| 2 | 地图上无队友也无路人 | `DDZCompanion` 三级兜底，最后用 `CharaGen.Create` 生成临时体 |
| 3 | 临时队友残留 | `EndGame` / `CleanupIfGenerated` 在对局结束时移除临时角色 |
| 4 | 对手已离场 / 已死亡再结算 | `ApplyVictoryEffects` 先校验 `IsAliveInCurrentZone` |
| 5 | 金属 vs Boss 冲突 | 金属秒杀优先级高于 Boss 减半（if/else if 顺序） |
| 6 | Harmony 补丁异常影响原菜单 | 全部 `try/catch`，失败仅写日志，原 `ShowContextMenu` / `GetPage` 行为不受影响 |
| 7 | UI 菜单叠加 | `Start` 时 `EClass.ui.CloseLayers()`；棋盘为独立全屏遮罩 Canvas，遮罩拦截面板外点击 |
| 8 | 引擎逻辑崩溃（如空手牌） | `RefreshBoard` 外层 `try/catch` → `EndGame(false)` 安全退出 |
| 9 | `EClass` 未就绪时快捷键轮询 | `Update` 中校验 `EClass.core/pc/player` 非空 |
| 10 | 玩家处于自由出牌却被强制要求出牌 | `OnPass` 在 `lastCombo==null` 时拒绝并提示 |
| 11 | 棋盘打开时按 Esc | `Update` 检测 `DDZBoard.IsOpen` + Esc → 关闭棋盘并结束对局（顺手关掉可能弹出的暂停层） |
| 12 | 头像 / 卡牌图片缺失 | `DDZAssets` 全部 `try/catch` 回退：头像回退到 `Chara.GetSprite()`，图片缺失仅写日志不崩；CJK 字体回退 Arial |
| 13 | 卡背切换入口健壮性 | 棋盘内右上角下拉按钮为主要入口，全程 `try/catch`；ESC 暂停菜单的卡背按钮已移除（避免与暂停层“任意键关闭”冲突），仅保留棋盘内入口 |

---

## 五、文件结构

```
DDZChallenge/
├── DDZEngine.cs        # 纯逻辑斗地主引擎（无 Elin 依赖，可独立单测）
├── DDZCompanion.cs     # 队友选取：PC队友 → 路人 → 临时生成
├── DDZGame.cs          # 对局编排 + 驱动棋盘 + 胜负效果
├── DDZBoard.cs         # 纯 uGUI 角色面板式棋盘（浅蓝牌桌 + 三角头像 + 真实卡牌 + 手牌点选 + 卡背下拉）
├── DDZMoveBlock.cs     # Harmony：斗地主进行中屏蔽 PC 点击移动（Chara.TryMove(Point,bool) 前缀）
├── DDZAssets.cs        # 扑克牌面 / 卡背 Sprite 加载与缓存（头像改由 DDZBoard 用 Portrait 控件）
├── DDZMenuPatch.cs     # Harmony：在互动 / 全动作菜单注入「斗地主挑战」动作
├── DDZPatches.cs       # Harmony：LayerInteraction.GetPage 兼容补丁（CWL 环境）
├── DDZCommands.cs      # ReflexCLI 控制台命令
├── Plugin.cs           # BepInEx 入口 + 快捷键 + Harmony/命令注册
├── DDZChallenge.csproj # 项目文件（输出到 Package/Mod_DDZChallenge）
├── package/
│   ├── package.xml     # Mod 元数据
│   ├── cards/          # 54 张扑克牌面 PNG（程序化生成）
│   └── cardbacks/      # 5 种默认卡背 PNG
└── README.md
```
