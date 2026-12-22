// SWE 305 House Arrest - Level 3
// Human-like visual 7-route stealth playthrough showcase & automated verifier.
// Press [F9] in Play Mode (or Menu -> HouseArrest / L3 / Run Auto-Playtest) to watch the player
// physically explore, loot the bedroom wardrobe, craft lockpicks at the desk, unlock doors,
// sneak past cameras/Alice/Mom/Dad, wait for real pickpocket windows behind Mom & Dad,
// climb ZStairs, and clear ALL 7 escape routes end-to-end — resetting cleanly after each ending!
// Writes full pass/fail report to Logs/L3_AutoPlaytest_Report.txt.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HouseArrest.L3
{
    public class L3_AutoPlaytest : MonoBehaviour
    {
        public static L3_AutoPlaytest Instance { get; private set; }
        public static bool AutoStartOnNextPlay { get; set; }
        public static bool AutoTestFailureOnNextPlay { get; set; }
        public static bool ExitUnityWhenDone { get; set; }

        [Header("Human-Like Visual Pacing")]
        [SerializeField] private float walkSpeed = 6.8f;
        [SerializeField] private float sneakSpeed = 4.2f;
        [SerializeField] private float pathCellSize = 0.5f;
        [SerializeField] private Vector2 playerCheckSize = new Vector2(0.76f, 0.42f);

        private L3_CoreBridge _bridge;
        private L3_LevelController _controller;
        private L3_PlayerAgent _agent;
        private PlayerMovement _movement;
        private Rigidbody2D _body;
        private L3_KeypadOverlay _keypad;

        private bool _isRunning;
        private int _currentRouteIndex;
        private int _clearedRoutesCount;
        private string _currentRouteTitle = "待机中（按 F9 开始 7 条路线可视化通关演示）";
        private string _currentStep = "包含：1A双锁 / 1B偷妈钥匙 / 2A蛋糕密码 / 2B偷爸遥控 / 2C撬棍 / 3A香肠后院 / 3BMia后院";
        private string _bannerMessage = "";
        private int _passCount;
        private int _failCount;
        private int _capturesDuringRun;
        private int _alertsDuringRun;
        private readonly List<string> _reportLines = new();
        private readonly List<string> _capturedErrors = new();
        private bool _lastClearReceived;
        private L3_ExitId _lastClearedExit;
        private L3_EndingType _lastClearedEnding;
        private bool _sneakingActive;
        private float _sneakHoldUntil;
        private bool _previousRunInBackground;
        private bool _ownsBackgroundSetting;
        private L3_PickpocketWindowScheduler[] _cachedParents;
        private L3_SecurityCamera[] _cachedCameras;
        private L3_AliceBribeInteractable _cachedAlice;
        private L3_DogeBribeInteractable _cachedDoge;

        private static readonly BindingFlags PrivateInst = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo CamCurrentAngleField = typeof(L3_SecurityCamera).GetField("_currentAngle", PrivateInst);
        private static readonly FieldInfo CamRangeField = typeof(L3_SecurityCamera).GetField("visionRange", PrivateInst);
        private static readonly FieldInfo CamHalfAngleField = typeof(L3_SecurityCamera).GetField("coneHalfAngle", PrivateInst);
        private static readonly FieldInfo ParentInWindowField = typeof(L3_PickpocketWindowScheduler).GetField("_inPickpocketWindow", PrivateInst);
        private static readonly FieldInfo ParentTimerField = typeof(L3_PickpocketWindowScheduler).GetField("_stateTimer", PrivateInst);
        private static readonly FieldInfo ParentRangeField = typeof(L3_PickpocketWindowScheduler).GetField("visionRange", PrivateInst);
        private static readonly FieldInfo ParentHalfAngleField = typeof(L3_PickpocketWindowScheduler).GetField("visionHalfAngle", PrivateInst);
        private static readonly FieldInfo ParentRoleField = typeof(L3_PickpocketWindowScheduler).GetField("parentRole", PrivateInst);
        private static readonly FieldInfo AliceFacingField = typeof(L3_AliceBribeInteractable).GetField("_facing", PrivateInst);

        public bool IsRunning => _isRunning;
        public bool IsFailurePreview { get; private set; }
        private float EffectiveWalkSpeed => walkSpeed;
        private float EffectiveSneakSpeed => sneakSpeed;
        private float ActionPause => 0.16f;
        private float EndingBannerSeconds => Application.isBatchMode ? 0.25f : 1.8f;

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRunnerInL3Scene()
        {
            var bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (bridge == null) return;
            if (FindFirstObjectByType<L3_AutoPlaytest>() == null)
            {
                bridge.gameObject.AddComponent<L3_AutoPlaytest>();
            }
        }
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (Application.isBatchMode)
            {
                AudioListener.volume = 0f;
                AudioListener.pause = true;
            }
        }

        private void OnEnable()
        {
            Application.logMessageReceived += HandleUnityLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleUnityLog;
            UnsubscribeBridge();
            ReleaseBotControl();
            RestoreBackgroundSetting();
        }

        private void Start()
        {
            ResolveReferences();
            if (AutoStartOnNextPlay)
            {
                AutoStartOnNextPlay = false;
                StartFullPlaytest();
            }
            else if (AutoTestFailureOnNextPlay)
            {
                AutoTestFailureOnNextPlay = false;
                StartFailureModalTest();
            }
        }

        private void Update()
        {
            if (_isRunning) return;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                StartFullPlaytest();
            }
#endif
        }

        public void StartAutoRun() => StartFullPlaytest();

        public void StartFullPlaytest()
        {
            if (_isRunning) return;
            ResolveReferences();
            if (_bridge == null || _controller == null || _agent == null)
            {
                Debug.LogError("[L3_AutoPlaytest] Missing L3_CoreBridge, L3_LevelController, or L3_PlayerAgent!");
                return;
            }
            StartCoroutine(RunAll7RoutesVisualShowcase());
        }

        public void StartFailureModalTest()
        {
            if (_isRunning) return;
            ResolveReferences();
            if (_bridge == null || _controller == null) return;
            StartCoroutine(RunFailureModalPreview());
        }

        private void ResolveReferences()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_controller == null) _controller = FindFirstObjectByType<L3_LevelController>();
            if (_agent == null) _agent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_movement == null && _agent != null) _movement = _agent.GetComponent<PlayerMovement>();
            if (_body == null && _agent != null) _body = _agent.GetComponent<Rigidbody2D>();
            if (_keypad == null) _keypad = FindFirstObjectByType<L3_KeypadOverlay>();
        }

        private void SubscribeBridge()
        {
            if (_bridge == null) return;
            UnsubscribeBridge();
            _bridge.OnLevelCleared += HandleLevelCleared;
            _bridge.OnPlayerCaught += HandleCaught;
            _bridge.OnAlertTriggered += HandleAlert;
        }

        private void UnsubscribeBridge()
        {
            if (_bridge == null) return;
            _bridge.OnLevelCleared -= HandleLevelCleared;
            _bridge.OnPlayerCaught -= HandleCaught;
            _bridge.OnAlertTriggered -= HandleAlert;
        }

        private void LockForBot()
        {
            if (_movement != null)
            {
                _movement.SetMovementLocked(true);
                // Disable PlayerMovement.Update while bot drives so it never resets Animator IsMoving/IsSneaking every frame
                _movement.enabled = false;
            }
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                // Kinematic + Interpolation.None prevents Box2D FixedUpdate from fighting transform.position (causes walking stutter!)
                _body.bodyType = RigidbodyType2D.Kinematic;
                _body.interpolation = RigidbodyInterpolation2D.None;
            }
            if (_agent != null) _agent.SetBotDriveState(true, moving: false, sneaking: false, moveDirX: 0f);
            RefreshSceneCaches();
        }

        private void ReleaseBotControl()
        {
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                _body.bodyType = RigidbodyType2D.Dynamic;
                _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            }
            if (_agent != null) _agent.SetBotDriveState(false, false, false, 0f);
            if (_movement != null)
            {
                _movement.enabled = true;
                _movement.SetMovementLocked(false);
            }
        }

        private void RefreshSceneCaches()
        {
            _cachedParents = FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None);
            _cachedCameras = FindObjectsByType<L3_SecurityCamera>(FindObjectsSortMode.None);
            _cachedAlice = FindFirstObjectByType<L3_AliceBribeInteractable>();
            _cachedDoge = FindFirstObjectByType<L3_DogeBribeInteractable>();
        }

        private void HandleUnityLog(string condition, string stackTrace, LogType type)
        {
            if (!_isRunning) return;
            // The editor search index can throw on startup in batch mode, independently of the scene.
            if (Application.isBatchMode && type == LogType.Exception &&
                stackTrace.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup")) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _capturedErrors.Add($"[{type}] {condition}");
            }
        }

        private void HandleLevelCleared(L3_ExitId exitId, L3_EndingType ending)
        {
            _lastClearReceived = true;
            _lastClearedExit = exitId;
            _lastClearedEnding = ending;
        }

        private void HandleCaught(string reason, bool isFinal)
        {
            _capturesDuringRun++;
            Debug.LogWarning($"[L3_AutoPlaytest] Caught during stealth showcase: {reason}");
        }

        private void HandleAlert(string source, Vector2 pos)
        {
            _alertsDuringRun++;
        }

        private void Record(bool passed, string name, string detail = "")
        {
            if (passed) _passCount++; else _failCount++;
            string tag = passed ? "PASS" : "FAIL";
            string line = string.IsNullOrEmpty(detail) ? $"[{tag}] {name}" : $"[{tag}] {name} — {detail}";
            _reportLines.Add(line);
            if (passed) Debug.Log($"[L3_AutoPlaytest] {line}");
            else Debug.LogWarning($"[L3_AutoPlaytest] {line}");
        }

        private IEnumerator RunFailureModalPreview()
        {
            _isRunning = true;
            IsFailurePreview = true;
            _currentRouteTitle = "UI-11 失败结算演示";
            _currentStep = "触发 3 次被抓验证失败弹窗";
            _controller.ResetInPlaceWithoutReload();
            ResetHudModalFlags(FindFirstObjectByType<L3_WhiteboxHUD>());
            yield return new WaitForSecondsRealtime(0.2f);

            int maxChances = _bridge.MaxChances;
            for (int i = 0; i < maxChances; i++)
            {
                ResetCaptureGrace(_bridge);
                _bridge.TriggerCaught($"失败测试第 {i + 1} 次被抓");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            _currentStep = "失败弹窗已弹出";
            IsFailurePreview = false;
            _isRunning = false;
        }

        // =========================================================================
        // MAIN 7-ROUTE HUMAN-LIKE VISUAL SHOWCASE
        // Every route starts fresh in the upstairs bedroom, physically explores,
        // crafts, unlocks doors, sneaks past threats, clears the exit, displays an
        // ending banner, and cleanly resets for the next route!
        // =========================================================================
        private IEnumerator RunAll7RoutesVisualShowcase()
        {
            _isRunning = true;
            _previousRunInBackground = Application.runInBackground;
            _ownsBackgroundSetting = true;
            Application.runInBackground = true;
            _passCount = 0;
            _failCount = 0;
            _capturesDuringRun = 0;
            _alertsDuringRun = 0;
            _clearedRoutesCount = 0;
            _bannerMessage = "";
            _reportLines.Clear();
            _capturedErrors.Clear();
            _reportLines.Add($"=== L3 All-7-Routes Human-Like Visual Showcase Report ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

            SubscribeBridge();

            // ---------------------------------------------------------------------
            // ROUTE 1/7: Exit 1A — Double-Lock Front Door (Key #1 + Safe 1203 Key #2)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(1, "路线 1/7：出口1A 双锁大门正规线 (Alex)", L3_CharacterId.Alex);

            // Sanity checks on first startup
            bool hasFloorCtrl = L3_FloorController.Instance != null;
            var anim = _agent.GetComponent<Animator>();
            Record(hasFloorCtrl && anim != null && anim.enabled && anim.runtimeAnimatorController != null,
                "基础环境就绪 (L3_FloorController + 主角 Animator + 统一 HUD)");
            Record(FindFirstObjectByType<RoomWallVisibilityManager>() != null && FindFirstObjectByType<RoomSlotSortingManager>() != null,
                "最新 L2 进房藏墙与房间深度排序生效");

            yield return WalkAndInteractByName("Pickup_Sock_Bedroom", "卧室拿袜子（准备蒙二楼摄像头）");
            yield return WalkAndInteractByName("Pickup_BasicLockpick_Desk", "书桌拿简易撬锁器（开书房门）");
            yield return WalkAndInteractByName("Pickup_Hanger_Bedroom", "卧室拾取衣架");
            yield return CraftAtBedroomDesk(craftReinforced: false, "书桌制作台把衣架做成简易撬锁器（开主卧门）");

            // Study room -> Safe Clue (1203)
            yield return WalkAndInteractByName("Pickup_SafeClue_Study", "撬开书房门 → 拿保险柜密码线索 (1203)");
            Record(_bridge.HasItem(L3_ItemId.SafeClue), "[路线1A] 获得保险柜密码线索 (1203)");

            // Blind Camera #1 from safe blind spot
            yield return WalkAndInteractByName("Camera_1_Upstairs", "绕到二楼摄像头盲区，用袜子蒙住 30 秒", customStopDist: 2.25f);
            var cam1 = GameObject.Find("Camera_1_Upstairs")?.GetComponent<L3_SecurityCamera>();
            Record(cam1 != null && cam1.IsBlinded, "[路线1A] 袜子成功蒙住二楼摄像头#1");

            // Parents' bedroom -> Key #1 + Safe Keypad 1203 -> Key #2
            yield return WalkAndInteractByName("Pickup_Key1_ParentsRoom", "撬开父母主卧门 → 拿大门钥匙#1");
            Record(_bridge.HasItem(L3_ItemId.Key1), "[路线1A] 获得大门钥匙#1");

            yield return WalkAndInteractByName("Safe_ParentsBedroom_Key2", "走到父母保险柜前输入密码 1203");
            yield return new WaitForSeconds(ActionPause);
            if (_keypad != null && _keypad.IsOpen)
            {
                yield return TypeKeypadCodeVisually(_keypad, _bridge.GetConfig().safePasscode);
            }
            Record(_bridge.GetFlag(L3_Constants.FlagSafeOpen) && _bridge.HasItem(L3_ItemId.Key2), "[路线1A] 密码 1203 打开保险柜拿钥匙#2");

            // Walk down real ZStairs -> Peek foyer -> Unlock Front Door!
            yield return WalkZStairs(goingDown: true);
            GameObject downRoot = FindDownstairsRoot();
            yield return WaitForFoyerSafeFromParents(downRoot);
            _lastClearReceived = false;
            yield return ApproachFrontDoor(downRoot);
            yield return WalkAndInteractByName("Exit1_FrontDoor", "观察玄关避开父母 → 双钥匙解锁正门逃出！", forceSneak: true);
            bool r1aOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_FrontDoor &&
                _bridge.HasItem(L3_ItemId.SafeClue) && _bridge.GetFlag(L3_Constants.FlagSafeOpen);
            Record(r1aOk, "[路线 1/7] 出口1A（双锁大门正规线）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r1aOk, "【1/7 通关】出口1A：双锁大门正规线！");

            // ---------------------------------------------------------------------
            // ROUTE 2/7: Exit 1B — Mom Kitchen Cooking Pickpocket Shortcut (Leo · 4 Chances)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(2, "路线 2/7：出口1B Mom厨房扒窃捷径 (Leo · 4次机会)", L3_CharacterId.Leo);
            Record(_bridge.MaxChances == 4 && _bridge.RemainingChances == 4, "[路线1B] 角色特性 Leo：4 次机会生效");

            yield return WalkAndInteractByName("Pickup_BasicLockpick_Desk", "书桌拿简易撬锁器（准备开厨房门）");
            yield return WalkZStairs(goingDown: true);

            // Walk to a safe peek spot outside kitchen and wait for Mom's real cooking window
            downRoot = FindDownstairsRoot();
            if (downRoot != null)
            {
                Vector2 ds = downRoot.transform.position;
                bool peekOk = false;
                yield return WalkToWorldPoint(ds + new Vector2(36.0f, 1.5f), "潜行到厨房门外走廊，观察等待 Mom 去灶台做饭...", ok => peekOk = ok, stopDist: 1.0f);
            }

            L3_PickpocketWindowScheduler mom = FindParentByRole(L3_ParentRole.Mom);
            yield return WaitForParentPickpocketWindow(mom, "潜行等待 Mom 走进厨房背身做饭（进入扒窃窗口）...");
            bool stoleMomKey = false;
            yield return SneakBehindAndPickpocket(mom, L3_ItemId.MomBackupKey, "静步绕到 Mom 背后按 E 扒窃【妈妈备用钥匙】！", ok => stoleMomKey = ok);
            Record(stoleMomKey && _bridge.HasItem(L3_ItemId.MomBackupKey), "[路线1B] 成功从做饭中的 Mom 背后扒窃【妈妈备用钥匙】");

            yield return WaitForFoyerSafeFromParents(downRoot);
            yield return ApproachFrontDoor(downRoot);
            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit1_FrontDoor", "持妈妈备用钥匙直奔正门一键解双锁逃出！", forceSneak: true);
            bool r1bOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_FrontDoor && stoleMomKey;
            Record(r1bOk, "[路线 2/7] 出口1B（Mom 扒窃备用钥匙捷径）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r1bOk, "【2/7 通关】出口1B：Mom 厨房扒窃捷径！");

            // ---------------------------------------------------------------------
            // ROUTE 3/7: Exit 2A — Locked Fridge Cake -> Bribe Alice -> Garage 4826 (Nina · 6 Slots)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(3, "路线 3/7：出口2A 蛋糕收买Alice密码线 (Nina · 6格背包)", L3_CharacterId.Nina);
            Record(_bridge.MaxInventorySlots == 6 && _bridge.MaxSafeBoxSlots == 3, "[路线2A] 角色特性 Nina：6 格背包 + 3 格安全箱生效");

            yield return WalkAndInteractByName("Pickup_BasicLockpick_Desk", "书桌拿简易撬锁器（开厨房门）");
            yield return WalkAndInteractByName("Pickup_Hanger_Bedroom", "卧室拿衣架");
            yield return CraftAtBedroomDesk(craftReinforced: false, "书桌制作第 2 个简易撬锁器（开上锁蛋糕冰箱）");
            yield return WalkZStairs(goingDown: true);

            downRoot = FindDownstairsRoot();
            Vector2 kitchenLookout = (Vector2)downRoot.transform.position + new Vector2(36f, 1.5f);
            yield return WalkToWorldPoint(kitchenLookout, "静步到厨房门外，准备趁 Mom 背身往返冰箱...", _ => { },
                stopDist: 0.65f, forceSneak: true);
            yield return WaitForFreshCookingWindow();
            yield return WalkAndInteractByName("Kitchen_LockedFridge_Cake", "潜行进厨房 → 撬开上锁冰箱拿【蛋糕】", forceSneak: true);
            Record(_bridge.GetFlag(L3_Constants.FlagKitchenFridgeOpen) && _bridge.HasItem(L3_ItemId.Cake), "[路线2A] 撬开上锁冰箱获得蛋糕");

            // Leave through the same doorway before the cooking window closes.
            yield return WalkToWorldPoint(kitchenLookout, "拿到蛋糕，趁 Mom 还在做饭静步撤出厨房...", _ => { },
                stopDist: 0.65f, forceSneak: true);
            yield return WalkZStairs(goingDown: false);
            bool bribedAlice = false;
            yield return WalkToMovingAliceAndBribe(ok => bribedAlice = ok);
            Record(bribedAlice && _bridge.GetFlag(L3_Constants.FlagAliceBribed) && _bridge.HasItem(L3_ItemId.GarageClue),
                "[路线2A] 上二楼用蛋糕收买 Alice，拿到车库密码 4826");

            // Go back downstairs -> Garage -> Enter 4826 on keypad!
            yield return WalkZStairs(goingDown: true);
            yield return EnterGarageViaDoorway(downRoot, "穿过车库门洞进入车库...");
            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit2_GarageGate", "走到车库密码门前输入 Alice 给的 4826！", customStopDist: 1.9f);
            yield return new WaitForSeconds(ActionPause);
            if (_keypad != null && _keypad.IsOpen)
            {
                yield return TypeKeypadCodeVisually(_keypad, _bridge.GetConfig().garagePasscode);
            }
            bool r2aOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_GarageGate && bribedAlice;
            Record(r2aOk, "[路线 3/7] 出口2A（上锁冰箱蛋糕→收买Alice→4826车库门）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r2aOk, "【3/7 通关】出口2A：蛋糕收买 Alice 密码线！");

            // ---------------------------------------------------------------------
            // ROUTE 4/7: Exit 2B — Dad Living Room Dozing Pickpocket Shortcut (Alex)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(4, "路线 4/7：出口2B Dad沙发打瞌睡扒窃捷径 (Alex)", L3_CharacterId.Alex);

            yield return WalkZStairs(goingDown: true);
            downRoot = FindDownstairsRoot();
            if (downRoot != null)
            {
                Vector2 ds = downRoot.transform.position;
                bool peekOk = false;
                yield return WalkToWorldPoint(ds + new Vector2(37.5f, 2.0f), "潜行在楼梯口走廊隐蔽观察，等待 Dad 去沙发打瞌睡...", ok => peekOk = ok, stopDist: 1.0f, forceSneak: true);
            }

            L3_PickpocketWindowScheduler dad = FindParentByRole(L3_ParentRole.Dad);
            yield return WaitForParentPickpocketWindow(dad, "潜行等待 Dad 坐上沙发打瞌睡（出现 Zzz 扒窃窗口）...");
            bool stoleDadRemote = false;
            yield return SneakBehindAndPickpocket(dad, L3_ItemId.GarageRemote, "静步绕到 Dad 背后按 E 扒窃【车库遥控器】！", ok => stoleDadRemote = ok);
            Record(stoleDadRemote && _bridge.HasItem(L3_ItemId.GarageRemote), "[路线2B] 成功从打瞌睡的 Dad 背后扒窃【车库遥控器】");

            yield return EnterGarageViaDoorway(downRoot, "持车库遥控器穿过门洞进入车库...");
            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit2_GarageGate", "持车库遥控器在车库门前一键升门逃出！", customStopDist: 1.9f);
            bool r2bOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_GarageGate && stoleDadRemote;
            Record(r2bOk, "[路线 4/7] 出口2B（Dad 扒窃车库遥控器捷径）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r2bOk, "【4/7 通关】出口2B：Dad 沙发扒窃捷径！");

            // ---------------------------------------------------------------------
            // ROUTE 5/7: Exit 2C — Garage Crowbar Non-Bribe Force Open (Alex)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(5, "路线 5/7：出口2C 车库撬棍不贿赂强开线 (Alex)", L3_CharacterId.Alex);

            yield return WalkZStairs(goingDown: true);
            downRoot = FindDownstairsRoot();
            yield return EnterGarageViaDoorway(downRoot, "避开 Mom 潜行穿过车库门洞进入车库...");
            yield return WalkAndInteractByName("Pickup_Crowbar_Garage", "走到车库工具台拾取【撬棍】");
            Record(_bridge.HasItem(L3_ItemId.Crowbar), "[路线2C] 车库拾取撬棍 (Crowbar)");

            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit2_GarageGate", "不贿赂 Alice，直接用撬棍强开车库门逃出！", customStopDist: 1.9f);
            bool r2cOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_GarageGate && !_bridge.GetFlag(L3_Constants.FlagAliceBribed);
            Record(r2cOk, "[路线 5/7] 出口2C（撬棍不贿赂强开线）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r2cOk, "【5/7 通关】出口2C：车库撬棍不贿赂线！");

            // ---------------------------------------------------------------------
            // ROUTE 6/7: Exit 3A — Locked Cabinet Sausage -> Bribe Doge -> Yard Door (Alex · Free Basic Lock)
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(6, "路线 6/7：出口3A 高级香肠收买Doge后院线 (Alex · 免开基础锁)", L3_CharacterId.Alex);

            yield return WalkAndInteractByName("Pickup_BasicLockpick_Desk", "书桌拿简易撬锁器（开书房门）");
            yield return WalkAndInteractByName("Pickup_Hanger_Bedroom", "卧室拿衣架");
            yield return CraftAtBedroomDesk(craftReinforced: false, "书桌制作简易撬锁器（开厨房门）");
            yield return WalkAndInteractByName("Pickup_Screwdriver_Study", "撬开书房门 → 拿【螺丝刀】（撬后院加固门）");
            Record(_bridge.HasItem(L3_ItemId.Screwdriver), "[路线3A] 获得书房螺丝刀");

            yield return WalkZStairs(goingDown: true);
            downRoot = FindDownstairsRoot();
            yield return WaitForKitchenSafeFromMom(downRoot);
            yield return WalkAndInteractByName("Kitchen_LockedCabinet_Basic", "进厨房发动 Alex 免道具特性打开上锁储物柜拿【高级香肠】", forceSneak: true);
            Record(_bridge.GetFlag(L3_Constants.FlagKitchenCabinetOpen) && _bridge.HasItem(L3_ItemId.PremiumSausage),
                "[路线3A] Alex 免道具开启厨房基础锁储物柜并获得高级香肠");

            yield return WaitForKitchenExitSafeFromMom(downRoot);

            yield return WalkAndInteractByName("NPC_Doge", "穿过后院门静步靠近 Doge，喂【高级香肠】收买！", customStopDist: 1.9f);
            Record(_bridge.GetFlag(L3_Constants.FlagDogeBribed), "[路线3A] 成功用高级香肠收买 Doge");

            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit3_YardDoor", "避开后院摄像头 → 用螺丝刀撬开加固后院门翻墙逃出！", customStopDist: 1.9f);
            bool r3aOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_YardDoor &&
                _bridge.GetFlag(L3_Constants.FlagDogeBribed);
            Record(r3aOk, "[路线 6/7] 出口3A（高级香肠收买Doge + 加固后院门）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r3aOk, "【6/7 通关】出口3A：高级香肠后院线！");

            // ---------------------------------------------------------------------
            // ROUTE 7/7: Exit 3B — Mia Immunity + Crafted Reinforced Lockpick Kit -> Yard Door
            // ---------------------------------------------------------------------
            yield return BeginFreshRoute(7, "路线 7/7：出口3B Mia免收买Doge+强化撬锁套装 (Mia)", L3_CharacterId.Mia);

            yield return WalkAndInteractByName("Pickup_BasicLockpick_Desk", "书桌拿简易撬锁器（开书房门）");
            yield return WalkAndInteractByName("Pickup_Hanger_Bedroom", "卧室拿衣架（留作合成强化套装）");
            yield return WalkAndInteractByName("Pickup_Screwdriver_Study", "撬开书房门 → 拿【螺丝刀】");
            yield return CraftAtBedroomDesk(craftReinforced: true, "回卧室书桌制作台合成【强化撬锁套装】（衣架+螺丝刀）");
            Record(_bridge.HasItem(L3_ItemId.ReinforcedLockpickKit), "[路线3B] 书桌成功合成强化撬锁套装");

            yield return WalkZStairs(goingDown: true);
            _lastClearReceived = false;
            yield return WalkAndInteractByName("Exit3_YardDoor", "Mia 免疫 Doge 吠叫 → 直闯花园用强化撬锁套装逃出！", customStopDist: 1.9f);
            bool r3bOk = _lastClearReceived && _lastClearedExit == L3_ExitId.L3_YardDoor && !_bridge.GetFlag(L3_Constants.FlagDogeBribed);
            Record(r3bOk, "[路线 7/7] 出口3B（Mia 特性免收买 Doge + 强化撬锁套装）全程可视化通关成功！");
            yield return CelebrateAndResetAfterRoute(r3bOk, "【7/7 全部通关】出口3B：Mia 强化套装线！");

            // Final zero-capture & zero-error assertions
            Record(_capturesDuringRun == 0, $"7 条路线全程可视化通关被抓次数 = {_capturesDuringRun}", $"alerts={_alertsDuringRun}");
            Record(_capturedErrors.Count == 0, $"7 条路线运行期间 Unity 控制台报错数 = {_capturedErrors.Count}",
                _capturedErrors.Count > 0 ? string.Join(" | ", _capturedErrors) : "0 Errors / 0 Exceptions");

            _reportLines.Add($"=== SUMMARY: ROUTES={_clearedRoutesCount}/7, PASS={_passCount}, FAIL={_failCount}, CAPTURES={_capturesDuringRun}, ERRORS={_capturedErrors.Count} ===");
            WriteReportFile();

            // Clean final reset back to playable Upstairs state
            _controller.ResetInPlaceWithoutReload();
            _bridge.SwitchCharacterForTesting(L3_CharacterId.Alex);
            ResetHudModalFlags(FindFirstObjectByType<L3_WhiteboxHUD>());
            ReleaseBotControl();
            UnsubscribeBridge();
            RestoreBackgroundSetting();

            _currentRouteTitle = $"7 条路线可视化演示全部完成！（通关 {_clearedRoutesCount}/7）";
            _currentStep = $"PASS={_passCount} | FAIL={_failCount} | 被抓={_capturesDuringRun} — 现在可自由手动游玩";
            _bannerMessage = "";
            _isRunning = false;

#if UNITY_EDITOR
            if (ExitUnityWhenDone)
            {
                ExitUnityWhenDone = false;
                int exitCode = (_failCount == 0 && _capturesDuringRun == 0 && _capturedErrors.Count == 0 && _clearedRoutesCount == 7) ? 0 : 1;
                UnityEditor.EditorApplication.Exit(exitCode);
            }
#endif
        }

        private void RestoreBackgroundSetting()
        {
            if (!_ownsBackgroundSetting) return;
            Application.runInBackground = _previousRunInBackground;
            _ownsBackgroundSetting = false;
        }

        // =========================================================================
        // HUMAN-LIKE ROUTE HELPERS
        // =========================================================================

        private IEnumerator BeginFreshRoute(int routeIndex, string title, L3_CharacterId character)
        {
            _currentRouteIndex = routeIndex;
            _currentRouteTitle = title;
            _currentStep = "重置关卡至二楼主角卧室...";
            _bannerMessage = "";
            _lastClearReceived = false;

            _controller.ResetInPlaceWithoutReload();
            _bridge.SwitchCharacterForTesting(character);
            ResetHudModalFlags(FindFirstObjectByType<L3_WhiteboxHUD>());
            if (L3_FloorController.Instance != null)
            {
                L3_FloorController.SetFloor(L3_FloorId.Upstairs);
            }
            _sneakingActive = false;
            _sneakHoldUntil = 0f;
            LockForBot();
            yield return new WaitForSeconds(ActionPause);
        }

        private IEnumerator CelebrateAndResetAfterRoute(bool cleared, string bannerText)
        {
            if (cleared) _clearedRoutesCount++;
            _bannerMessage = cleared ? bannerText : $"【第 {_currentRouteIndex}/7 线未完成】即将重置继续...";
            _currentStep = cleared ? "通关成功！展示结局后重置关卡..." : "准备重置进入下一条路线...";
            _agent.SetBotDriveState(true, moving: false, sneaking: false, moveDirX: 0f);
            yield return new WaitForSeconds(EndingBannerSeconds);
            _bannerMessage = "";
        }

        private IEnumerator CraftAtBedroomDesk(bool craftReinforced, string stepLabel)
        {
            yield return WalkAndInteractByName("CraftingDesk_Bedroom", stepLabel);
            var crafting = CraftingUI.Instance;
            if (crafting == null || !CraftingUI.IsOpen) yield break;

            var result = craftReinforced ? SearchItemType.LockpickKit : SearchItemType.Lockpick;
            foreach (var recipe in crafting.Recipes)
            {
                if (recipe.result != result) continue;
                typeof(CraftingUI).GetMethod("TryCraft", PrivateInst)?.Invoke(crafting, new object[] { recipe });
                break;
            }
            yield return new WaitForSeconds(ActionPause);
            crafting.Close();
        }

        private IEnumerator TypeKeypadCodeVisually(L3_KeypadOverlay keypad, string code)
        {
            var t = typeof(L3_KeypadOverlay);
            var enteredField = t.GetField("_entered", PrivateInst);
            string built = "";
            for (int i = 0; i < code.Length; i++)
            {
                built += code[i];
                enteredField?.SetValue(keypad, built);
                yield return new WaitForSeconds(Application.isBatchMode ? 0.03f : 0.2f);
            }
            t.GetMethod("Submit", PrivateInst)?.Invoke(keypad, null);
            yield return new WaitForSeconds(ActionPause);
        }

        private IEnumerator WaitForParentPickpocketWindow(L3_PickpocketWindowScheduler parent, string waitLabel)
        {
            if (parent == null) yield break;
            float deadline = Time.time + 36f;
            while (Time.time < deadline)
            {
                if (parent.enabled && parent.IsPickpocketWindowActive)
                {
                    float rem = ParentTimerField != null ? (float)ParentTimerField.GetValue(parent) : 10f;
                    float approachSeconds = Vector2.Distance(_agent.transform.position, parent.transform.position) /
                        EffectiveSneakSpeed + 2.5f;
                    if (rem >= Mathf.Clamp(approachSeconds, 3.5f, 8.5f)) yield break;
                }
                _currentStep = waitLabel;
                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private IEnumerator EnterGarageViaDoorway(GameObject downRoot, string stepLabel)
        {
            if (downRoot == null) yield break;
            Vector2 ds = downRoot.transform.position;
            bool ok = false;
            yield return WalkToWorldPoint(ds + new Vector2(39.5f, -12.0f), stepLabel, res => ok = res, stopDist: 1.0f);
        }

        private IEnumerator SneakBehindAndPickpocket(L3_PickpocketWindowScheduler parent, L3_ItemId expectedLoot, string stepLabel, Action<bool> onDone)
        {
            if (parent == null)
            {
                onDone?.Invoke(false);
                yield break;
            }

            for (int attempt = 0; attempt < 2 && !_bridge.HasItem(expectedLoot); attempt++)
            {
                if (attempt > 0)
                    yield return WaitForParentPickpocketWindow(parent, $"隐蔽等待 {parent.name} 下一次背身窗口...");
                if (!parent.IsPickpocketWindowActive || !parent.isActiveAndEnabled) break;

                Vector2 behindSpot = (Vector2)parent.transform.position - parent.FacingDirection.normalized * 1.15f;
                bool arrived = false;
                yield return WalkToWorldPoint(behindSpot, stepLabel, ok => arrived = ok, stopDist: 0.75f,
                    forceSneak: true, interactionTarget: parent);
                if (arrived && parent.IsPickpocketWindowActive)
                {
                    // Keep Shift held while standing behind the NPC.
                    _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                    _agent.TryInteractWith(parent);
                    yield return new WaitForSeconds(ActionPause);
                }
            }
            onDone?.Invoke(_bridge.HasItem(expectedLoot));
        }

        private IEnumerator WalkToMovingAliceAndBribe(Action<bool> onDone)
        {
            var alice = FindFirstObjectByType<L3_AliceBribeInteractable>();
            if (alice == null)
            {
                onDone?.Invoke(false);
                yield break;
            }

            float deadline = Time.time + 24f;
            while (Time.time < deadline && !_bridge.GetFlag(L3_Constants.FlagAliceBribed))
            {
                if (!_bridge.HasItem(L3_ItemId.Cake) || !alice.isActiveAndEnabled) break;
                Vector2 target = alice.transform.position;
                bool arrived = false;
                yield return WalkToWorldPoint(target, "在二楼走廊寻找 Alice 并用蛋糕收买...", ok => arrived = ok, stopDist: 2.25f, ignoreAliceDanger: true, interactionTarget: alice);
                if (_agent.TryInteractWith(alice))
                {
                    yield return new WaitForSeconds(ActionPause);
                    break;
                }
                yield return new WaitForSeconds(0.2f);
            }
            onDone?.Invoke(_bridge.GetFlag(L3_Constants.FlagAliceBribed));
        }

        private IEnumerator ApproachFrontDoor(GameObject downRoot)
        {
            if (downRoot == null) yield break;
            Vector2 approach = (Vector2)downRoot.transform.position + new Vector2(38.5f, 12.5f);
            yield return WalkToWorldPoint(approach, "静步沿玄关左侧靠近正门...", _ => { }, forceSneak: true);
        }

        private IEnumerator WaitForFoyerSafeFromParents(GameObject downRoot)
        {
            if (downRoot == null) yield break;
            Vector2 ds = downRoot.transform.position;
            L3_PickpocketWindowScheduler mom = FindParentByRole(L3_ParentRole.Mom);
            L3_PickpocketWindowScheduler dad = FindParentByRole(L3_ParentRole.Dad);

            float waitDeadline = Time.time + 14f;
            while (Time.time < waitDeadline)
            {
                bool momClear = true;
                if (mom != null && mom.enabled)
                {
                    Vector2 mLocal = (Vector2)mom.transform.position - ds;
                    bool momInWin = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(mom);
                    momClear = momInWin || mLocal.x < 34.5f || mLocal.y < 9.5f;
                }

                bool dadClear = true;
                if (dad != null && dad.enabled)
                {
                    Vector2 dLocal = (Vector2)dad.transform.position - ds;
                    bool dadInWin = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(dad);
                    dadClear = dadInWin || dLocal.x > 47.8f || dLocal.y < 11.0f;
                }

                if (momClear && dadClear) yield break;

                _currentStep = "潜行观察玄关，等待 Mom/Dad 离开正门区域...";
                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private IEnumerator WaitForFreshCookingWindow()
        {
            var mom = FindParentByRole(L3_ParentRole.Mom);
            float deadline = Time.time + 50f;
            float requiredSeconds = _bridge.GetConfig().momCookingWindowSeconds - 0.5f;
            while (mom != null && mom.isActiveAndEnabled && Time.time < deadline)
            {
                if (mom.IsPickpocketWindowActive && ParentTimerField != null &&
                    (float)ParentTimerField.GetValue(mom) >= requiredSeconds) yield break;

                _currentStep = "在厨房门外静候 Mom 刚开始背身做饭...";
                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                yield return new WaitForSeconds(0.2f);
            }
        }

        private IEnumerator WaitForKitchenSafeFromMom(GameObject downRoot)
        {
            if (downRoot == null) yield break;
            Vector2 ds = downRoot.transform.position;
            L3_PickpocketWindowScheduler mom = FindParentByRole(L3_ParentRole.Mom);
            if (mom == null || !mom.enabled) yield break;

            float waitDeadline = Time.time + 22f;
            while (Time.time < waitDeadline)
            {
                Vector2 mLocal = (Vector2)mom.transform.position - ds;
                bool momFarFromKitchen = mLocal.x >= 37.5f || mLocal.y >= 10.0f || mLocal.y <= -1.5f;
                bool inWindow = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(mom);
                float rem = ParentTimerField != null ? (float)ParentTimerField.GetValue(mom) : 0f;

                if (momFarFromKitchen || (inWindow && rem >= 8.0f))
                {
                    yield break;
                }

                _currentStep = "潜行观察厨房，等待 Mom 远离厨房或进入安全做饭窗口...";
                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private IEnumerator WaitForKitchenExitSafeFromMom(GameObject downRoot)
        {
            if (downRoot == null) yield break;
            Vector2 ds = downRoot.transform.position;
            L3_PickpocketWindowScheduler mom = FindParentByRole(L3_ParentRole.Mom);
            if (mom == null || !mom.enabled) yield break;

            float waitDeadline = Time.time + 20f;
            while (Time.time < waitDeadline)
            {
                Vector2 mLocal = (Vector2)mom.transform.position - ds;
                bool momAtDoorway = mLocal.x >= 31.5f && mLocal.x <= 38.5f && mLocal.y >= -1.5f && mLocal.y <= 7.0f;
                bool inWindow = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(mom);
                float rem = ParentTimerField != null ? (float)ParentTimerField.GetValue(mom) : 0f;

                if (!momAtDoorway || (inWindow && rem >= 3.5f))
                {
                    yield break;
                }

                _currentStep = "在厨房内隐蔽等待 Mom 离开门口后再静步溜出...";
                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: 0f);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private static L3_PickpocketWindowScheduler FindParentByRole(L3_ParentRole role)
        {
            foreach (var p in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None))
            {
                if (p == null) continue;
                if (ParentRoleField != null && (L3_ParentRole)ParentRoleField.GetValue(p) == role)
                    return p;
            }
            return null;
        }

        private static GameObject FindUpstairsRoot()
        {
            foreach (string candidate in new[] { "1F", "GF" })
            {
                var go = GameObject.Find(candidate);
                if (go != null && go.transform.Find("PlayerRoom") != null) return go;
            }
            return GameObject.Find("1F") ?? GameObject.Find("GF");
        }

        private static GameObject FindDownstairsRoot()
        {
            foreach (string candidate in new[] { "GF", "1F" })
            {
                var go = GameObject.Find(candidate);
                if (go != null && (go.transform.Find("Kitchen") != null || go.transform.Find("Garage") != null)) return go;
            }
            return GameObject.Find("GF") ?? GameObject.Find("1F");
        }

        private static void ResetHudModalFlags(L3_WhiteboxHUD hud)
        {
            if (hud == null) return;
            var t = typeof(L3_WhiteboxHUD);
            t.GetField("_hasEnding", PrivateInst)?.SetValue(hud, false);
            t.GetField("_hasFailed", PrivateInst)?.SetValue(hud, false);
            t.GetField("_isPaused", PrivateInst)?.SetValue(hud, false);
        }

        private IEnumerator WalkZStairs(bool goingDown)
        {
            GameObject zStairs = GameObject.Find("ZStairs");
            if (zStairs == null) yield break;
            L3_FloorId destination = goingDown ? L3_FloorId.Downstairs : L3_FloorId.Upstairs;
            if (L3_FloorController.CurrentFloor == destination) yield break;

            string upTag = FindUpstairsRoot()?.name ?? "1F";
            string downTag = FindDownstairsRoot()?.name ?? "GF";
            string[] downNames = { $"Trigger_{upTag}_door", $"Trigger_{upTag}", $"Landing_{upTag}", "Landing_Mid", $"Landing_{downTag}", $"Trigger_{downTag}", $"Trigger_{downTag}_door" };
            string[] upNames = { $"Trigger_{downTag}_door", $"Trigger_{downTag}", $"Landing_{downTag}", "Landing_Mid", $"Landing_{upTag}", $"Trigger_{upTag}", $"Trigger_{upTag}_door" };
            string[] seq = goingDown ? downNames : upNames;

            Vector2 entry = GetChildCenter(zStairs.transform.Find(seq[0]));
            bool reachedEntry = false;
            yield return WalkToWorldPoint(entry, goingDown ? "走往二楼楼梯口准备下楼..." : "静步走往一楼楼梯口准备上楼...",
                ok => reachedEntry = ok, forceSneak: !goingDown, stopDist: 0.85f);
            if (!reachedEntry)
            {
                Record(false, "到达实体楼梯入口", $"玩家位于 {_agent.transform.position}，楼梯入口 {entry}");
                yield break;
            }

            _currentStep = goingDown ? "走下 Z 形实体楼梯前往一楼..." : "走上 Z 形实体楼梯返回二楼...";
            for (int i = 1; i < seq.Length; i++)
            {
                Transform node = zStairs.transform.Find(seq[i]);
                if (node == null) continue;
                // Hold Shift quietly on the lower half when descending so Mom's 7u hearing never hears us arrive on 1F
                bool quietStep = !goingDown || i >= 3;
                if (quietStep) { _sneakingActive = true; _sneakHoldUntil = Time.time + 3.0f; }
                yield return WalkStraightStepwise(GetChildCenter(node), 4.5f, sneak: quietStep);
            }

            Vector2 exitStep = GetChildCenter(zStairs.transform.Find(seq[seq.Length - 1])) + new Vector2(2.2f, 0f);
            yield return WalkStraightStepwise(exitStep, 2.5f, sneak: goingDown);
            _agent.SetBotDriveState(true, moving: false, sneaking: goingDown, moveDirX: 0f);
            yield return new WaitForSeconds(ActionPause);
            if (L3_FloorController.CurrentFloor != destination)
                Record(false, "通过实体楼梯切换楼层", $"预期 {destination}，实际 {L3_FloorController.CurrentFloor}");
        }

        private static Vector2 GetChildCenter(Transform tf)
        {
            if (tf == null) return Vector2.zero;
            var col = tf.GetComponent<Collider2D>();
            return col != null ? (Vector2)col.bounds.center : (Vector2)tf.position;
        }

        private IEnumerator WalkStraightStepwise(Vector2 target, float timeoutSec, bool sneak)
        {
            float deadline = Time.time + timeoutSec;
            float spd = sneak ? EffectiveSneakSpeed : EffectiveWalkSpeed;
            while (Time.time < deadline && Vector2.Distance(_agent.transform.position, target) > 0.25f)
            {
                if (_body != null) _body.linearVelocity = Vector2.zero;
                Vector2 pos = _agent.transform.position;
                Vector2 dir = (target - pos).normalized;
                float step = Mathf.Min(spd * Time.deltaTime, Vector2.Distance(pos, target));
                Vector2 next = pos + dir * step;
                _agent.transform.position = new Vector3(next.x, next.y, _agent.transform.position.z);
                _agent.SetBotDriveState(true, moving: true, sneaking: sneak, moveDirX: dir.x);
                yield return null;
            }
        }

        private IEnumerator WalkAndInteractByName(string objectName, string stepLabel, float customStopDist = 1.55f, bool forceSneak = false)
        {
            GameObject targetObj = GameObject.Find(objectName);
            if (targetObj == null)
            {
                Record(false, stepLabel, $"场景中未找到物体 {objectName}");
                yield break;
            }

            var target = targetObj.GetComponent<IL3_Interactable>() as MonoBehaviour;
            if (target == null)
            {
                Record(false, stepLabel, $"{objectName} 缺少交互组件");
                yield break;
            }
            Vector2 goal = target.transform.position;
            bool arrived = false;
            yield return WalkToWorldPoint(goal, stepLabel, ok => arrived = ok, stopDist: customStopDist,
                forceSneak: forceSneak, interactionTarget: target);
            _agent.SetBotDriveState(true, moving: false, sneaking: _sneakingActive, moveDirX: 0f);

            if (!arrived || !_agent.TryInteractWith(target))
            {
                Record(false, stepLabel, $"玩家无法在有效范围内与 {objectName} 交互");
                yield break;
            }
            yield return new WaitForSeconds(ActionPause);
        }

        private IEnumerator WalkToWorldPoint(Vector2 goal, string stepLabel, Action<bool> onDone, float stopDist = 0.7f,
            bool forceSneak = false, bool ignoreAliceDanger = false, MonoBehaviour interactionTarget = null)
        {
            _currentStep = stepLabel;
            bool Reached(Vector2 pos)
            {
                if (interactionTarget == null) return Vector2.Distance(pos, goal) <= stopDist;
                if (interactionTarget is L3_PickpocketWindowScheduler parent &&
                    !parent.IsBehindInReach(pos, _bridge.GetConfig())) return false;
                return _agent.CanReachInteractableFrom(interactionTarget, pos);
            }
            bool accepting(Vector2 pos) => interactionTarget != null
                ? Vector2.Distance(pos, goal) <= stopDist + 1.4f && Reached(pos)
                : Reached(pos);

            Vector2 start = _agent.transform.position;
            if (Reached(start))
            {
                onDone?.Invoke(true);
                yield break;
            }

            List<Vector2> path = SmoothPath(FindPathAStar(start, goal, accepting, ignoreAliceDanger));
            if (path == null || path.Count == 0)
            {
                Debug.LogWarning($"[L3_AutoPlaytest][DIAG] A* path NULL for '{stepLabel}': start={start}, goal={goal}, stopDist={stopDist}, blockedAtStart={DescribeBlockers(start)}, blockedAtGoal={DescribeBlockers(goal)}");
                onDone?.Invoke(false);
                yield break;
            }

            float overallDeadline = Time.time + 60.0f;
            for (int i = path.Count > 1 ? 1 : 0; i < path.Count; i++)
            {
                Vector2 wp = path[i];
                float segDeadline = Time.time + 12.0f;
                float waypointTolerance = i == path.Count - 1 ? 0.015f : 0.22f;
                while (Vector2.Distance(_agent.transform.position, wp) > waypointTolerance)
                {
                    if (_body != null) _body.linearVelocity = Vector2.zero;
                    if (Time.time > segDeadline || Time.time > overallDeadline)
                    {
                        Debug.LogWarning($"[L3_AutoPlaytest][DIAG] Timeout for '{stepLabel}': cur={_agent.transform.position}, wp={wp}, goal={goal}, dist={Vector2.Distance(_agent.transform.position, goal):F2}, blockers={DescribeBlockers(wp)}");
                        _agent.SetBotDriveState(true, moving: false, sneaking: false, moveDirX: 0f);
                        onDone?.Invoke(false);
                        yield break;
                    }

                    Vector2 cur = _agent.transform.position;
                    bool shouldSneak = UpdateSmoothHumanSneak(cur, forceSneak);
                    float spd = shouldSneak ? EffectiveSneakSpeed : EffectiveWalkSpeed;

                    Vector2 delta = wp - cur;
                    float dist = delta.magnitude;
                    Vector2 dir = delta / Mathf.Max(0.0001f, dist);
                    float step = Mathf.Min(spd * Time.deltaTime, dist);
                    Vector2 next = cur + dir * step;

                    // Only open doors directly along our immediate path (never waste lockpicks on side rooms!)
                    OpenPathDoorsAhead(cur, next, wp);

                    if (IsInActiveDangerCone(next, ignoreAliceDanger))
                    {
                        segDeadline = Time.time + 12.0f;
                        _sneakingActive = true;
                        _sneakHoldUntil = Time.time + 1.8f;
                        if (!IsInActiveDangerCone(cur, ignoreAliceDanger))
                        {
                            float waitUntil = Mathf.Min(overallDeadline, Time.time + 1.8f);
                            _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: dir.x);
                            while (Time.time < waitUntil && IsInActiveDangerCone(next, ignoreAliceDanger) && !IsInActiveDangerCone(_agent.transform.position, ignoreAliceDanger))
                            {
                                yield return null;
                            }
                            if (IsInActiveDangerCone(_agent.transform.position, ignoreAliceDanger)) continue;
                            if (IsInActiveDangerCone(next, ignoreAliceDanger))
                            {
                                var detour = SmoothPath(FindPathAStar(cur, goal, accepting, ignoreAliceDanger));
                                if (detour != null && detour.Count > 1)
                                {
                                    path = detour;
                                    i = 0;
                                    break;
                                }
                                yield return null;
                                continue;
                            }
                        }
                        else
                        {
                            Vector2 escapeDir = ComputeBestEscapeDirection(cur, -dir, step, ignoreAliceDanger);
                            Vector2 escapePos = cur + escapeDir * step;
                            if (escapeDir.sqrMagnitude > 0.01f && !IsPositionBlocked(escapePos))
                            {
                                _agent.transform.position = new Vector3(escapePos.x, escapePos.y, _agent.transform.position.z);
                                _agent.SetBotDriveState(true, moving: true, sneaking: true, moveDirX: escapeDir.x);
                                if (!IsInActiveDangerCone(escapePos, ignoreAliceDanger))
                                {
                                    var replan = SmoothPath(FindPathAStar(escapePos, goal, accepting, ignoreAliceDanger));
                                    if (replan != null && replan.Count > 1)
                                    {
                                        path = replan;
                                        i = 0;
                                        yield return null;
                                        break;
                                    }
                                }
                            }
                            else
                            {
                                _agent.SetBotDriveState(true, moving: false, sneaking: true, moveDirX: dir.x);
                            }
                            yield return null;
                            continue;
                        }
                    }

                    if (IsPositionBlocked(next))
                    {
                        OpenPathDoorsAhead(cur, next, wp);
                        yield return null;
                        if (IsPositionBlocked(next))
                        {
                            // Replan with raw (unsmoothed) A* so we never re-graze the same corner
                            path = FindPathAStar(cur, goal, accepting, ignoreAliceDanger);
                            if (path == null || path.Count == 0)
                            {
                                Debug.LogWarning($"[L3_AutoPlaytest][DIAG] Replan NULL for '{stepLabel}': cur={cur}, next={next}, goal={goal}, blockersAtNext={DescribeBlockers(next)}");
                                _agent.SetBotDriveState(true, moving: false, sneaking: false, moveDirX: 0f);
                                onDone?.Invoke(false);
                                yield break;
                            }
                            // If cur itself is grazing a corner, gently step onto the nearest unblocked grid center
                            if (path.Count > 1 && !IsPositionBlocked(path[1]))
                            {
                                _agent.transform.position = new Vector3(path[1].x, path[1].y, _agent.transform.position.z);
                                i = path.Count > 2 ? 1 : 0;
                            }
                            else
                            {
                                i = path.Count > 1 ? 0 : -1;
                            }
                            break;
                        }
                    }

                    _agent.transform.position = new Vector3(next.x, next.y, _agent.transform.position.z);
                    _agent.SetBotDriveState(true, moving: true, sneaking: shouldSneak, moveDirX: dir.x);

                    if (Reached(next))
                    {
                        Physics2D.SyncTransforms();
                        _agent.SetBotDriveState(true, moving: false, sneaking: shouldSneak, moveDirX: dir.x);
                        if (Reached(_agent.transform.position))
                        {
                            onDone?.Invoke(true);
                            yield break;
                        }
                    }
                    yield return null;
                }
            }

            _agent.SetBotDriveState(true, moving: false, sneaking: false, moveDirX: 0f);
            Physics2D.SyncTransforms();
            onDone?.Invoke(Reached(_agent.transform.position));
        }

        private List<Vector2> SmoothPath(List<Vector2> raw)
        {
            if (raw == null || raw.Count <= 2) return raw;
            var smoothed = new List<Vector2> { raw[0] };
            int anchor = 0;
            while (anchor < raw.Count - 1)
            {
                int farthest = anchor + 1;
                for (int probe = Mathf.Min(raw.Count - 1, anchor + 8); probe > anchor + 1; probe--)
                {
                    if (IsSegmentWalkable(raw[anchor], raw[probe]))
                    {
                        farthest = probe;
                        break;
                    }
                }
                smoothed.Add(raw[farthest]);
                anchor = farthest;
            }
            return smoothed;
        }

        private bool IsSegmentWalkable(Vector2 a, Vector2 b)
        {
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Max(2, Mathf.CeilToInt(dist / 0.14f));
            Vector2 paddedSize = playerCheckSize * 1.25f;
            for (int s = 1; s < steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                if (IsPositionBlocked(p, ignoreClosedUnlockableDoors: true, customCheckSize: paddedSize)) return false;
            }
            return true;
        }

        private Vector2 ComputeBestEscapeDirection(Vector2 cur, Vector2 fallbackDir, float step, bool ignoreAliceDanger)
        {
            Vector2? nearestThreat = null;
            float bestThreatDist = float.MaxValue;

            if (_cachedParents != null)
            {
                for (int i = 0; i < _cachedParents.Length; i++)
                {
                    var p = _cachedParents[i];
                    if (p == null || !p.enabled) continue;
                    bool inWin = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(p);
                    float rem = ParentTimerField != null ? (float)ParentTimerField.GetValue(p) : 0f;
                    if (inWin && rem >= 3.0f) continue;
                    float d = Vector2.Distance(cur, p.transform.position);
                    if (d < bestThreatDist) { bestThreatDist = d; nearestThreat = p.transform.position; }
                }
            }

            if (!ignoreAliceDanger && _bridge != null && !_bridge.GetFlag(L3_Constants.FlagAliceBribed) && !_bridge.IsImmuneToAliceAndDoge())
            {
                if (_cachedAlice != null && _cachedAlice.enabled)
                {
                    float d = Vector2.Distance(cur, _cachedAlice.transform.position);
                    if (d < bestThreatDist) { bestThreatDist = d; nearestThreat = _cachedAlice.transform.position; }
                }
            }

            if (_cachedCameras != null)
            {
                for (int i = 0; i < _cachedCameras.Length; i++)
                {
                    var cam = _cachedCameras[i];
                    if (cam == null || !cam.enabled || cam.IsBlinded) continue;
                    float d = Vector2.Distance(cur, cam.transform.position);
                    if (d < bestThreatDist) { bestThreatDist = d; nearestThreat = cam.transform.position; }
                }
            }

            Vector2[] candidates =
            {
                new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
                new Vector2(0.707f, 0.707f), new Vector2(-0.707f, 0.707f), new Vector2(0.707f, -0.707f), new Vector2(-0.707f, -0.707f)
            };

            Vector2 bestDir = Vector2.zero;
            float bestScore = float.MinValue;
            float probeStep = Mathf.Max(step, 0.25f);
            for (int c = 0; c < candidates.Length; c++)
            {
                Vector2 dir = candidates[c];
                Vector2 probe = cur + dir * probeStep;
                if (IsPositionBlocked(probe)) continue;

                float score = IsInActiveDangerCone(probe, ignoreAliceDanger) ? 0f : 100f;
                score += nearestThreat.HasValue ? Vector2.Distance(probe, nearestThreat.Value) * 10f : Vector2.Dot(dir, fallbackDir);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = dir;
                }
            }
            return bestDir;
        }

        private bool UpdateSmoothHumanSneak(Vector2 pos, bool forceSneak)
        {
            if (forceSneak)
            {
                _sneakingActive = true;
                _sneakHoldUntil = Time.time + 2.5f;
                return true;
            }

            // Never sneak on 2F (Alice has no hearing, parents are on 1F)
            if (L3_FloorController.Instance != null && L3_FloorController.CurrentFloor == L3_FloorId.Upstairs)
            {
                _sneakingActive = false;
                return false;
            }

            // Hysteresis prevents Shift toggling: enter sneak early, stay sneaking until clearly safe + min hold
            float parentRadius = _sneakingActive ? 11.0f : 8.5f;
            float dogeRadius = _sneakingActive ? 8.0f : 6.0f;
            bool dangerClose = false;

            if (_cachedParents != null)
            {
                for (int i = 0; i < _cachedParents.Length; i++)
                {
                    var p = _cachedParents[i];
                    if (p != null && p.enabled && Vector2.Distance(pos, p.transform.position) <= parentRadius)
                    {
                        dangerClose = true;
                        break;
                    }
                }
            }
            if (!dangerClose)
            {
                if (_cachedDoge != null && _cachedDoge.enabled && !_bridge.GetFlag(L3_Constants.FlagDogeBribed) && !_bridge.IsImmuneToAliceAndDoge()
                    && Vector2.Distance(pos, _cachedDoge.transform.position) <= dogeRadius)
                {
                    dangerClose = true;
                }
            }

            if (dangerClose)
            {
                _sneakingActive = true;
                _sneakHoldUntil = Time.time + 1.8f;
            }
            else if (_sneakingActive && Time.time >= _sneakHoldUntil)
            {
                _sneakingActive = false;
            }
            return _sneakingActive;
        }

        private bool IsInActiveDangerCone(Vector2 worldPos, bool ignoreAliceDanger = false)
        {
            if (_cachedCameras != null)
            {
                for (int i = 0; i < _cachedCameras.Length; i++)
                {
                    var cam = _cachedCameras[i];
                    if (cam == null || !cam.enabled || cam.IsBlinded) continue;
                    Vector2 origin = cam.transform.position;
                    Vector2 toPt = worldPos - origin;
                    float range = CamRangeField != null ? (float)CamRangeField.GetValue(cam) : 8f;
                    float dist = toPt.magnitude;
                    if (dist > range + 0.4f || dist < 0.1f) continue;

                    float angleDeg = CamCurrentAngleField != null ? (float)CamCurrentAngleField.GetValue(cam) : -90f;
                    float halfDeg = CamHalfAngleField != null ? (float)CamHalfAngleField.GetValue(cam) : 22f;
                    Vector2 fwd = new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad));
                    if (Vector2.Angle(fwd, toPt.normalized) <= halfDeg + 6f && HasLineOfSight(origin, worldPos, cam.gameObject))
                        return true;
                }
            }

            if (_cachedParents != null)
            {
                for (int i = 0; i < _cachedParents.Length; i++)
                {
                    var parent = _cachedParents[i];
                    if (parent == null || !parent.enabled) continue;
                    bool inWindow = ParentInWindowField != null && (bool)ParentInWindowField.GetValue(parent);
                    float rem = ParentTimerField != null ? (float)ParentTimerField.GetValue(parent) : 0f;

                    Vector2 origin = parent.transform.position;
                    Vector2 toPt = worldPos - origin;
                    float dist = toPt.magnitude;

                    if (inWindow)
                    {
                        if (rem < 2.5f && dist <= 3.6f && HasLineOfSight(origin, worldPos, parent.gameObject))
                            return true;
                        continue;
                    }

                    float range = ParentRangeField != null ? (float)ParentRangeField.GetValue(parent) : 4.0f;
                    if (dist > range + 1.2f || dist < 0.05f) continue;

                    if (dist <= 2.4f && HasLineOfSight(origin, worldPos, parent.gameObject))
                        return true;

                    float halfDeg = ParentHalfAngleField != null ? (float)ParentHalfAngleField.GetValue(parent) : 45f;
                    if (Vector2.Angle(parent.FacingDirection, toPt.normalized) <= halfDeg + 18f && HasLineOfSight(origin, worldPos, parent.gameObject))
                        return true;
                }
            }

            if (!ignoreAliceDanger && _bridge != null && !_bridge.GetFlag(L3_Constants.FlagAliceBribed) && !_bridge.IsImmuneToAliceAndDoge())
            {
                if (_cachedAlice != null && _cachedAlice.enabled)
                {
                    Vector2 origin = _cachedAlice.transform.position;
                    Vector2 toPt = worldPos - origin;
                    var cfg = _bridge.GetConfig();
                    float dist = toPt.magnitude;
                    if (dist <= cfg.aliceVisionRange + 0.8f && dist > 0.05f)
                    {
                        if (dist <= 2.2f && HasLineOfSight(origin, worldPos, _cachedAlice.gameObject))
                            return true;
                        Vector2 facing = AliceFacingField != null ? (Vector2)AliceFacingField.GetValue(_cachedAlice) : Vector2.down;
                        if (Vector2.Angle(facing, toPt.normalized) <= cfg.aliceVisionAngle * 0.5f + 12f && HasLineOfSight(origin, worldPos, _cachedAlice.gameObject))
                            return true;
                    }
                }
            }

            return false;
        }

        private bool HasLineOfSight(Vector2 from, Vector2 to, GameObject ignoreObj)
        {
            Vector2 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;
            var filter = new ContactFilter2D { useTriggers = false };
            var hits = new RaycastHit2D[6];
            int count = Physics2D.Raycast(from, delta / dist, filter, hits, dist);
            for (int i = 0; i < count; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.gameObject == ignoreObj || col.transform.IsChildOf(_agent.transform) || col.gameObject == _agent.gameObject)
                    continue;
                return false;
            }
            return true;
        }

        private void OpenPathDoorsAhead(Vector2 cur, Vector2 next, Vector2 wp)
        {
            Vector2 moveVec = wp - cur;
            float moveLen = Mathf.Clamp(moveVec.magnitude, 0.6f, 2.2f);
            if (moveVec.sqrMagnitude > 0.0004f)
            {
                var hits = Physics2D.CircleCastAll(cur, 0.55f, moveVec.normalized, moveLen);
                for (int i = 0; i < hits.Length; i++)
                {
                    if (TryOpenDoorCollider(hits[i].collider, allowLockpick: true)) return;
                }
            }

            // Also open any closed door directly overlapping our immediate next step box
            var boxHits = Physics2D.OverlapBoxAll(next, playerCheckSize * 1.45f, 0f);
            for (int i = 0; i < boxHits.Length; i++)
            {
                if (TryOpenDoorCollider(boxHits[i], allowLockpick: true)) return;
            }

            // Free (unlocked, non-lockpick) doors within human E-interact range (2.2u) can always be opened safely
            var nearby = Physics2D.OverlapCircleAll(cur, 2.2f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (TryOpenDoorCollider(nearby[i], allowLockpick: false)) return;
            }
        }

        private bool TryOpenDoorCollider(Collider2D h, bool allowLockpick)
        {
            if (h == null || !h.enabled) return false;
            var adapter = h.GetComponentInParent<L3_DoorAdapter>();
            if (adapter == null) return false;
            var dc = adapter.GetComponent<DoorController>();
            if (dc == null || dc.isOpen || dc.isLocked) return false;
            if (dc.needsLockpick && !allowLockpick) return false;
            if (dc.needsLockpick && !_bridge.HasItem(L3_ItemId.BasicLockpick) && !_bridge.CanUseFreeBasicLockTrait()) return false;

            return _agent.TryInteractWith(adapter);
        }

        private string DescribeBlockers(Vector2 pos)
        {
            Collider2D[] hits = Physics2D.OverlapBoxAll(pos, playerCheckSize, 0f);
            var names = new List<string>();
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h == null || !h.enabled || h.isTrigger) continue;
                if (h.transform == _agent.transform || h.transform.IsChildOf(_agent.transform)) continue;
                names.Add(h.gameObject.name);
            }
            return names.Count == 0 ? "none" : string.Join(",", names);
        }

        private bool IsPositionBlocked(Vector2 pos, bool ignoreClosedUnlockableDoors = false, Vector2? customCheckSize = null)
        {
            Collider2D[] hits = Physics2D.OverlapBoxAll(pos, customCheckSize ?? playerCheckSize, 0f);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null || !hit.enabled || hit.isTrigger) continue;
                if (hit.transform == _agent.transform || hit.transform.IsChildOf(_agent.transform)) continue;
                if (ignoreClosedUnlockableDoors)
                {
                    var dc = hit.GetComponentInParent<DoorController>();
                    if (dc != null && !dc.isLocked && hit.GetComponentInParent<L3_DoorAdapter>() != null)
                        continue;
                }
                return true;
            }
            return false;
        }

        private List<Vector2> FindPathAStar(Vector2 start, Vector2 goal, Func<Vector2, bool> accepting, bool ignoreAliceDanger = false)
        {
            float cs = pathCellSize;
            Vector2Int ToCell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cs), Mathf.RoundToInt(p.y / cs));
            Vector2 ToWorld(Vector2Int c) => new Vector2(c.x * cs, c.y * cs);

            Vector2Int startCell = ToCell(start);
            Vector2Int goalCell = ToCell(goal);

            int minX = Mathf.Min(startCell.x, goalCell.x) - 24;
            int maxX = Mathf.Max(startCell.x, goalCell.x) + 24;
            int minY = Mathf.Min(startCell.y, goalCell.y) - 24;
            int maxY = Mathf.Max(startCell.y, goalCell.y) + 24;

            var open = new List<Vector2Int> { startCell };
            var openSet = new HashSet<Vector2Int> { startCell };
            var closed = new HashSet<Vector2Int>();
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float> { [startCell] = 0f };
            var fScore = new Dictionary<Vector2Int, float> { [startCell] = Vector2Int.Distance(startCell, goalCell) };

            Vector2Int[] dirs =
            {
                new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
                new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
            };

            int iterations = 0;
            const int maxIterations = 15000;
            while (open.Count > 0 && iterations++ < maxIterations)
            {
                int bestIdx = 0;
                float bestF = fScore[open[0]];
                for (int i = 1; i < open.Count; i++)
                {
                    float f = fScore[open[i]];
                    if (f < bestF) { bestF = f; bestIdx = i; }
                }

                Vector2Int cur = open[bestIdx];
                open.RemoveAt(bestIdx);
                openSet.Remove(cur);
                closed.Add(cur);

                Vector2 curWorld = ToWorld(cur);
                if (accepting(curWorld))
                {
                    return ReconstructPath(cameFrom, cur, ToWorld);
                }

                for (int d = 0; d < dirs.Length; d++)
                {
                    Vector2Int nb = cur + dirs[d];
                    if (nb.x < minX || nb.x > maxX || nb.y < minY || nb.y > maxY) continue;
                    if (closed.Contains(nb)) continue;

                    Vector2 nbWorld = ToWorld(nb);
                    if (IsPositionBlocked(nbWorld, ignoreClosedUnlockableDoors: true))
                    {
                        closed.Add(nb);
                        continue;
                    }

                    if (dirs[d].x != 0 && dirs[d].y != 0)
                    {
                        if (IsPositionBlocked(ToWorld(new Vector2Int(cur.x + dirs[d].x, cur.y)), true)
                            || IsPositionBlocked(ToWorld(new Vector2Int(cur.x, cur.y + dirs[d].y)), true))
                            continue;
                    }

                    float dangerPenalty = IsInActiveDangerCone(nbWorld, ignoreAliceDanger) ? 45f : 0f;
                    float stepCost = ((dirs[d].x != 0 && dirs[d].y != 0) ? 1.414f : 1f) + dangerPenalty;
                    float tentativeG = gScore[cur] + stepCost;
                    if (!gScore.TryGetValue(nb, out float oldG) || tentativeG < oldG)
                    {
                        cameFrom[nb] = cur;
                        gScore[nb] = tentativeG;
                        fScore[nb] = tentativeG + Vector2Int.Distance(nb, goalCell);
                        if (!openSet.Contains(nb))
                        {
                            open.Add(nb);
                            openSet.Add(nb);
                        }
                    }
                }
            }

            return null;
        }

        private static List<Vector2> ReconstructPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int current, Func<Vector2Int, Vector2> toWorld)
        {
            var path = new List<Vector2> { toWorld(current) };
            while (cameFrom.TryGetValue(current, out Vector2Int prev))
            {
                current = prev;
                path.Add(toWorld(current));
            }
            path.Reverse();
            return path;
        }

        private static void ResetCaptureGrace(L3_CoreBridge bridge)
        {
            typeof(L3_CoreBridge).GetField("_captureGraceUntil", PrivateInst)?.SetValue(bridge, -10f);
        }

        private void WriteReportFile()
        {
            try
            {
                string logDir = Path.Combine(Application.dataPath, "..", "Logs");
                if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                string reportPath = Path.Combine(logDir, "L3_AutoPlaytest_Report.txt");
                File.WriteAllLines(reportPath, _reportLines, Encoding.UTF8);
                Debug.Log($"[L3_AutoPlaytest] Report written to {reportPath}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[L3_AutoPlaytest] Failed writing report file: {ex.Message}");
            }
        }

        private void OnGUI()
        {
            if (!_isRunning && _passCount == 0 && _failCount == 0) return;

            GUI.depth = -60;
            GameUIFont.Apply();

            float w = 520f;
            float h = 84f;
            Rect box = new Rect(Screen.width - w - 16f, 82f, w, h);
            GUI.Box(box, "");
            GUILayout.BeginArea(new Rect(box.x + 12f, box.y + 8f, w - 24f, h - 16f));
            GUILayout.Label($"<b>{_currentRouteTitle}</b>");
            GUILayout.Label($"当前操作：{_currentStep}");
            GUILayout.Label($"已通关：{_clearedRoutesCount}/7 | 校验 PASS: {_passCount} | FAIL: {_failCount} | 被抓: {_capturesDuringRun}");
            GUILayout.EndArea();

            if (!string.IsNullOrEmpty(_bannerMessage))
            {
                float bw = 560f;
                float bh = 70f;
                Rect banner = new Rect((Screen.width - bw) * 0.5f, (Screen.height - bh) * 0.35f, bw, bh);
                GUI.Box(banner, "");
                GUILayout.BeginArea(new Rect(banner.x + 16f, banner.y + 14f, bw - 32f, bh - 24f));
                GUILayout.Label($"<size=20><b>{_bannerMessage}</b></size>");
                GUILayout.Label("即将自动重置关卡，开始下一条通关路线...");
                GUILayout.EndArea();
            }
        }
    }
}
