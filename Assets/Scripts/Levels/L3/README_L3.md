# Level 3 · Countermeasures（道高一尺）代码与白盒测试说明

## 一、一键接入团队真实底图 (`Base.unity`) 与 4 主角（推荐）

1. 使用 **Unity 6000.3.25f1** 打开本项目（当前本地位于 `feature/level3` 分支，已合并 `origin/main`）。
2. 在 Unity 顶部菜单点击：**`HouseArrest → L3 → Create L3 Scene from Base.unity`**。
   * 会无损复制 `Base.unity` 为独立场景 `Assets/Scenes/L3_Countermeasures.unity`（**不会改动 `Base.unity`、`Player_*.prefab`、`AlexMovement.cs` 等任何公共文件**）；
   * 自动放进团队真实主角 `Player_Alex.prefab`，挂上 `L3_PlayerAgent` 并绑定 4 套 `SpriteLibrary` 与 `CinemachineCamera`；
   * 在 L3 场景内将 `1F`（一楼：厨房/客厅/车库/后院）平移至 `X=65`，与 `GF`（二楼：卧室/书房/主卧/Alice 房）并排分开，避免两层碰撞重叠；
   * 自动布好 L3 三条出口、3 个摄像头、Mom/Dad 扒窃窗口、Alice/Doge、保险柜、厨房基础锁储物柜与楼梯。
3. 在 Scene View 对照真实家具微调一下各占位标点的坐标，然后点击 **Play** 试玩：
   * `WASD` 移动，按住 `Shift` 静步，按 `E` 交互；
   * 点击顶部按钮可实时切换 **Alex / Leo / Mia / Nina** 的真实动画外观与角色特性。

> 注：如果仍需纯色方块白盒对照，也保留了旧菜单 `HouseArrest → L3 → Build L3 Whitebox Scene`。

## 二、L3 三条出口路线验证清单

1. **出口 1：双锁大门（`L3_FrontDoor`）**
   * 主线：二楼父母主卧拿 `钥匙 #1` + 书房拿 `密码线索` → 主卧保险柜输入 `1203` 拿 `钥匙 #2` → 一楼玄关开双锁（单把锁打开后被抓也会保持开启）。
   * 捷径：等待 Mom 进入厨房做饭窗口（变橙色）→ 按住 `Shift` 绕到背后按 `E` 扒窃 `妈妈备用钥匙` → 直接开大门。
2. **出口 2：车库门（`L3_GarageGate`）**
   * 贿赂线：一楼厨房冰箱拿 `蛋糕` → 回二楼给 `Alice` → 获知密码 `4826` 并获得 `车库线索` → 车库门输入密码逃出。
   * 捷径：等待 Dad 在客厅沙发打瞌睡窗口（变橙色）→ 按住 `Shift` 绕后按 `E` 扒窃 `车库遥控器` → 直接开门。
   * 不贿赂线：已在 `L3_DefaultConfig` 中预留开关 `enableGarageNonBribeRoute` 与道具位 `garageNonBribeRequiredItem`（当前默认车库 `撬棍`，组会定稿后在 Inspector 改一下即可）。
3. **出口 3：加固后院门（`L3_YardDoor`）**
   * 拿书房 `螺丝刀` 或车库 `撬棍` 撬开加固门（`LockType.Reinforced`，Alex 特性不可绕过）。
   * 用 `简易撬锁器` 或 **Alex 免开基础锁特性** 打开厨房上锁储物柜（`LockType.Basic`）拿 `高级香肠` → 喂 `Doge`（或用 Mia 免疫）→ 翻越围栏逃出。

## 三、等待美术组 & Core 合入后的对接方式

* **美术组出图后**：在 `L3_Countermeasures.unity` 中直接替换房间/墙体 Tilemap 和各物体的 `SpriteRenderer.sprite`，无需修改任何代码逻辑。
* **Core 合入 `main` 后**：
  1. 将 `main` 合并进 `feature/level3`；
  2. 给所有墙体统一设为 Core 新建的 `Obstacle` Layer；
  3. 仅需在 **`L3_CoreBridge.cs`** 这一个文件中将背包/安全箱/角色特性/事件调用转发到 `HouseArrest` Core，并停用 `L3_WhiteboxPlayer` 和 `L3_WhiteboxHUD` 即可无缝合流。

## 四、Level 3 开发与 Bug 修复记录（Task & Technical Fix Log）

| Date | Member | Task / Issue Solved | Status | Evidence |
| :--- | :--- | :--- | :--- | :--- |
| 2026-12-10 | CHOWLAN233 | 实现 L3 全套玩法脚本（3 出口链、3 摄像头+袜子、Mom/Dad 扒窃窗口、Alice/Doge、安全箱、楼梯）并无损接入 `Base.unity` 与 4 主角，新增 `L3_DoorAdapter` 零侵入解决 New Input System 报错 | Done | PR #2 (`f3e292d`), `L3_Countermeasures.unity` |
| 2026-12-14 | CHOWLAN233 | 修复 L3 未进 Build Settings 时最终被抓重开报错与上下楼 Cinemachine 拖屏，补齐书桌制作台（3 配方）、ESC 暂停与 Party/Miss the Party 结局面板 | Done | PR #3 (`b6848da`), `L3_CraftingDesk.cs` |
| 2026-12-14 | CHOWLAN233 | 修复实机测试发现的两个关键问题：① `L3_SceneDoorGuard` 自动去重同坐标重叠门 + `L3_PlayerAgent` 收紧俯视角脚底碰撞盒解决门打开后仍无法进入房间的问题；② `L3_AliceBribeInteractable` 增加实体墙碰撞阻挡、走廊活动边界与视野墙体遮挡检测解决 Alice 穿墙乱逛与隔墙告状问题 | Done | PR #4, `L3_DoorAdapter.cs`, `L3_PlayerAgent.cs`, `L3_AliceBribeInteractable.cs` |

