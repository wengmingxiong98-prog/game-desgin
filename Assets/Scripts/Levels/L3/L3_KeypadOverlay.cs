// SWE 305 House Arrest - Level 3
// Lightweight keypad modal for Parents' Bedroom Safe & Garage Gate passcode entry.
// Supports both mouse clicks and keyboard digits (New Input System compatible).

using System;
using System.Reflection;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_KeypadOverlay : MonoBehaviour
    {
        [Header("Shared Search/Crafting UI Art (optional; falls back to classic box when empty)")]
        [SerializeField] private Texture2D panelTexture;
        [SerializeField] private Texture2D slotFrameTexture;
        [SerializeField] private Texture2D buttonNormalTexture;
        [SerializeField] private Texture2D buttonPressedTexture;
        [SerializeField] private Texture2D closeIcon;

        private bool _isOpen;
        private string _title = "Enter Code";
        private string _hint = "";
        private string _expectedCode = "";
        private string _entered = "";
        private string _feedback = "";
        private Action _onSuccess;
        private Action _onCancel;

        public bool IsOpen => _isOpen;

        public void Open(string title, string expectedCode, string hint, Action onSuccess, Action onCancel = null)
        {
            _title = title;
            _expectedCode = expectedCode ?? "";
            _hint = hint ?? "";
            _entered = "";
            _feedback = "";
            _onSuccess = onSuccess;
            _onCancel = onCancel;
            _isOpen = true;
        }

        public void Close()
        {
            _isOpen = false;
            _entered = "";
            _feedback = "";
            _onSuccess = null;
            _onCancel = null;
        }

        private void Cancel()
        {
            var callback = _onCancel;
            Close();
            callback?.Invoke();
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (L3_InputHelper.EscapePressedThisFrame())
            {
                L3_InputHelper.ConsumeEscapeThisFrame();
                Cancel();
                return;
            }

            if (L3_InputHelper.BackspacePressedThisFrame() && _entered.Length > 0)
            {
                _entered = _entered.Substring(0, _entered.Length - 1);
            }

            if (L3_InputHelper.TryGetDigitPressedThisFrame(out int digit) && _entered.Length < 8)
            {
                _entered += digit.ToString();
            }

            if (L3_InputHelper.EnterPressedThisFrame())
            {
                Submit();
            }
        }

        private void Submit()
        {
            if (_entered == _expectedCode)
            {
                var callback = _onSuccess;
                Close();
                callback?.Invoke();
            }
            else
            {
                _feedback = "Wrong code. Try again.";
                _entered = "";
            }
        }

        private static readonly Color TitleColor = new Color32(31, 78, 121, 255);
        private static readonly Color InkColor = new Color32(58, 37, 24, 255);
        private static readonly Color CreamColor = new Color32(255, 232, 185, 255);

        private bool _closeHeld;
        private Texture2D _fallbackPanelTex;
        private Texture2D _fallbackSlotTex;
        private Texture2D _fallbackBtnTex;

        private void Awake()
        {
            EnsureArtFromSharedUI();
        }

        private void EnsureArtFromSharedUI()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            // Pull exact shared pixel-art textures from CraftingUI / SearchContainerUI so Keypad matches L1/L2 UI 100%
            var crafting = CraftingUI.Instance != null ? CraftingUI.Instance : FindFirstObjectByType<CraftingUI>();
            if (crafting != null)
            {
                var t = typeof(CraftingUI);
                if (panelTexture == null) panelTexture = t.GetField("panelTexture", flags)?.GetValue(crafting) as Texture2D;
                if (slotFrameTexture == null) slotFrameTexture = t.GetField("slotFrameTexture", flags)?.GetValue(crafting) as Texture2D;
                if (buttonNormalTexture == null) buttonNormalTexture = t.GetField("closeButtonNormalTexture", flags)?.GetValue(crafting) as Texture2D;
                if (buttonPressedTexture == null) buttonPressedTexture = t.GetField("closeButtonPressedTexture", flags)?.GetValue(crafting) as Texture2D;
                if (closeIcon == null) closeIcon = t.GetField("closeIcon", flags)?.GetValue(crafting) as Texture2D;
            }

            var search = SearchContainerUI.Instance != null ? SearchContainerUI.Instance : FindFirstObjectByType<SearchContainerUI>();
            if (search != null)
            {
                var t = typeof(SearchContainerUI);
                if (panelTexture == null) panelTexture = t.GetField("panelTexture", flags)?.GetValue(search) as Texture2D;
                if (slotFrameTexture == null) slotFrameTexture = t.GetField("slotFrameTexture", flags)?.GetValue(search) as Texture2D;
                if (buttonNormalTexture == null) buttonNormalTexture = t.GetField("closeButtonNormalTexture", flags)?.GetValue(search) as Texture2D;
                if (buttonPressedTexture == null) buttonPressedTexture = t.GetField("closeButtonPressedTexture", flags)?.GetValue(search) as Texture2D;
                if (closeIcon == null) closeIcon = t.GetField("closeIcon", flags)?.GetValue(search) as Texture2D;
            }

            // Guaranteed high-contrast parchment/wood fallbacks so text is never dark-on-dark even in isolated test scenes
            if (panelTexture == null)
            {
                if (_fallbackPanelTex == null) _fallbackPanelTex = MakeSolidTex(new Color32(238, 221, 187, 255));
                panelTexture = _fallbackPanelTex;
            }
            if (slotFrameTexture == null)
            {
                if (_fallbackSlotTex == null) _fallbackSlotTex = MakeSolidTex(new Color32(252, 240, 210, 255));
                slotFrameTexture = _fallbackSlotTex;
            }
            if (buttonNormalTexture == null)
            {
                if (_fallbackBtnTex == null) _fallbackBtnTex = MakeSolidTex(new Color32(94, 62, 41, 255));
                buttonNormalTexture = _fallbackBtnTex;
            }
            if (buttonPressedTexture == null) buttonPressedTexture = buttonNormalTexture;
        }

        private static Texture2D MakeSolidTex(Color32 c)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels32(new[] { c, c, c, c });
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            GUI.depth = -50;
            GameUIFont.Apply(); if (!_isOpen) return;
            if (panelTexture == null || slotFrameTexture == null || buttonNormalTexture == null) EnsureArtFromSharedUI();

            float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 3f);
            float w = 360f * s;
            float h = 500f * s;
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.58f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            DrawRotatedPanel(panel, panelTexture);

            // Header: title + close button
            var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(23f * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = TitleColor }
            });
            GUI.Label(new Rect(panel.x + 28f * s, panel.y + 26f * s, panel.width - 150f * s, 46f * s), _title ?? "Enter Code", titleStyle);

            Rect closeRect = new Rect(panel.xMax - 132f * s, panel.y + 22f * s, 108f * s, 40f * s);
            DrawTextButton(closeRect, "Close", s, true, () => Cancel());

            // Hint
            if (!string.IsNullOrEmpty(_hint))
            {
                var hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(1, Mathf.RoundToInt(14f * s)),
                    wordWrap = true,
                    normal = { textColor = InkColor }
                });
                GUI.Label(new Rect(panel.x + 30f * s, panel.y + 84f * s, panel.width - 60f * s, 44f * s), "Clue: " + _hint, hintStyle);
            }

            // Display box
            float codeW = 220f * s * 0.8f;
            Rect codeRect = new Rect(panel.x + (panel.width - codeW) * 0.5f, panel.y + 136f * s, codeW, 68f * s);
            if (slotFrameTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(codeRect, slotFrameTexture, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            else GUI.Box(codeRect, GUIContent.none);

            var codeStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(28f * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color32(255, 255, 255, 255) }
            });
            GUI.Label(codeRect, string.IsNullOrEmpty(_entered) ? "- - - -" : _entered, codeStyle);

            if (!string.IsNullOrEmpty(_feedback))
            {
                var fbStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(1, Mathf.RoundToInt(15f * s)),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = new Color(0.8f, 0.16f, 0.12f, 1f) }
                });
                GUI.Label(new Rect(panel.x + 20f * s, panel.y + 208f * s, panel.width - 40f * s, 28f * s), _feedback, fbStyle);
            }

            // 3x4 keypad
            float keyW = 86f * s * 0.8f, keyH = 54f * s, gap = 10f * s;
            float gridW = keyW * 3f + gap * 2f;
            float gridX = panel.x + (panel.width - gridW) * 0.5f;
            float gridY = panel.y + 242f * s;
            int[] keys = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            for (int i = 0; i < keys.Length; i++)
            {
                int row = i / 3, col = i % 3;
                Rect r = new Rect(gridX + col * (keyW + gap), gridY + row * (keyH + gap), keyW, keyH);
                int digit = keys[i];
                if (DrawKeyButton(r, digit.ToString(), s) && _entered.Length < 8) _entered += digit.ToString();
            }
            Rect clearRect = new Rect(gridX, gridY + 3 * (keyH + gap), keyW, keyH);
            Rect zeroRect = new Rect(gridX + (keyW + gap), gridY + 3 * (keyH + gap), keyW, keyH);
            Rect okRect = new Rect(gridX + 2 * (keyW + gap), gridY + 3 * (keyH + gap), keyW, keyH);
            if (DrawKeyButton(clearRect, "Clear", s)) _entered = "";
            if (DrawKeyButton(zeroRect, "0", s) && _entered.Length < 8) _entered += "0";
            if (DrawKeyButton(okRect, "OK", s)) Submit();
        }

        private bool DrawKeyButton(Rect rect, string label, float s)
        {
            bool focused = rect.Contains(Event.current.mousePosition);
            Color old = GUI.color;
            // Normal: same light-yellow interior as the passcode box. Focused: brown + white text.
            Texture2D bg = focused ? buttonNormalTexture : slotFrameTexture;
            if (bg == null) bg = focused ? slotFrameTexture : buttonNormalTexture;
            if (bg != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(rect, bg, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            else GUI.Box(rect, GUIContent.none);

            var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt((label.Length > 1 ? 17f : 24f) * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = focused ? Color.white : InkColor }
            });
            GUI.Label(rect, label, style);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawTextButton(Rect rect, string label, float s, bool darkText, System.Action onClick)
        {
            Event e = Event.current;
            bool hover = rect.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && e.button == 0 && hover) _closeHeld = true;
            bool pressed = hover && _closeHeld;
            Texture2D tex = pressed ? buttonPressedTexture : buttonNormalTexture;
            Color old = GUI.color;
            if (tex != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            else GUI.Box(rect, GUIContent.none);

            if (closeIcon != null)
            {
                float icon = 22f * s;
                GUI.DrawTexture(new Rect(rect.x + 12f * s, rect.center.y - icon * 0.5f, icon, icon), closeIcon, ScaleMode.ScaleToFit, true);
            }
            var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(16f * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = darkText ? CreamColor : InkColor }
            });
            GUI.Label(rect, label, style);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                _closeHeld = false;
                onClick?.Invoke();
            }
            if (e.type == EventType.MouseUp) _closeHeld = false;
        }

        private static void DrawRotatedPanel(Rect panel, Texture2D tex)
        {
            if (tex == null)
            {
                Color oldBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.89f, 0.77f, 0.96f);
                GUI.Box(panel, GUIContent.none);
                GUI.backgroundColor = oldBg;
                return;
            }
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            Vector2 pivot = new Vector2(panel.x + panel.width * 0.5f, panel.y + panel.height * 0.5f);
            GUIUtility.RotateAroundPivot(90f, pivot);
            float preW = panel.height;
            float preH = panel.width;
            Rect preRect = new Rect(pivot.x - preW * 0.5f, pivot.y - preH * 0.5f, preW, preH);
            GUI.DrawTexture(preRect, tex, ScaleMode.StretchToFill, true);
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }
    }
}
