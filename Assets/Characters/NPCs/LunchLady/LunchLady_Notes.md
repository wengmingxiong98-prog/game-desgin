# L4 食堂大妈 Lunch Lady
放置 NPC_LunchLady.prefab 到 B2，根节点对准地面。AI 辅助绘制，LunchLady.png 共 9 帧，176 PPU，双线性过滤。默认朝左，Facing 的 localScale.x 改成 -1 可朝右。L4DepthSort 已勾选 Character 并绑定 GroundPoint。固定交谈 NPC 使用 Kinematic 刚体，脚底水平胶囊 0.72 × 0.36，中心上移 0.18。交谈检测范围由玩法脚本独立设置。

## Animator 交接
无新增参数。每次进入状态调用一次 animator.Play("Talk", 0, 0f)，不要每帧重启。12 fps，第 0 帧起算。
| 状态 | 帧数 | 触发时机 |
| --- | --- | --- |
| Idle | 44 循环 | 默认站立，第 18 帧眨眼 |
| Talk | 19 循环 | 普通谈话和开饭时间提示，第 2 帧摊手 |
| RingTalk | 24 循环 | 得知戒指消息后讲述委托，第 4 帧开口 |
| Thanks | 20 单次 | 归还戒指后播放，第 2 帧合掌，结束自动回 Idle |
| TalkEnd | 5 单次 | 对话关闭时从 Talk 或 RingTalk 切入，结束自动回 Idle |

提交戒指后可切入 Thanks，再用 Talk 介绍货车。关闭对话时由玩法系统恢复玩家移动，发钥匙、更新任务和存档均由玩法处理，动画不会触发奖励。
Unity 播放模式临时实例测试覆盖左右各 112 个采样、两个返回待机过渡、三处脚底碰撞投射和三处遮挡关系。未接入正式关卡。
