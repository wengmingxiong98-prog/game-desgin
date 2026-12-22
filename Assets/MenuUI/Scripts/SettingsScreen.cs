using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace HouseArrest.MenuUI
{
    [ExecuteAlways]
    public sealed class SettingsScreen : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private Texture background, panel, gear, buttonPressed, keycaps, sectionTab, sectionContent, exitNormal, exitPressed;
        [SerializeField] private Texture audioIcon, displayIcon, controlsIcon, volumeTrack, volumeHandle, volumeIcons, fullscreenGlow;
        private static readonly Color Cream = new Color32(255, 232, 185, 255);
        private static readonly Color Ink = new Color32(66, 31, 20, 255);
        private static readonly Rect DarkUV = new Rect(76f / 2172, 128f / 724, 2020f / 2172, 468f / 724);
        private static readonly Rect LightUV = new Rect(76f / 2172, 120f / 724, 2020f / 2172, 486f / 724);

        public static float MusicVolume => PlayerPrefs.GetFloat("HouseArrest.MusicVolume", 1f);

        internal const string SfxVolumeKey = "HouseArrest.SfxVolume";
        internal static float SfxVolume => PlayerPrefs.GetFloat(SfxVolumeKey,
            PlayerPrefs.GetFloat("HouseArrest.MasterVolume", 1f));

        [System.Serializable]
        private struct PositionOverride
        {
            public string key;
            public Vector2 position;
            public bool hasTransform;
            public Vector2 size;
            public Quaternion rotation;
            public Vector3 scale;
            public float depth;
            public bool hasAnchors;
            public Vector2 anchorMin, anchorMax, pivot;
            public bool hasVisibility;
            public bool visible;

            public void Apply(RectTransform element)
            {
                if (hasVisibility) element.gameObject.SetActive(visible);
                if (hasAnchors)
                {
                    element.anchorMin = anchorMin;
                    element.anchorMax = anchorMax;
                    element.pivot = pivot;
                }

                element.anchoredPosition = position;
                if (!hasTransform) return;
                element.sizeDelta = size;
                element.localRotation = rotation;
                element.localScale = scale;
                element.anchoredPosition3D = new Vector3(position.x, position.y, depth);
            }
        }

        [SerializeField, HideInInspector] private List<PositionOverride> positionOverrides = new();
        [SerializeField, HideInInspector] private Canvas savedCanvas;
        [SerializeField, HideInInspector] private RectTransform savedFitRoot;
        [SerializeField, HideInInspector] private Slider musicSlider, sfxSlider;
        [SerializeField, HideInInspector] private Text musicPercentage, sfxPercentage;
        [SerializeField, HideInInspector] private Button fullscreenChoice, windowedChoice, exitChoice;
        private readonly List<System.Action> removeBindings = new();

        private System.Action overlayReturn;
        private bool returning;

        public void ConfigureOverlayReturn(System.Action close)
        {
            overlayReturn = close;
            var canvas = savedCanvas != null ? savedCanvas : generatedCanvas != null ? generatedCanvas.GetComponent<Canvas>() : null;
            if (canvas == null) return;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
        }
        private GameObject generatedCanvas;
        private RectTransform referenceLayout;
        private RectTransform viewportLayout;
        private RectTransform backgroundLayout;

        private void OnEnable()
        {
            returning = false;
            if (savedCanvas != null)
            {
                viewportLayout = savedFitRoot;
                if (Application.IsPlaying(gameObject)) BindRuntimeControls();
                else RegisterEditorSave();
                return;
            }

            var canvas = new GameObject("Settings Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            generatedCanvas = canvas;
            canvas.hideFlags = HideFlags.DontSave;
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var backdrop = Art("Room Background", canvas.transform, background, 0, 0, 0, 0);
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.offsetMin = Vector2.zero;
            backdrop.rectTransform.offsetMax = Vector2.zero;
            backgroundLayout = backdrop.rectTransform;
            viewportLayout = Place("Resolution Fit", canvas.transform, 0, 0, 1672, 941);
            var dialog = Place("Settings Dialog", viewportLayout, 0, 0, 1672, 941);
            referenceLayout = dialog;
            FitReferenceLayout();

            Art("Settings Panel", dialog, panel, 0, -22, 1216, 792).uvRect =
                new Rect(16f / 1536, 54f / 1024, 1508f / 1536, 918f / 1024);
            var titleBanner = Resources.Load<Texture2D>("MenuUIExit/banner_frame");
            Art("Title Plaque", dialog, titleBanner, -9, 391, 490, 108).uvRect =
                new Rect(45f / 2172, 124f / 724, 2080f / 2172, 490f / 724);
            var gearCrop = new Rect(162f / 1254, 171f / 1254, 930f / 1254, 908f / 1254);
            Art("Settings Gear", dialog, gear, -135, 365, 87, 87).uvRect = gearCrop;
            // Keep the former gear slot so sibling indices in saved layout edits still match.
            var reservedTitleSlot = new GameObject("Reserved Title Slot") { hideFlags = HideFlags.HideInHierarchy };
            reservedTitleSlot.transform.SetParent(dialog, false);
            Label("Settings", dialog, 54, Cream, 43, 365, 286, 72);

            AddSection(dialog, "Audio", 201, 183, audioIcon, new Rect(281, 337, 711, 553));
            AddVolume(dialog, "Music Volume", "HouseArrest.MusicVolume", 229, MusicVolume, new Rect(341, 78, 571, 569));
            AddVolume(dialog, "SFX Volume", SfxVolumeKey, 163, SfxVolume, new Rect(1194, 106, 660, 538));

            AddSection(dialog, "Display", 0, 127, displayIcon, new Rect(278, 315, 699, 619));
            AddDisplayChoice(dialog);

            var controls = AddSection(dialog, "Controls", -218, 217, controlsIcon, new Rect(251, 410, 751, 450));
            AddControls(controls, "WASD", "Move", -376, 16);
            AddControls(controls, "Shift", "Sneak (Hold)", -126, 16);
            AddControls(controls, "E", "Interact / Search", 132, 16);
            AddControls(controls, "F", "Hide / Leave", 132, -120);
            AddControls(controls, "Esc", "Pause / Resume", 414, 16);
            foreach (int x in new[] { -246, -17, 289 })
            {
                var divider = Block("Control Divider", controls, new Color32(196, 133, 83, 255), x, -6, 3, 138);
                divider.raycastTarget = false;
            }

            AddExitButton(dialog);
            ApplySavedPositions();
            RegisterEditorSave();

            if (Application.IsPlaying(gameObject)) BindRuntimeControls();
        }

        private void BindRuntimeControls()
        {
            BindVolume(musicSlider, musicPercentage, "HouseArrest.MusicVolume", MusicVolume,
                _ => MenuMusicVolume.RefreshAll());
            BindVolume(sfxSlider, sfxPercentage, SfxVolumeKey, SfxVolume, _ => MenuClickAudio.RefreshVolume());
            BindDisplayControls();
            BindExit();
            if (EventSystem.current == null)
            {
                var eventSystem = new GameObject("Settings Event System", typeof(EventSystem));
                eventSystem.transform.SetParent(transform, false);
                removeBindings.Add(() => { if (eventSystem != null) Destroy(eventSystem); });
#if ENABLE_INPUT_SYSTEM
                eventSystem.AddComponent<InputSystemUIInputModule>();
#else
                eventSystem.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private static string PositionKey(RectTransform root, RectTransform element)
        {
            if (element == root || !element.IsChildOf(root)) return "/" + element.name;
            var key = element.name + "[" + element.GetSiblingIndex() + "]";
            for (Transform parent = element.parent; parent != root; parent = parent.parent)
                key = parent.name + "[" + parent.GetSiblingIndex() + "]/" + key;
            return key;
        }

        private IEnumerable<RectTransform> EditableElements()
        {
            yield return backgroundLayout;
            foreach (var element in referenceLayout.GetComponentsInChildren<RectTransform>(true))
                yield return element;
        }

        private void ApplySavedPositions()
        {
            if (positionOverrides.Count == 0) return;
            var saved = new Dictionary<string, PositionOverride>();
            foreach (var position in positionOverrides)
                saved[position.key] = position;

            foreach (var element in EditableElements())
            {
                if (saved.TryGetValue(PositionKey(referenceLayout, element), out var position))
                    position.Apply(element);
            }
        }

        private void RegisterEditorSave()
        {
#if UNITY_EDITOR
            if (Application.IsPlaying(gameObject)) return;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += SavePositionsBeforeScene;
            UnityEditor.EditorApplication.playModeStateChanged += CaptureBeforePlay;
#endif
        }

#if UNITY_EDITOR
        private void SavePositionsBeforeScene(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (scene != gameObject.scene || savedCanvas != null || generatedCanvas == null) return;
            savedCanvas = generatedCanvas.GetComponent<Canvas>();
            savedFitRoot = viewportLayout;
            generatedCanvas.hideFlags = HideFlags.None;
            generatedCanvas = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        private void CaptureBeforePlay(UnityEditor.PlayModeStateChange state)
        {
            if (state != UnityEditor.PlayModeStateChange.ExitingEditMode) return;
            var scene = gameObject.scene;
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path)) return;
            if (savedCanvas != null && !scene.isDirty) return;
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))
            {
                UnityEditor.EditorApplication.isPlaying = false;
                Debug.LogError("Unity could not save the Settings scene.", this);
            }
        }
#endif

        private void LateUpdate() => FitReferenceLayout();

#if UNITY_WEBGL && !UNITY_EDITOR
        private bool shownFullscreen;
#endif

        private void FitReferenceLayout()
        {
            if (viewportLayout == null) return;
            var viewport = ((RectTransform)viewportLayout.parent).rect;
            var scale = new Vector3(viewport.width / 1672f, viewport.height / 941f, 1f);
            if (scale.x > 0 && scale.y > 0 && viewportLayout.localScale != scale)
                viewportLayout.localScale = scale;
        }

        private void Update()
        {
            if (!Application.IsPlaying(gameObject)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Screen.fullScreen != shownFullscreen) RefreshDisplayChoice(shownFullscreen = Screen.fullScreen);
#endif
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Return();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) Return();
#endif
        }

        private void Return()
        {
            if (!Application.IsPlaying(gameObject) || returning) return;
            returning = true;
            MenuClickAudio.Play();
            if (overlayReturn != null) overlayReturn();
            else MenuSceneNavigation.OpenMainMenu();
        }

        private void AddExitButton(Transform parent)
        {
            var image = Art("Close Settings", parent, exitNormal, 558, 374, 86, 86);
            image.raycastTarget = true;
            exitChoice = image.gameObject.AddComponent<Button>();
            exitChoice.targetGraphic = image;
            exitChoice.transition = Selectable.Transition.None;
            SetExitArtwork(image, false);
        }

        private void BindExit()
        {
            if (exitChoice == null || exitChoice.targetGraphic is not RawImage image) return;
            var button = exitChoice;
            button.onClick.AddListener(Return);
            removeBindings.Add(() => { if (button != null) button.onClick.RemoveListener(Return); });
            var trigger = image.gameObject.AddComponent<EventTrigger>();
            removeBindings.Add(() => { if (trigger != null) Destroy(trigger); });
            AddPointerHandler(trigger, EventTriggerType.PointerDown, () => SetExitArtwork(image, true));
            AddPointerHandler(trigger, EventTriggerType.PointerUp, () => SetExitArtwork(image, false));
            AddPointerHandler(trigger, EventTriggerType.PointerExit, () => SetExitArtwork(image, false));
        }

        private void SetExitArtwork(RawImage image, bool pressed)
        {
            image.texture = pressed ? exitPressed : exitNormal;
            image.uvRect = pressed
                ? new Rect(355f / 1254, 369f / 1254, 541f / 1254, 517f / 1254)
                : new Rect(410f / 1254, 413f / 1254, 433f / 1254, 427f / 1254);
        }

        private void AddVolume(Transform parent, string title, string key, float y, float initialValue, Rect iconBounds)
        {
            var icon = Art(title + " Icon", parent, volumeIcons, -426, y,
                45 * iconBounds.width / iconBounds.height, 45);
            icon.uvRect = new Rect(iconBounds.x / 2172, (724 - iconBounds.yMax) / 724,
                iconBounds.width / 2172, iconBounds.height / 724);
            const int volumeTextSize = 30;
            Label(title, parent, volumeTextSize, Ink, -236, y, 264, 44, TextAnchor.MiddleLeft);
            var valueLabel = Label("", parent, volumeTextSize, Ink, 463, y, 80, 44, TextAnchor.MiddleLeft);
            var root = Block(title + " Slider", parent, Color.clear, 147, y, 498, 47).rectTransform;
            var track = Art("Volume Track", root, volumeTrack, 0, 0, 498, 29);
            track.uvRect = new Rect(154f / 2172, 297f / 724, 1864f / 2172, 132f / 724);

            var travel = Place("Slider Travel", root, 0, 0, 480, 15);
            var fill = Block("Gold Fill", travel, new Color32(255, 184, 45, 255), 0, 0, 0, 0);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.raycastTarget = false;

            var handle = Art("Gold Handle", travel, volumeHandle, 0, 0, 46, 46);
            handle.uvRect = new Rect(410f / 1254, 424f / 1254, 429f / 1254, 407f / 1254);
            handle.raycastTarget = true;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.transition = Selectable.Transition.None;
            slider.value = initialValue;
            valueLabel.text = Mathf.RoundToInt(slider.value * 100) + "%";
            if (key == SfxVolumeKey)
            {
                sfxSlider = slider;
                sfxPercentage = valueLabel;
            }
            else
            {
                musicSlider = slider;
                musicPercentage = valueLabel;
            }
        }

        private void BindVolume(Slider slider, Text percentage, string key, float initial, System.Action<float> apply)
        {
            if (slider == null) return;
            slider.SetValueWithoutNotify(initial);
            if (percentage != null) percentage.text = Mathf.RoundToInt(initial * 100) + "%";
            void Change(float value)
            {
                PlayerPrefs.SetFloat(key, value);
                apply(value);
                if (percentage != null) percentage.text = Mathf.RoundToInt(value * 100) + "%";
            }
            slider.onValueChanged.AddListener(Change);
            removeBindings.Add(() => { if (slider != null) slider.onValueChanged.RemoveListener(Change); });
        }

        private void AddDisplayChoice(Transform parent)
        {
            Label("Display Mode", parent, 30, Ink, -350, -1, 275, 52);
            Art("Fullscreen Icon", parent, fullscreenGlow, -148, -1, 44, 40).uvRect =
                new Rect(260f / 1536, 64f / 1024, 1016f / 1536, 896f / 1024);
            fullscreenChoice = DisplayButton(parent, "Fullscreen", 30, 300);
            windowedChoice = DisplayButton(parent, "Windowed", 350, 300);
            RefreshDisplayChoice(FullscreenPreference.Read());
        }

        private void RefreshDisplayChoice(bool full)
        {
            if (fullscreenChoice != null && fullscreenChoice.targetGraphic is RawImage fullscreen)
                SetBlueState(fullscreen, full);
            if (windowedChoice != null && windowedChoice.targetGraphic is RawImage windowed)
                SetBlueState(windowed, !full);
        }

        private void BindDisplayControls()
        {
            RefreshDisplayChoice(FullscreenPreference.Read());
            BindDisplayChoice(fullscreenChoice, true);
            BindDisplayChoice(windowedChoice, false);
        }

        private void BindDisplayChoice(Button button, bool fullscreen)
        {
            if (button == null || button.targetGraphic is not RawImage image) return;
            void Apply()
            {
                MenuClickAudio.Play();
                Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                FullscreenPreference.Save(fullscreen);
                RefreshDisplayChoice(fullscreen);
            }
            button.onClick.AddListener(Apply);
            removeBindings.Add(() => { if (button != null) button.onClick.RemoveListener(Apply); });
            var trigger = image.gameObject.AddComponent<EventTrigger>();
            removeBindings.Add(() => { if (trigger != null) Destroy(trigger); });
            AddPointerHandler(trigger, EventTriggerType.PointerDown, () =>
            {
                SetBlueState(image, true);
#if UNITY_WEBGL && !UNITY_EDITOR
                // A browser only changes fullscreen inside an input event. Asking on press lets the
                // release of the same click carry it out; asking on click would wait for the next one.
                Screen.fullScreen = fullscreen;
#endif
            });
            AddPointerHandler(trigger, EventTriggerType.PointerUp, () => RefreshDisplayChoice(FullscreenPreference.Read()));
            AddPointerHandler(trigger, EventTriggerType.PointerExit, () => RefreshDisplayChoice(FullscreenPreference.Read()));
        }

        private Button DisplayButton(Transform parent, string title, float x, float width)
        {
            var image = Art(title, parent, sectionContent, x, -1, width, 65);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Label(title, image.transform, 29, Cream, 0, 0, width - 32, 52);
            return button;
        }

        private void AddControls(Transform parent, string key, string action, float x, float y)
        {
            Rect pixels = key switch
            {
                "WASD" => new Rect(48, 85, 790, 531),
                "E" => new Rect(873, 334, 290, 282),
                "F" => new Rect(1220, 30, 290, 282),
                "Shift" => new Rect(1200, 334, 513, 282),
                _ => new Rect(1745, 334, 383, 282)
            };
            float height = key == "WASD" ? 101 : 60;
            var cap = Art(key + " Key", parent, keycaps, x, y, height * pixels.width / pixels.height, height);
            cap.uvRect = new Rect(pixels.x / 2172, (724 - pixels.yMax) / 724,
                pixels.width / 2172, pixels.height / 724);
            Label(action, parent, 27, Ink, x, y - 71, 228, 40);
        }

        private RectTransform AddSection(Transform parent, string title, float y, float height, Texture icon, Rect iconBounds)
        {
            var section = Place(title + " Section", parent, 0, y, 974, height);
            var content = Art(title + " Content Panel", section, sectionContent, 0, 0, 1096, height);
            content.uvRect = new Rect(46f / 2172, 185f / 724, 2080f / 2172, 354f / 724);

            const float titleX = -360;
            float titleY = height / 2 + 4;
            Art(title + " Title Panel", section, sectionTab, titleX, titleY, 274, 56).uvRect =
                new Rect(73f / 2172, 199f / 724, 2027f / 2172, 328f / 724);
            var graphic = Art(title + " Icon", section, icon, titleX - 78, titleY,
                49, 49 * iconBounds.height / iconBounds.width);
            graphic.uvRect = new Rect(iconBounds.x / 1254, iconBounds.y / 1254,
                iconBounds.width / 1254, iconBounds.height / 1254);
            Label(title, section, 31, Cream, titleX + 25, titleY, 156, 43);

            return section;
        }

        private static void AddBorder(Graphic graphic)
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(2, -2);
        }

        private static RectTransform Place(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static RawImage Art(string name, Transform parent, Texture texture, float x, float y, float w, float h)
        {
            var image = Place(name, parent, x, y, w, h).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private static Image Block(string name, Transform parent, Color color, float x, float y, float w, float h)
        {
            var image = Place(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private void SetBlueState(RawImage image, bool active)
        {
            image.texture = active ? buttonPressed : sectionContent;
            image.uvRect = active ? LightUV : new Rect(46f / 2172, 185f / 724, 2080f / 2172, 354f / 724);
            var label = image.GetComponentInChildren<Text>();
            if (label != null) label.color = active ? Cream : Ink;
        }

        private static void AddPointerHandler(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private Text Label(string value, Transform parent, int size, Color color, float x, float y, float w, float h,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Place(value, parent, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.text = value;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= SavePositionsBeforeScene;
            UnityEditor.EditorApplication.playModeStateChanged -= CaptureBeforePlay;
#endif
            if (Application.IsPlaying(gameObject))
                PlayerPrefs.Save();

            foreach (var remove in removeBindings) remove();
            removeBindings.Clear();

            if (generatedCanvas == null) return;
            if (Application.isPlaying)
                Destroy(generatedCanvas);
            else
                DestroyImmediate(generatedCanvas);
            generatedCanvas = null;
        }
    }
}
