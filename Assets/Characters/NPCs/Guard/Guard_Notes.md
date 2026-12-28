# 第四关普通警卫 Guard · 美术二
入口 Assets/Characters/NPCs/Guard/NPC_Guard.prefab。角色根坐标为脚底。166 PPU，双线性过滤，待机高度约 2.42。以典狱长比例为参考，AI 辅助生成，Guard_Base、Guard_Motion、Guard_Inspect 各 9 格，Motion_3 和 Motion_5 备用。银色盾形帽徽同时用于拦人、打电话两张定帧。

## 接入
Animator 直接使用状态名，无新增参数，进入时调用一次 animator.Play("Patrol", 0, 0f)。单次动画停在末帧，AI 决定下一步和停留时间。Facing.localScale.x 默认为 1，改为 -1 镜像身体和钥匙。巡逻原画朝左，后厨检查原画朝右，查岗由右向左。到站演出使用默认朝向，追逐可随时中断。不要逐帧重新 Play。
Facing/WarehouseKey 为独立可隐藏的青色方孔仓库钥匙外观，程序按持有状态 SetActive。交互、发钥匙及存档由玩法处理。与美术三协商锁孔图形。L4DepthSort 来自地图分支 4f5f4ab，Character 已勾选并绑定 GroundPoint。水平 CapsuleCollider2D 0.72 × 0.36，中心上移 0.18，Rigidbody2D 动态、零重力、冻结旋转。仅用于移动，AI 视野和扒窃范围须独立检测。

## 动作表
12 fps，从 0 帧计。时间为预览值，不代替游戏判定。
| 状态 | 帧数 | 说明 |
| --- | --- | --- |
| Idle | 32 循环 | 驻足，第 21 帧眨眼 |
| Patrol | 6 循环 | 巡逻，第 0、3 帧跨步 |
| Turn / TurnBack | 各 4 | 转背、转回 |
| Investigate | 10 | 第 1 帧听声，第 6 帧转头，第 8 帧背向。可接 Patrol 前往声源 |
| Back / Face | 各 1 | 背面或正面停留，扒窃窗口由 AI 决定 |
| Chase | 6 循环 | 新版 Guard_Run 图集，顺序 0→2→3→4→5→7。0.5 秒一轮，第 1、4 帧为支撑步。移动由程序控制，脚步声按实际移动同步。 |
| KitchenCheck | 23 | 朝右看后厨，第 7 帧探身最深 |
| Inspect | 10 | 从后厨转向食堂西门，第 3 帧背向，第 8 帧面向西门 |
| WestWatch | 28 循环 | 向西门张望，停留由程序控制 |
| ReturnToPost | 10 | 转回后厨方向，随后恢复巡逻 |
| Stop / Phone | 7 / 8 | 第 2 帧抬手拦人或拿电话，供第三关过场参考 |
播放模式临时实例验证 14 状态、双向各 148 次采样，检查 Sprite、钥匙开关、位置。另验脚底胶囊投射与同落点排序。未改动正式场景，未接 AI、音频或过场播放。
