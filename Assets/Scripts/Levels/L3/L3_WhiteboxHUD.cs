// SWE 305 House Arrest - Level 3
// [L3 Whitebox Test Harness]
// Displays L3 HUD (objective, party timer, chances, character switcher, inventory, flags, prompts, toasts).
// Replace with gameplay-ui branch HUD once integrated.

using System.Collections.Generic;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.L3
{
    public class L3_WhiteboxHUD : MonoBehaviour
    {
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private L3_LevelController levelController;
        [SerializeField] private L3_PlayerAgent playerAgent;
        [SerializeField] private L3_WhiteboxPlayer player;

        private readonly List<string> _recentToasts = new();
        private const int MaxToasts = 4;
        private const float AlertFlashDuration = 0.85f;
        private bool _isPaused;
        private bool _hasEnding;
        private bool _hasFailed;
        private bool _wasSearchUIOpen;
        private bool _hasSharedSearchHud;
        private L3_ExitId _clearedExit;
        private L3_EndingType _clearedEnding;
        private string _failReason = "";
        private float _alertFlashRemaining;
        private Texture2D _vignetteTex;
        private Texture2D _flatDimTex;

        public void Configure(L3_CoreBridge bridge, L3_LevelController controller, L3_WhiteboxPlayer wp)
        {
            coreBridge = bridge;
            levelController = controller;
            player = wp;
        }

        public void ConfigureForAgent(L3_CoreBridge bridge, L3_LevelController controller, L3_PlayerAgent agent)
        {
            coreBridge = bridge;
            levelController = controller;
            playerAgent = agent;
        }

        private void Awake()
        {
            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (levelController == null) levelController = FindFirstObjectByType<L3_LevelController>();
            if (playerAgent == null) playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (player == null) player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            _hasSharedSearchHud = FindFirstObjectByType<SearchHud>() != null;
            BuildOverlayTextures();
        }

        private void OnDestroy()
        {
            if (_vignetteTex != null) Destroy(_vignetteTex);
            if (_flatDimTex != null) Destroy(_flatDimTex);
        }

        private void BuildOverlayTextures()
        {
            const int size = 128;
            _vignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.SmoothStep(0.55f, 1.38f, dist);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, edge);
                }
            }
            _vignetteTex.SetPixels(pixels);
            _vignetteTex.Apply();

            _flatDimTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color[] dim = { Color.white, Color.white, Color.white, Color.white };
            _flatDimTex.SetPixels(dim);
            _flatDimTex.Apply();
        }

        private void OnEnable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnToastMessage += HandleToast;
                coreBridge.OnLevelCleared += HandleLevelCleared;
                coreBridge.OnAlertTriggered += HandleAlertTriggered;
                coreBridge.OnPlayerCaught += HandlePlayerCaught;
            }
        }

        private void OnDisable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnToastMessage -= HandleToast;
                coreBridge.OnLevelCleared -= HandleLevelCleared;
                coreBridge.OnAlertTriggered -= HandleAlertTriggered;
                coreBridge.OnPlayerCaught -= HandlePlayerCaught;
            }
            Time.timeScale = 1f;
            SearchUIState.InteractionBlocked = false;
        }

        public void ResetOverlaysForRestart()
        {
            _hasEnding = false;
            _hasFailed = false;
            _isPaused = false;
            _alertFlashRemaining = 0f;
            Time.timeScale = 1f;
            SearchUIState.InteractionBlocked = false;
        }

        private void HandleAlertTriggered(string source, Vector2 pos)
        {
            _alertFlashRemaining = AlertFlashDuration;
        }

        private void HandlePlayerCaught(string reason, bool isFinalCapture)
        {
            _alertFlashRemaining = AlertFlashDuration;
            if (isFinalCapture)
            {
                _hasFailed = true;
                _failReason = string.IsNullOrEmpty(reason) ? "被父母抓到了" : reason;
                _isPaused = false;
                Time.timeScale = 0f;
                SearchUIState.InteractionBlocked = true;
            }
        }

        private void HandleLevelCleared(L3_ExitId exitId, L3_EndingType ending)
        {
            _hasEnding = true;
            _hasFailed = false;
            _clearedExit = exitId;
            _clearedEnding = ending;
            _isPaused = false;
            Time.timeScale = 1f;
            SearchUIState.InteractionBlocked = true;
        }

        private void Update()
        {
            if (_alertFlashRemaining > 0f)
            {
                _alertFlashRemaining = Mathf.Max(0f, _alertFlashRemaining - Time.unscaledDeltaTime);
            }

            // Pulse red warning border while Mom or Dad is alerted / actively chasing (matches L2 chase feel)
            foreach (var p in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None))
            {
                if (p != null && p.enabled && p.IsChasingOrAlert)
                {
                    _alertFlashRemaining = Mathf.Max(_alertFlashRemaining, 0.35f);
                    break;
                }
            }

            if (coreBridge == null || _hasEnding || _hasFailed) return;

            // When the shared pixel-art HUD (LevelHUDBridge / HUD.prefab) is active, it handles Pause & Esc!
            if (LevelHUDBridge.IsActive) return;

            bool sharedUiOpenNow = SearchContainerUI.IsOpen || CraftingUI.IsOpen;
            if (sharedUiOpenNow || _wasSearchUIOpen)
            {
                _wasSearchUIOpen = sharedUiOpenNow;
                return;
            }
            _wasSearchUIOpen = false;

            if (!L3_InputHelper.EscapePressedThisFrame()) return;

            var keypad = FindFirstObjectByType<L3_KeypadOverlay>();
            if (keypad != null && keypad.IsOpen) return;
            var safeBox = FindFirstObjectByType<L3_SafeBoxInteractable>();
            if (safeBox != null && safeBox.IsPanelOpen) return;
            var craft = FindFirstObjectByType<L3_CraftingDesk>();
            if (craft != null && craft.IsPanelOpen) return;

            _isPaused = !_isPaused;
            Time.timeScale = _isPaused ? 0f : 1f;
            SearchUIState.InteractionBlocked = _isPaused;
        }

        private void HandleToast(string msg)
        {
            _recentToasts.Add(msg);
            if (_recentToasts.Count > MaxToasts)
            {
                _recentToasts.RemoveAt(0);
            }
        }

        private void OnGUI()
        {
            GUI.depth = 5;
            GameUIFont.Apply(); if (coreBridge == null) return;

            // When the unified team HUD (LevelHUDBridge / HUD.prefab) is active, yield all OnGUI chrome
            // so L3 matches L1 & L2 seamlessly without overlapping bars.
            if (LevelHUDBridge.IsActive) return;

            // 0. Screen-edge feedback overlays (Hiding Vignette & Alert/Caught Red Flash)
            bool isHidden = (playerAgent != null && playerAgent.IsHidden) || (player != null && player.IsHidden);
            if (_vignetteTex != null && isHidden && !_hasEnding && !_hasFailed)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0.02f, 0.04f, 0.1f, 0.72f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignetteTex, ScaleMode.StretchToFill);
                GUI.color = prev;

                float hw = 250f;
                Rect hideBadge = new Rect((Screen.width - hw) * 0.5f, 80f, hw, 28f);
                GUI.Box(hideBadge, "躲藏中（按 E 离开躲藏点）");
            }

            if (_vignetteTex != null && _alertFlashRemaining > 0.01f)
            {
                float pulse = Mathf.Clamp01(_alertFlashRemaining / AlertFlashDuration);
                Color prev = GUI.color;
                GUI.color = new Color(0.95f, 0.1f, 0.1f, pulse * 0.8f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignetteTex, ScaleMode.StretchToFill);
                GUI.color = prev;
            }

            // 1. Top Status Bar
            float sec = coreBridge.RemainingPartySeconds;
            int min = Mathf.FloorToInt(sec / 60f);
            int rem = Mathf.FloorToInt(sec % 60f);
            string obj = levelController != null ? levelController.CurrentObjective : "逃出家门，冲向派对";

            GUILayout.BeginArea(new Rect(12f, 10f, Screen.width - 24f, 64f));
            GUI.Box(new Rect(0f, 0f, Screen.width - 24f, 58f), "");
            GUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            string floorLabel = L3_FloorController.Instance != null
                ? (L3_FloorController.CurrentFloor == L3_FloorId.Downstairs ? " | 楼层：一楼" : " | 楼层：二楼")
                : "";
            GUILayout.Label($"<b>L3 道高一尺</b>{floorLabel} | 目标：{obj} | 派对倒计时：{min:00}:{rem:00} | 机会：{coreBridge.RemainingChances}/{coreBridge.MaxChances} | 当前角色：{coreBridge.ActiveCharacter}", GUILayout.Height(26f));
            GUILayout.EndHorizontal();

            // Character Switcher Row (for quick trait testing; disabled during modals to prevent life-reset exploits)
            GUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            bool prevGuiEnabled = GUI.enabled;
            GUI.enabled = !_hasFailed && !_hasEnding && !_isPaused;
            GUILayout.Label("测试切换角色：", GUILayout.Width(95f));
            if (GUILayout.Button("Leo (4机会)", GUILayout.Width(95f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Leo);
            if (GUILayout.Button("Mia (免疫妹/狗)", GUILayout.Width(115f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Mia);
            if (GUILayout.Button("Alex (免开基础锁)", GUILayout.Width(120f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Alex);
            if (GUILayout.Button("Nina (6格/3箱)", GUILayout.Width(110f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Nina);
            GUI.enabled = prevGuiEnabled;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 2. Left Clues & L3 Status Panel (Hide while shared Search / Crafting UI is open)
            if (SearchContainerUI.IsOpen || CraftingUI.IsOpen) return;

            Rect leftRect = new Rect(12f, 78f, 265f, _hasSharedSearchHud ? 265f : 340f);
            GUI.Box(leftRect, "");
            GUILayout.BeginArea(new Rect(leftRect.x + 10f, leftRect.y + 8f, leftRect.width - 20f, leftRect.height - 16f));

            if (_hasSharedSearchHud)
            {
                GUILayout.Label("<b>L3 线索与专属物品</b>");
                if (coreBridge.InventorySnapshot.Count == 0)
                {
                    GUILayout.Label("  （右下角查看背包 / Tab 打开）");
                }
                else
                {
                    foreach (var kv in coreBridge.InventorySnapshot)
                    {
                        string zeroTag = L3_Constants.IsZeroSlotNonConfiscatable(kv.Key) ? " [线索0格]" : "";
                        GUILayout.Label($"  • {L3_Constants.GetItemDisplayName(kv.Key)} x{kv.Value}{zeroTag}");
                    }
                }
            }
            else
            {
                GUILayout.Label($"<b>背包 ({coreBridge.UsedInventorySlots}/{coreBridge.MaxInventorySlots})</b>");
                if (coreBridge.InventorySnapshot.Count == 0)
                {
                    GUILayout.Label("  （空）");
                }
                else
                {
                    foreach (var kv in coreBridge.InventorySnapshot)
                    {
                        string zeroTag = L3_Constants.IsZeroSlotNonConfiscatable(kv.Key) ? " [线索0格]" : "";
                        GUILayout.Label($"  • {L3_Constants.GetItemDisplayName(kv.Key)} x{kv.Value}{zeroTag}");
                    }
                }
            }

            GUILayout.Space(6f);
            GUILayout.Label($"<b>安全箱</b>：{coreBridge.UsedSafeBoxSlots}/{coreBridge.MaxSafeBoxSlots} 格");
            GUILayout.Label($"<b>关键状态</b>：");
            GUILayout.Label($"  Alice 收买：{(coreBridge.GetFlag(L3_Constants.FlagAliceBribed) ? "是" : "否")}");
            GUILayout.Label($"  Doge 收买：{(coreBridge.GetFlag(L3_Constants.FlagDogeBribed) ? "是" : "否")}");
            GUILayout.Label($"  大门锁：{(coreBridge.GetFlag(L3_Constants.FlagFrontLock1Open) ? "1✓" : "1✗")} {(coreBridge.GetFlag(L3_Constants.FlagFrontLock2Open) ? "2✓" : "2✗")}");
            GUILayout.Label($"  后院加固门：{(coreBridge.GetFlag(L3_Constants.FlagYardDoorPried) ? "已撬开" : "未撬开")}");

            GUILayout.Space(6f);
            GUILayout.Label("<b>操作</b>：WASD | Shift 静步 | E 交互 | Tab 背包 | ESC 暂停");
            GUILayout.EndArea();

            // 3. Bottom Center Prompt & Toast Log
            float bw = Mathf.Min(720f, Screen.width - 40f);
            Rect bottomRect = new Rect((Screen.width - bw) * 0.5f, Screen.height - 140f, bw, 128f);
            GUI.Box(bottomRect, "");
            GUILayout.BeginArea(new Rect(bottomRect.x + 12f, bottomRect.y + 8f, bottomRect.width - 24f, bottomRect.height - 16f));

            string rawPrompt = playerAgent != null
                ? playerAgent.CurrentPrompt
                : (player != null ? player.CurrentPrompt : "");
            string prompt = !string.IsNullOrEmpty(rawPrompt)
                ? rawPrompt
                : "靠近道具、门、摄像头或 NPC 按 [E] 交互";
            GUILayout.Label($"<b>▶ {prompt}</b>");
            GUILayout.Space(4f);
            foreach (string toast in _recentToasts)
            {
                GUILayout.Label($"• {toast}");
            }
            GUILayout.EndArea();

            // 4. Pause Overlay
            if (_isPaused && !_hasEnding && !_hasFailed)
            {
                DrawModalDimmer();
                float pw = 300f;
                float ph = 225f;
                Rect pBox = new Rect((Screen.width - pw) * 0.5f, (Screen.height - ph) * 0.5f, pw, ph);
                GUI.Box(pBox, "");
                GUILayout.BeginArea(new Rect(pBox.x + 18f, pBox.y + 16f, pw - 36f, ph - 32f));
                GUILayout.Label("<b>游戏已暂停（Level 3）</b>");
                GUILayout.Space(14f);
                if (GUILayout.Button("继续游戏 (ESC)", GUILayout.Height(36f)))
                {
                    _isPaused = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                }
                GUILayout.Space(8f);
                if (GUILayout.Button("重开本关", GUILayout.Height(36f)))
                {
                    _isPaused = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                    levelController?.RestartLevel();
                }
                GUILayout.Space(8f);
                if (GUILayout.Button("返回选关界面", GUILayout.Height(34f)))
                {
                    _isPaused = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                    ReturnToMenuScene("LevelSelection");
                }
                GUILayout.EndArea();
            }

            // 5. UI-11 Level Failed Overlay ("又被发现了！")
            if (_hasFailed && !_hasEnding)
            {
                DrawModalDimmer();
                float fw = 450f;
                float fh = 295f;
                Rect fBox = new Rect((Screen.width - fw) * 0.5f, (Screen.height - fh) * 0.5f, fw, fh);
                GUI.Box(fBox, "");
                GUILayout.BeginArea(new Rect(fBox.x + 20f, fBox.y + 18f, fw - 40f, fh - 36f));

                float elapsed = levelController != null ? levelController.ElapsedLevelSeconds : 0f;
                int elMin = Mathf.FloorToInt(elapsed / 60f);
                int elRem = Mathf.FloorToInt(elapsed % 60f);

                GUILayout.Label("<b>又被发现了！（Level 3 挑战失败）</b>");
                GUILayout.Space(8f);
                GUILayout.Label("机会已用尽，爸妈把门反锁得更紧了！观察好摄像头与扒窃时机，再试一次吧。");
                GUILayout.Space(10f);
                GUILayout.Label($"使用角色：{coreBridge.ActiveCharacter} | 坚持时间：{elMin:00}:{elRem:00}");
                GUILayout.Label($"最后被抓原因：{_failReason}");
                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("重试本关", GUILayout.Height(36f)))
                {
                    _hasFailed = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                    levelController?.RestartLevel();
                }
                if (GUILayout.Button("选关", GUILayout.Height(36f)))
                {
                    _hasFailed = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                    ReturnToMenuScene("LevelSelection");
                }
                if (GUILayout.Button("返回主菜单", GUILayout.Height(36f)))
                {
                    _hasFailed = false;
                    Time.timeScale = 1f;
                    SearchUIState.InteractionBlocked = false;
                    ReturnToMenuScene("MainMenu");
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }

            // 6. Ending Result Overlay (Party / Miss the Party)
            if (_hasEnding)
            {
                DrawModalDimmer();
                float ew = 440f;
                float eh = 290f;
                Rect eBox = new Rect((Screen.width - ew) * 0.5f, (Screen.height - eh) * 0.5f, ew, eh);
                GUI.Box(eBox, "");
                GUILayout.BeginArea(new Rect(eBox.x + 18f, eBox.y + 16f, ew - 36f, eh - 32f));

                bool isParty = _clearedEnding == L3_EndingType.Party;
                string title = isParty ? "🎉 Party Ending（赶上派对！）" : "😅 Miss the Party（错过派对）";
                string copy = isParty
                    ? "你赶上了。音乐还在，蛋糕还在，Sam 还在门口等你！"
                    : "你还是逃出来了。只是派对已经散了，手机里是 Sam 两小时前发的消息：“你人呢？”";

                GUILayout.Label($"<b>{title}</b>");
                GUILayout.Space(8f);
                GUILayout.Label(copy);
                GUILayout.Space(10f);
                GUILayout.Label($"使用角色：{coreBridge.ActiveCharacter} | 逃脱出口：{_clearedExit}");
                GUILayout.Label($"剩余机会：{coreBridge.RemainingChances}/{coreBridge.MaxChances} | 派对剩余：{min:00}:{rem:00}");
                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("再玩一次（重开 L3）", GUILayout.Height(36f)))
                {
                    _hasEnding = false;
                    SearchUIState.InteractionBlocked = false;
                    levelController?.RestartLevel();
                }
                if (GUILayout.Button("返回主菜单", GUILayout.Height(36f)))
                {
                    _hasEnding = false;
                    SearchUIState.InteractionBlocked = false;
                    ReturnToMenuScene("MainMenu");
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
        }

        private void DrawModalDimmer()
        {
            if (_flatDimTex == null) return;
            Color prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.48f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _flatDimTex, ScaleMode.StretchToFill);
            GUI.color = prev;
        }

        private static void ReturnToMenuScene(string sceneName)
        {
            SearchUIState.InteractionBlocked = false;
            if (Application.CanStreamedLevelBeLoaded("Loading") && Application.CanStreamedLevelBeLoaded(sceneName))
            {
                LoadingScreenController.OpenLoadingScene(sceneName);
            }
            else if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
            }
        }
    }
}
