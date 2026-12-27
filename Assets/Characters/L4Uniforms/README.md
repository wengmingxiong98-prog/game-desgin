# L4 玩家换装 · 美术二
Alex / Mia / Leo / Nina 每人 Guard（警卫）、Courier（送货员）各一套。PNG 已切片，配套 .asset 为 SpriteLibraryAsset，不是 Animator Controller。使用 AI 辅助绘制。
只给 L4_Player_* 使用。不替换原始角色 Prefab，不改 visual 的缩放、位置、flipX 或碰撞体。使用地图分支 4f5f4ab 的原有 Character_Controller 和 SpriteResolver。Alex 的 visual 缩放为 1，其余三人为 4，不要跨角色混用。
## 程序接入
在 L4 的换装逻辑中按角色绑定同名的两个 .asset，初始时为每名玩家分别缓存便装库。示例（引用 UnityEngine.U2D.Animation）：
~~~cs
var library = player.GetComponent<SpriteLibrary>();
var normal = library.spriteLibraryAsset;  // 只在初次初始化时缓存
library.spriteLibraryAsset = guard;      // 或 courier，均为 Inspector 引用
library.spriteLibraryAsset = normal;     // 换回便装或重生时
~~~
以上为三个分开的操作。换装只切换库，不重启动画。隐藏时关闭 visual 的 SpriteRenderer，返回时重新开启并保留当前库。重生时由玩法恢复可见状态、颜色、便装库。不要把着装写回共享 Prefab。
## 动作
Idle_0 = 0；Walk_0..2 = 1,2,3；Sneak_0..2 = 4,5,6；Interact_0..2 = 7,8,7。复用原控制器节奏。穿制服时不含 Study、投掷、专用草丛或货箱过渡。拾取、换装条件和 AI 识别由玩法组接入。
## 验证
地图分支玩家临时实例，测试左右朝向、制服→便装→制服、显示隐藏、正常及暂停下指定动画采样和鞋底落点；未改关卡或测试实机关卡流程。
