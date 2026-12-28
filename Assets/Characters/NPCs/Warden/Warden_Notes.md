# L4 矫正中心主任 · C 版（技术名 Warden）
灰短发、窄框眼镜、深色西装、黄领带和工作证。角色原画使用 AI 辅助制作。Base / Motion / Charge / Reaction / Shock 各 9 格，PPU 依次为 154 / 147 / 146 / 156 / 151。
把 NPC_Warden.prefab 放在脚底位置。L4DepthSort 开启 Character 并绑定 GroundPoint。脚底水平胶囊 0.72 × 0.36，中心上移 0.18。交互范围由玩法单独检测。
## 接入
默认 Idle。切换时调用根节点 Animator.Play("Spotted", 0, 0f)，不要每帧重启。单次动作停在末帧，后续状态、实际位移和方向由 AI 指定。Facing.localScale.x 为 1 朝左、-1 朝右，身体和钥匙一起翻转。钥匙被偷时先将 Facing/MasterKey 设为不激活，再播放 KeyStolen；读档按存档恢复。钥匙只是独立显示件。
## 状态表（12 fps，帧从 0 开始）
|状态|帧数|说明|
|---|---:|---|
|Idle|33 循环|挺肚、推眼镜|
|Patrol|6 循环|背手昂首巡逻|
|Investigate|10|低头查看，不自动转身|
|Turn / Back / TurnBack|4 / 1 / 4|转向背面、保持背向、转回侧面|
|Face|1|正面保持|
|Spotted|10|放下文件夹并指人，第 4 帧可配提示音|
|Chase|4 循环|跑步追逐|
|Windup|9|脸红握拳，0.75 秒后可锁方向接 Dash|
|Dash|4 循环|冲刺，图中自带扬尘|
|Impact|9|普通撞击|
|PowerImpact|26|撞配电箱成功才播放，电击后眼镜歪斜|
|FlashlightDraw|10|断电后取出手电|
|FlashlightSearch / FlashlightWalk|27 / 6 循环|原地搜索 / 移动搜索，实际照明另接|
|KeyStolen|19|摸腰跺脚，第 9、13 帧可配脚步声|
|Trapped|22 循环|被反锁后拍门，第 3、11 帧接触|
## 验证
Unity 播放模式临时实例，18 个状态，左右朝向 × 钥匙显隐共 820 次采样。另测脚底碰撞和遮挡。预览为动作串联，不包含 AI、命中判定、门锁、掉落、灯光或音频逻辑。
