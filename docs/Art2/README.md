# House Arrest · L4 美术二 | 人物动画交接

[连续预览（GIF）](L4_Art2.gif) · 先看主任 / 普通警卫 / 食堂大妈与四名同学，再看便装、警卫服、送货员服，最后是投掷、进出草丛和货箱。四列依次为 Alex、Mia、Leo、Nina。预览是 Unity 临时实例的无声采样串联，非关卡录屏，不用于卡音效时间。人物帧图有 AI 辅助绘制。

## 开发二 | 怎样接入

所有路径相对于 [Assets/Characters](../../Assets/Characters/)。本分支交付人物，不替换地图组的 L4_Player_*，不修改前三关玩家和场景。

|对象|资源与参数|触发与退出|
|---|---|---|
|矫正中心主任|[Warden，18 状态](../../Assets/Characters/NPCs/Warden/Warden_Notes.md)，保留原技术名|Animator.Play("Windup",0,0f) 只在进入时执行一次。Dash 锁方向；普通撞击 Impact，有效断电 PowerImpact，按判定恢复或切手电。反锁成功才切 Trapped。|
|普通警卫|[Guard，14 状态](../../Assets/Characters/NPCs/Guard/Guard_Notes.md)|KitchenCheck → Inspect → WestWatch → ReturnToPost → Patrol；追逐优先。Stop、Phone 可作 L3 定帧。|
|食堂大妈|[LunchLady，5 状态](../../Assets/Characters/NPCs/LunchLady/LunchLady_Notes.md)|Talk / RingTalk → TalkEnd → Idle；Thanks 自动回待机。玩家控制由对话系统恢复。|
|同学|[NPCs/Classmates](../../Assets/Characters/NPCs/Classmates/)，4 个 NPC_Classmate_*，共享 L4_Classmate.controller|只实例化未选的三人。IsMoving（Bool）默认 false 为 Idle，true 为 walk，停止设回 false。朝右设 visual 的 SpriteRenderer.flipX=true。由 AI 移动 Kinematic 刚体并处理避障，切勿挂玩家输入或背包。|
|换装|[L4Uniforms](../../Assets/Characters/L4Uniforms/README.md)，8 个 SpriteLibraryAsset|先缓存本人的便装库；按同名库切换，沿用 IsMoving / IsSneaking、Interact 和原有 Idle / Walk / Sneak / Interact 标签。不要用制服播放 Study。|
|玩家动作|[L4Actions](../../Assets/Characters/L4Actions/README.md)，4 个 *_L4Actions.prefab，三种外观 × 五动作 × 四人|挂在同名 L4 玩家 visual 下，局部位置归零。调用 Play(Throw / BushEnter / BushExit / CrateEnter / CrateExit)，检查 Busy、Hidden。重生调用 ResetView() 并恢复便装。详见链接。|

复用：Character_Idle、Character_Walk、原便装库和移动控制器。已交付：主任 C 版替换旧外观，保留 Warden 接口，Guard 与 LunchLady 独立控制器。此次新增：同学、制服、玩家动作和本交接。没有改写原玩家参数。

## 美术三 | 锚点与层级

- 同学根节点位于脚底，GroundPoint 局部零点，L4DepthSort 的 Character 开启；脚底胶囊 0.72 × 0.36，中心 Y=0.18，非交互范围。同学和玩家的根节点位置定义不同，出生点请按 GroundPoint 对齐。
- 地图版玩家根缩放 XY=0.18，Alex 的 visual 缩放为 1，另外三人为 4；脚点局部 Y=-7.24，Nina 为 -7.16。同学已将这个差异折入子节点，不需要再次缩放。
- 主任和警卫镜像 Facing 整组而非单独身体；钥匙为独立节点 MasterKey / WarehouseKey，丢失后按状态隐藏。默认巡逻朝左，警卫后厨检查朝右。草丛与箱体的前景遮挡由地图放置。

## 美术一 | 关键帧与声音

12 fps，帧从 0 起算。实际发声只保留一个入口。不要按 GIF 计时。

|动作|建议时机|
|---|---|
|Warden_Windup / Dash|蓄力第 0 帧预警，9 帧即 0.75 秒后可接冲刺，冲刺第 0 帧起步。|
|Impact / PowerImpact|命中事件对齐第 0 帧。仅成功撞开配电箱时接电击、熄灯声；未开盖与墙走普通撞击。|
|Trapped|第 3、11 帧拍门。落闩声绑定门闩成功事件，非拍门循环；具体落闩帧需门的负责人提供。读档不重发落闩或掉卡。|
|Guard_Inspect / Patrol|第 3 帧背向，第 8 帧转向西门；巡逻第 0、3 帧迈步。|
|Throw|第 5 帧约 0.417 秒触发 Released(掌心世界位置)，按 flipX 镜像。此前可 CancelThrow，落地声由真实碰撞触发。|
|BushEnter / BushExit / CrateEnter / CrateExit|草丛单程 6 帧，货箱单程 10 帧，入箱成功后才开始。|

## 验收边界

- Unity 临时实例：同学双向行走和停步、三高度脚底检测和排序；检查 97 个 L4 独立片段、控制器和 60 个挂件片段槽。预览中同学原地踏步是演示，动画不写角色位移。
- 正式地图待联调：玩家选择后排除本人、对话恢复移动、门槛反锁阻挡、警卫追逐中断、开盖与撞击分支、真实石子和落点、暂停与重生、跨场景声音不重复。不得用动画结束替代判定。

