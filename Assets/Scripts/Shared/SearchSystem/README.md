# 共用搜索 / 背包系统接入指南（L1–L3 通用）

本目录是从 Level 1 抽出的共用搜索（Search Container）与背包系统。L2/L3 可以复用同一套逻辑与 UI，不需要复制 L1 的脚本。

## 1. 文件与预制体

**脚本（`Assets/Scripts/Shared/SearchSystem/`）**

| 文件 | 作用 |
|---|---|
| `PlayerBackpack.cs` | `SearchItemType` 枚举、`SearchItemNames` 显示名、`PlayerBackpack` 玩家背包组件 |
| `SearchContainer.cs` | 可搜索容器组件：支持单区域（衣柜 4 格）与多区域（床 4 格 + Safe Box 2/3 格） |
| `SearchContainerUI.cs` | 搜索/背包界面：左背包 + 右容器；支持 Tab/B 单独打开背包、拖动面板、点击移动物品、多区域标题切换 |
| `SearchHud.cs` | HUD 右下角物品栏（按 4/6 格动态显示，使用 `portrait_frame` 格子和物品图标） |
| `SearchItemDatabase.cs` + `Assets/Resources/SearchItemDatabase.asset` | 物品显示名与图标数据（Resources 加载） |
| `CharacterRules.cs` | 角色特性入口：Alex 免锁、Leo 4 次机会、Mia 免疫、Nina 背包 +2 / Safe Box +1 |
| `SearchUIState.cs` | 通用交互封锁开关，任何关卡在过关/过场时可以设 `InteractionBlocked = true` |

**预制体**

- `Assets/Prefabs/Shared/SearchSystem_UI.prefab`：通用 UI 预制体（含 `SearchContainerUI` + `SearchHud`，**不含** L1 专用通关面板）。
- `Assets/Prefabs/Shared/SearchContainer_Base.prefab`：空白单区域容器模板（4 格）。
- `Assets/Prefabs/Interactables/L1_Bed.prefab`：多区域示例（床 4 格 + Safe Box 2 格，Nina 时 Safe Box 3 格）。
- `Assets/Prefabs/Interactables/L1_ContainerUI.prefab`：L1 专用 UI 预制体（比通用版多 `L1LevelCompletePanel`）。

## 2. 接入步骤

1. **拉取 `main`**：确认 `Assets/Scripts/Shared/SearchSystem/`、`Assets/Resources/SearchItemDatabase.asset`、`Assets/Prefabs/Shared/` 已更新。
2. **放 UI**：把你的关卡场景里加入 `Assets/Prefabs/Shared/SearchSystem_UI.prefab`（一个场景一个即可）。
   - 它会自动提供 `Tab / B` 背包面板、搜索面板和右下角 HUD 物品栏。
   - 若过关后要禁止搜索/背包输入，在你的过关逻辑里设置 `SearchUIState.InteractionBlocked = true;`（重开/重新进入关卡时设为 `false`；每次 Play 会自动重置）。
3. **玩家挂背包**：确认关卡当前激活的 Player 对象上有 `PlayerBackpack` 组件，且使用 `AlexMovement`（`Assets/Characters/AlexMovement.cs`，四个 `Player_*.prefab` 已自带 `PlayerBackpack`）。
   - `AlexMovement` 需提供 `IsHiding`、`MovementLocked`、`SetMovementLocked(bool)` 以及正常移动；搜索界面会在打开时锁定移动、关闭时恢复。
   - 如果 L3 使用 `L3_PlayerAgent` 等自定义控制器，需要改成兼容 `AlexMovement` 的接口或额外适配。
4. **放容器**：在你的可交互物体（衣柜、柜子、床、桌子等）上：
   - 方式 A：挂 `SearchContainer` 组件并配置。
   - 方式 B：直接放 `Assets/Prefabs/Shared/SearchContainer_Base.prefab`、`L1_Bed.prefab` 或复制后修改。
   - 设置 `containerName`（提示文字如 `E 搜索衣柜`）、`interactRange`（默认 2.2）；可在子物体放 `InteractPoint` 指定判定中心，没有则用自身 Transform。
5. **配置内容**：
   - **单区域（4 格，如衣柜）**：`sections` 留空；`slots` 数组长度 = 容量（默认 4）；需要初始衣架就勾选 `initializeWithHangers`，否则槽位填 `None`（0）。
   - **多区域（如床 + Safe Box）**：`sections` 数组元素：
     - `name`：标题文字（例如 `床` / `Safe Box`）
     - `slots`：该区域格数（床 4，Safe Box 2）
     - `initializeWithHangers`：是否自动填满衣架（通常不勾）
     - `expandForNina`：Nina 时该区域 +1 格（Safe Box 勾选）
   - 初始物品直接在 `slots` 里填 `SearchItemType`（例如 `床` 第 0 格填 `Bedsheet` = 床单）。
6. **新增物品**：在 `PlayerBackpack.cs` 的 `SearchItemType` 枚举末尾添加类型，再到 `SearchItemDatabase` 资源里添加一条 `Entry`（type / displayName / icon），图标放在 `Assets/Prefabs/Interactables/Art/Pickups/` 即可。

## 3. 操作与规则

- `E`：搜索容器 / 互动（由 `SearchContainer` 检测范围并打开 `SearchContainerUI`）。
- `Tab` 或 `B`：打开/关闭单独背包面板；搜索界面打开时按 Tab/B 会关闭当前界面。
- `Esc` 或右上角关闭按钮：关闭界面。
- 点击左侧背包物品 → 放入当前右侧目标容器；点击右侧物品 → 拿回背包。
- 多区域容器：点击右侧标题（如 `床` / `Safe Box`）切换当前目标，活动标题有高亮底色；默认目标是第一个区域。
- 容量：普通角色背包 4 格、Nina 6 格；每个容器区域分别判断容量，满时显示“XXX 已满”。
- HUD 右下角物品栏：显示当前角色背包 4/6 格、物品图标与数量 `背包 used/capacity`；点击 HUD 物品栏也可打开背包面板。
- 鼠标拖动面板标题栏：可以自由移动左右面板/单独背包面板（位置在打开时由布局字段重置）。

## 4. 在 Inspector 微调排版

- 选中场景中的 `SearchSystem_UI`（或 `L1_UI`）：
  - `SearchContainerUI` 组件：
    - `Layout — Panels`：面板尺寸/左右初始位置/标题栏拖动高度/缩放基准
    - `Layout — 6-Slot Backpack (Nina)`：Nina 6 格面板高度和位置
    - `Layout — Backpack Only (Tab / B)`：单独背包面板位置
    - `Layout — Multi-Section Panel (Bed + Safe Box)`：多区域面板宽高、位置、两个标题/图标/计数位置、两组格子位置等
    - `Layout — Panel Header / Slot Grid / Slot Contents / Close Button / Hint and Status`：常规元素坐标与字号
  - `SearchHud` 组件：`Layout — HUD Inventory Bar`（距右下角边距、格子大小、间距、内边距、标题高度、图标大小、字号）。
- 坐标使用 **1280×720 参考分辨率**，运行时按 `屏幕高度 / 720` 等比缩放（上限 3）。

## 5. 已验证（feature/level1）

- Level1：衣柜单区域搜索（E）、床多区域（床 4 + Safe Box 2/3，双标题）、Nina 6 格背包/3 格 Safe Box、Tab/B 背包、HUD 物品栏、Alex 免锁特性均正常工作。
- L1 过关后 `L1LevelCompletePanel.Complete()` 会设置 `SearchUIState.InteractionBlocked = true`，搜索/背包输入自动禁用；其他关卡可复用同一开关。

## 6. 可交互提示特效与可收集物（共用）

- `Assets/Scripts/Shared/Interaction/InteractablePromptEffect.cs`：通用世界空间提示特效。玩家进入 `detectRange` 时在目标位置显示脉冲闪光点（默认使用 `21_Sparkle.png`）和可选按键提示（默认 `E 收集`）；离开范围/打开 UI/`SearchUIState.InteractionBlocked` 时自动隐藏。
  - 支持 `useTilemapCenter`（自动取所在 Tilemap 所有格子的中心，适合 Collectibles Tilemap）或 `anchor + focusOffset`。
  - 可调参数：`detectRange`、`sparkleTexture`、`sparkleSize`、`pulseSpeed`、`bobAmplitude`、`screenOffset`、`promptText`、`promptFontSize`。
  - 通用预制体：`Assets/Prefabs/Shared/InteractablePromptEffect.prefab`（可挂到任意可交互物上）。
- `Assets/Scripts/Shared/Interaction/CollectibleInteractable.cs`：挂在 Collectibles Tilemap 对象上；玩家在 `interactRange` 内按 `E` 时检查背包空间，把 `itemType`（默认 `Textbook` 教科书）放入 `PlayerBackpack`，播放获得提示并隐藏该 Tilemap 对象；与 `InteractablePromptEffect` 成对使用。同一帧内可收集物优先占用 E 交互，不会同时触发床/衣柜等搜索界面。

## 7. 通用闪光提示特效（4 帧像素版）

- `InteractablePromptEffect` 支持 `sparkleSheet`（横向 4 帧等宽图集，每帧 1024×1024，从左到右为第 0–3 帧），按 `frameRate`（默认 8 FPS）循环播放；每帧画在同一个以交互点为中心的矩形内，保证四帧位置对齐不会跳动。
- 当前统一使用像素版素材：`Assets/Prefabs/Interactables/Art/Effects/Sparkle_Pixel.png`（Point 过滤，`sparkleSize = 54`）；`Sparkle_Smooth.png` 仅保留源文件未使用。
- 提示文字统一为 `E`，`Prompt Text` 里的 `Show E` 勾选框可以单独控制每个交互物是否显示 E（默认关闭，只显示闪光点；勾选后才显示 E，交互范围判定不受影响）；`useTriggerColliderCenter` 会优先用物体上启用的 Trigger Collider2D 中心作为基准点（Tilemap 物体则用 Tilemap 中心，没有 Trigger 时用物体 Transform）；`glowOffset` 是发光点相对该触发基准的偏移，`rangeOffset` 是范围判定相对基准的偏移，`detectRange` 控制触发范围；`bobAmplitude` 默认 2.5。
- 现成预制体：`Assets/Prefabs/Shared/InteractablePromptEffect.prefab`、`InteractablePromptEffect_Pixel.prefab`。
- 已内置到所有 L1 交互物：
  - `HidingSpot_Wardrobe.prefab`（Trigger 中心为基准，`glowOffset (0, 1.65)` 让发光点保持在柜子中心，`rangeOffset 0`，范围 2.2）
  - `L1_Bed.prefab`（无 Trigger，以 Transform 为基准，`glowOffset (0, 0.2)`，范围 2.8）
  - `L1_CraftingDesk.prefab`（Trigger 中心为基准，`glowOffset (-0.15, 0.41)`，`rangeOffset (-0.15, 0.21)`，范围 2.0）
  - `L1_LockedDoor.prefab`（Trigger 中心与 Transform 重合，偏移 0，范围 2.2）
  - 三个 `Collectibles1 (1..3)`（Tilemap 中心，范围 1.8）
- 当同一物体挂有 `InteractablePromptEffect` 时，`SearchContainer`、`L1CraftingDesk`、`L1LockedDoor` 原来的底部文字提示会自动隐藏，只显示通用的像素闪光 + `E`（`Wardrobe` 的 F 躲藏提示保留）。
