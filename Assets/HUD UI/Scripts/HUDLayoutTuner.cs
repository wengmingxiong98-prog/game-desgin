using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HouseArrest.HUDUI
{
    /// <summary>
    /// In-game HUD layout tuner (Play mode):
    /// F2 toggles tuning. Tab / Shift+Tab selects an element, arrow keys move it (Shift = 10 px),
    /// - / = scale it, P toggles xxxxxxxx placeholder text, S saves the current layout back to
    /// HUD.prefab (Editor only).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HUDLayoutTuner : MonoBehaviour
    {
        [SerializeField] private HUDLayout layout;
        [SerializeField] private string prefabPath = "Assets/HUD UI/Prefabs/HUD.prefab";

        private bool tuning;
        private int selectedIndex;
        private bool placeholderActive;
        private readonly Dictionary<Text, string> originalTexts = new Dictionary<Text, string>();
        private readonly List<Text> placeholderTexts = new List<Text>();
        private float previousTimeScale = 1f;
        private bool previousInteractionBlocked;
        private readonly Vector3[] cornerBuffer = new Vector3[4];
        private GUIStyle overlayStyle;
        private GUIStyle smallStyle;

        public bool IsTuning => tuning;
        public int SelectedIndex => selectedIndex;
        public HUDLayout Layout => layout != null ? layout : layout = GetComponent<HUDLayout>();

        private void OnDisable()
        {
            if (tuning) RestoreTuningState();
        }

        private void Update()
        {
            // Editor only: players must not get the layout tuner in an exported build.
            if (!Application.isEditor) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                SetTuning(!tuning);
                return;
            }

            if (!tuning) return;

            var elements = Layout != null ? Layout.Elements : null;
            if (elements == null || elements.Length == 0) return;

            bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                Select(selectedIndex + (shift ? -1 : 1));
                return;
            }

            float moveStep = shift ? 10f : 1f;
            Vector2 delta = Vector2.zero;
            if (keyboard.leftArrowKey.wasPressedThisFrame) delta.x -= moveStep;
            if (keyboard.rightArrowKey.wasPressedThisFrame) delta.x += moveStep;
            if (keyboard.upArrowKey.wasPressedThisFrame) delta.y += moveStep;
            if (keyboard.downArrowKey.wasPressedThisFrame) delta.y -= moveStep;
            if (delta != Vector2.zero) MoveSelected(delta);

            float scaleStep = shift ? 0.25f : 0.05f;
            if (keyboard.minusKey.wasPressedThisFrame) ScaleSelected(-scaleStep);
            if (keyboard.equalsKey.wasPressedThisFrame) ScaleSelected(scaleStep);

            if (keyboard.pKey.wasPressedThisFrame) TogglePlaceholder();

            if (keyboard.sKey.wasPressedThisFrame) SaveToPrefab();

            if (placeholderActive) ForcePlaceholderTexts();
        }

        public void SetTuning(bool active)
        {
            if (tuning == active) return;
            if (active)
            {
                tuning = true;
                selectedIndex = 0;
                previousTimeScale = Time.timeScale;
                previousInteractionBlocked = SearchUIState.InteractionBlocked;
                Time.timeScale = 0f;
                SearchUIState.InteractionBlocked = true;
                if (SearchContainerUI.Instance != null) SearchContainerUI.Instance.Close();
                if (CraftingUI.Instance != null) CraftingUI.Instance.Close();
                Select(0);
            }
            else
            {
                RestoreTuningState();
            }
        }

        private void RestoreTuningState()
        {
            tuning = false;
            RestorePlaceholder();
            Time.timeScale = previousTimeScale;
            SearchUIState.InteractionBlocked = previousInteractionBlocked;
        }

        public void Select(int index)
        {
            var elements = Layout != null ? Layout.Elements : null;
            if (elements == null || elements.Length == 0) return;
            int count = elements.Length;
            selectedIndex = ((index % count) + count) % count;
        }

        public void MoveSelected(Vector2 delta)
        {
            var elements = Layout != null ? Layout.Elements : null;
            if (elements == null || elements.Length == 0) return;
            var element = elements[Mathf.Clamp(selectedIndex, 0, elements.Length - 1)];
            if (element == null) return;
            element.position += delta;
            if (Layout != null) Layout.Apply();
        }

        public void ScaleSelected(float delta)
        {
            var elements = Layout != null ? Layout.Elements : null;
            if (elements == null || elements.Length == 0) return;
            var element = elements[Mathf.Clamp(selectedIndex, 0, elements.Length - 1)];
            if (element == null) return;
            element.scale = new Vector2(
                Mathf.Max(0.01f, element.scale.x + delta),
                Mathf.Max(0.01f, element.scale.y + delta));
            if (Layout != null) Layout.Apply();
        }

        public void TogglePlaceholder()
        {
            if (placeholderActive)
            {
                RestorePlaceholder();
                return;
            }

            placeholderActive = true;
            originalTexts.Clear();
            placeholderTexts.Clear();
            foreach (var text in GetComponentsInChildren<Text>(true))
            {
                if (text == null) continue;
                placeholderTexts.Add(text);
                originalTexts[text] = text.text;
                text.text = "xxxxxxxx";
            }
        }

        private void ForcePlaceholderTexts()
        {
            for (int i = 0; i < placeholderTexts.Count; i++)
            {
                var text = placeholderTexts[i];
                if (text != null && text.text != "xxxxxxxx") text.text = "xxxxxxxx";
            }
        }

        private void RestorePlaceholder()
        {
            if (!placeholderActive) return;
            placeholderActive = false;
            foreach (var kv in originalTexts)
            {
                if (kv.Key != null) kv.Key.text = kv.Value;
            }
            originalTexts.Clear();
            placeholderTexts.Clear();
        }

        public void SaveToPrefab()
        {
#if UNITY_EDITOR
            if (Layout == null) return;
            var root = UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogWarning("HUDLayoutTuner: cannot load " + prefabPath);
                return;
            }
            try
            {
                var targetLayout = root.GetComponent<HUDLayout>();
                if (targetLayout == null || targetLayout.Elements == null) return;
                var map = new Dictionary<string, HUDLayout.Element>();
                foreach (var element in targetLayout.Elements)
                    if (element != null && !string.IsNullOrEmpty(element.label)) map[element.label] = element;

                int updated = 0;
                foreach (var source in Layout.Elements)
                {
                    if (source == null || string.IsNullOrEmpty(source.label)) continue;
                    if (!map.TryGetValue(source.label, out var target)) continue;
                    target.position = source.position;
                    target.scale = source.scale;
                    if (target.target != null)
                    {
                        target.target.anchoredPosition = target.position;
                        target.target.localScale = new Vector3(target.scale.x, target.scale.y, 1f);
                    }
                    updated++;
                }
                UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                UnityEditor.AssetDatabase.SaveAssets();
                Debug.Log("HUDLayoutTuner: saved " + updated + " layout entries to " + prefabPath);
            }
            finally
            {
                UnityEditor.PrefabUtility.UnloadPrefabContents(root);
            }
#endif
        }

        private void OnGUI()
        {
            if (!tuning) return;
            GUI.depth = -200;
            GameUIFont.Apply();
            var elements = Layout != null ? Layout.Elements : null;
            if (elements == null || elements.Length == 0) return;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, elements.Length - 1);
            var element = elements[selectedIndex];

            DrawSelectionOutline(element);

            float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 3f);
            if (overlayStyle == null)
            {
                overlayStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    normal = { textColor = new Color32(255, 232, 185, 255) }
                };
                smallStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    normal = { textColor = new Color(1f, 1f, 1f, 0.85f) }
                };
            }
            overlayStyle.fontSize = Mathf.RoundToInt(15f * s);
            smallStyle.fontSize = Mathf.RoundToInt(12f * s);

            float w = 600f * s;
            float h = 128f * s;
            var rect = new Rect((Screen.width - w) * 0.5f, 8f * s, w, h);
            Color old = GUI.color;
            GUI.color = new Color(0.08f, 0.05f, 0.05f, 0.82f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;

            string label = element != null && !string.IsNullOrEmpty(element.label) ? element.label : "(null)";
            string position = element != null ? element.position.ToString("0.###") : "-";
            string scale = element != null ? element.scale.ToString("0.###") : "-";
            GUI.Label(new Rect(rect.x + 12f * s, rect.y + 8f * s, rect.width - 24f * s, 26f * s),
                $"HUD Layout Mode  [{selectedIndex + 1}/{elements.Length}]  {label}", overlayStyle);
            GUI.Label(new Rect(rect.x + 12f * s, rect.y + 36f * s, rect.width - 24f * s, 22f * s),
                $"Position {position}    Scale {scale}    Placeholder {(placeholderActive ? "ON" : "OFF")}", smallStyle);
            GUI.Label(new Rect(rect.x + 12f * s, rect.y + 60f * s, rect.width - 24f * s, 62f * s),
                "Tab/Shift+Tab: element | Arrows: move 1px (Shift 10px) | - / =: scale 0.05 (Shift 0.25)\n" +
                "P: placeholder text | S: save to HUD.prefab | F2: exit", smallStyle);
        }

        private void DrawSelectionOutline(HUDLayout.Element element)
        {
            if (element == null || element.target == null) return;
            element.target.GetWorldCorners(cornerBuffer);
            float xMin = Mathf.Min(cornerBuffer[0].x, cornerBuffer[2].x);
            float xMax = Mathf.Max(cornerBuffer[0].x, cornerBuffer[2].x);
            float yMin = Mathf.Min(cornerBuffer[0].y, cornerBuffer[2].y);
            float yMax = Mathf.Max(cornerBuffer[0].y, cornerBuffer[2].y);
            float top = Screen.height - yMax;
            float height = yMax - yMin;
            float width = xMax - xMin;
            if (width < 2f || height < 2f) return;

            Color old = GUI.color;
            GUI.color = new Color(1f, 0.92f, 0.2f, 1f);
            float t = 2f;
            GUI.DrawTexture(new Rect(xMin, top, width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(xMin, top + height - t, width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(xMin, top, t, height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(xMin + width - t, top, t, height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
