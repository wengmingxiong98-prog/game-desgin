# L4 货车路线 · 美术二交接
目标分支 level-4_art-2，基于 LEVEL-4_MERGE 的 d422759。按本次授权，玩家与司机图使用 AI 辅助生成；皮卡用原创程序化像素绘制。服装参考本项目 L4Uniforms。演示沿用项目 L4_CargoCrate_Closed；货箱不是角色图片的一部分。

## 司机 NPC_Driver.prefab
根在脚底，使用 L4DepthSort、GroundPoint，Facing.localScale.x = 1 朝左，-1 朝右。复用食堂大妈的节点与运动学碰撞结构，不附加 AI。Animator.Play("CheckPass",0,0f) 等仅在进入时调用。单次结束保持末帧，下一动作由流程指定。

|状态|原画数|播放|说明|
|---|---:|---|---|
|Idle|2|循环|20/12 秒，末尾眨眼|
|CheckPass|2|单次|接过、查看凭证|
|Nod|2|单次|点头、招手|
|Walk|3|循环|空手走路，三张图按 1-2-3-2 循环|
|CarryWalk|3|循环|同样按 1-2-3-2 循环。双臂承托；货箱中心距脚点向前约 0.90、向上 1.39|
|Load|3|单次|12 fps，第 0、4、8 帧弯腰、举起、松手；第 8 帧将箱子交给 CargoSlot，只执行一次|

## 送货服玩家
Assets/Characters/L4Actions/ 下每人一张 *_CourierCarry.png 和两个 *_Courier_CarryIdle / CarryWalk 动画。12 fps，单格 418，26.59864 PPU。行走三张原画按 1-2-3-2 循环，每张保持 2 个时钟帧。动画绑定当前对象 SpriteRenderer，不改 L4ActionView。建议在 L4_Player_* 根下另挂一个空的显示子节点，局部缩放 1，局部位置 0，单独播放，期间隐藏原 visual，保留 Shadow。不要直接套用 Leo、Mia、Nina 的 visual 四倍缩放。转向同时镜像货箱偏移。凭证交接、空手离开复用原 Interact、Walk。

现有货箱贴图含透明边，以下为临时场景实测参考，单位为世界格，原始 Sprite 中心相对 GroundPoint，手持缩放 0.8，箱体显示在人物前面。

|角色|朝前|向上|
|---|---:|---:|
|Alex|0.80|1.72|
|Leo|0.82|1.60|
|Mia|0.78|1.78|
|Nina|0.77|1.74|

## L4_PickupTruck.prefab
Assets/Prefabs/L4/Props/，图片在 Assets/Art/L4/Props/。车头朝右。上车时将角色 GroundPoint 对齐 DoorPoint，不要直接把玩家根坐标当作脚底。司机和玩家依次到达，前一个淡出后释放碰撞。根与 GroundPoint 位于车轮中间地面，DriverStand (-3,0)，DoorPoint (0.625,-0.5)，CargoSlot (-1.25,0.9375) 代表箱底。Back 排序 -2，Front 2，货箱应在同一 SortingGroup 内用 0，不另挂深度排序。示例直接用原图时挂在 CargoSlot 下，localPosition=(0,0.63,0)，缩放 1；若挂入的是箱底 pivot 则偏移为零。Closed 与 Open 为根下同级节点，默认关；切换时一开一关。
Animator.Play("Idle") 轻震，Drive 四帧轮转，均不移动根。倒车、停车、对话、计时、淡出及结算由开发二处理。正式关卡需联调玩家交接、车辆路径和人物进出车门。
