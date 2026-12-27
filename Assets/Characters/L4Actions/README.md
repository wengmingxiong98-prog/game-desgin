# L4 玩家动作 · 美术二
依赖 Assets/Characters/L4Uniforms 的八套制服、原有四个 SpriteLibrary 和地图组 L4 玩家。不要替换前三关的控制器。
## 安装
将同名的 Alex / Mia / Leo / Nina_L4Actions.prefab 分别拖入对应 L4_Player_*/visual 下作为子节点，局部坐标归零、缩放为 1。每人只放一个，保持启用。根节点有 SpriteLibrary，visual 有 SpriteRenderer，Shadow 为 visual 的同级。也可运行时 Instantiate(prefab, visual, false)。动作期间不要切换外观；开始时自动按库引用选择 Normal / Guard / Courier，未知库返回 false。无需往 Character_Controller 添加状态。
## 开发二接口
~~~cs
var view = player.GetComponentInChildren<L4ActionView>();
view.Play(L4ActionView.Motion.Throw); // 仅在确认投掷时调用一次
~~~
- 外部按 Busy / Hidden 锁定移动、交互与换装，Play 返回 false 代表未开始。该组件只负责画面，不改位置、碰撞、道具数量或 AI。
- 提前订阅 view.Released += OnReleased，销毁或解绑时 -=，参数为 Vector3 世界坐标。12 fps：0 准备，2 抬手，5 出手，6 收势，10 结束。出手约 0.417 秒，根据 visual.flipX 镜像掌心。右键调用 CancelThrow()，返回 true 表示已取消，不投出。只有出手回调才生成石子，声音由实际落地事件触发。
- 草丛确认进入后 Play(BushEnter)，0.5 秒后保持隐藏；获准离开 Play(BushExit)，0.5 秒后恢复。货箱确认成功后 Play(CrateEnter)，约 0.83 秒，翻入后蜷缩淡出。可选 CrateExit 同时长。参数均为 L4ActionView.Motion 枚举；不接受错配退出。
- 动画使用缩放时间，暂停时不推进。角色重生或强制中断调用 ResetView()，外部再按重生规则设置便装/移动。隐藏期间保持玩家及 visual 节点激活；不要由其他脚本同步改写显示状态。地图自行提供草丛和货箱遮挡。
## 资源与测试
AI 辅助原画，12 张图各 9 帧。每套独立 5 个 .anim，片段作用在挂件自己的 SpriteRenderer，不覆盖玩家 Animator。使用地图分支 4f5f4ab 的玩家和脚底移动脚本临时副本做 Unity Play Mode 验证；未改正式地图或玩法绑定。
