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
            if (isFinalCapture)
            {
                _hasFailed = true;
                _failReason = string.IsNullOrEmpty(reason) ? "Caught by your parents" : reason;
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
            // Legacy IMGUI removed: the shared HUD/UI is the only UI.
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
            // Legacy IMGUI removed: the shared HUD/UI is the only UI.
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
