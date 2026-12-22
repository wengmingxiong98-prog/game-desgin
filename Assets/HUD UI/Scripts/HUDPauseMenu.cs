using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HouseArrest.HUDUI
{
    [ExecuteAlways]
    [RequireComponent(typeof(HUDController))]
    public sealed class HUDPauseMenu : MonoBehaviour
    {
        [Tooltip("Open automatically in the standalone Pause preview scene.")]
        [SerializeField] private bool openOnStart;

        [SerializeField] private Font font;
        [SerializeField] private Texture panel, contentPanel, headingPanel, labelPanel, portraitFrame;
        [SerializeField] private Texture normalButton, selectedButton, playIcon, restartIcon, flagIcon, settingsIcon, homeIcon, clockIcon;

        private static readonly Color Cream = new Color32(255, 234, 193, 255);
        private static readonly Color Ink = new Color32(66, 28, 19, 255);
        private static readonly Rect FullUV = new Rect(0, 0, 1, 1);
        private static readonly Rect ContentCrop = Crop(2172, 724, 46, 185, 2080, 354);
        private static readonly Rect HeadingCrop = Crop(2172, 724, 73, 199, 2027, 328);
        private static readonly Rect DarkBlueCrop = Crop(2172, 724, 76, 128, 2020, 468);
        private static readonly Rect BlueCrop = Crop(2172, 724, 76, 120, 2020, 486);

        private HUDController hud;
        private GameObject overlay;
        private bool linkedEditorPreview;
        private GameObject previousSelection;
        private Button resumeButton;
        private Text nameLabel, archetypeLabel, traitLabel, levelLabel, timeLabel, chancesLabel;
        private RawImage characterPortrait, characterTrait;
        private readonly RawImage[] chanceHearts = new RawImage[4];
        private Scene settingsScene;
        private bool settingsBusy;
        private float priorTimeScale;
        private bool previousInteractionBlocked;
        private bool ownsPause;
        public bool IsOpen => ownsPause;

        private void OnEnable()
        {
            hud = GetComponent<HUDController>();
            if (Application.IsPlaying(gameObject))
            {
                overlay = null;
                linkedEditorPreview = false;
            }
#if UNITY_EDITOR
            if (openOnStart && !Application.IsPlaying(gameObject) && gameObject.scene.IsValid())
            {
                UnityEditor.EditorApplication.delayCall += ShowEditorPreview;
                UnityEditor.EditorApplication.playModeStateChanged += SaveBeforePlay;
                UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += SavePreviewOnSceneSave;
            }
#endif
        }

#if UNITY_EDITOR
        private void ShowEditorPreview()
        {
            if (this == null || !isActiveAndEnabled || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var prefab = Resources.Load<HUDPauseView>("HUD/PausePopup");
            if (prefab == null) return;

            // The editor shows a linked instance of the real prefab with its sample data.
            // Live data is applied only in Play mode so preview values never become layout overrides.
            var instance = FindScenePreview();
            if (instance == null)
            {
                var preview = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(
                    prefab.gameObject, gameObject.scene);
                instance = preview.GetComponent<HUDPauseView>();
            }
            overlay = instance.gameObject;
            linkedEditorPreview = true;
        }

        private void SaveBeforePlay(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingEditMode) ApplyPreviewEdits();
        }

        private void SavePreviewOnSceneSave(Scene scene, string path)
        {
            if (scene == gameObject.scene) ApplyPreviewEdits();
        }

        private void ApplyPreviewEdits()
        {
            if (!linkedEditorPreview || overlay == null || Application.IsPlaying(gameObject)) return;
            if (!UnityEditor.PrefabUtility.HasPrefabInstanceAnyOverrides(overlay, false)) return;
            UnityEditor.PrefabUtility.ApplyPrefabInstance(overlay, UnityEditor.InteractionMode.AutomatedAction);
            UnityEditor.AssetDatabase.SaveAssets();
        }
#endif

        private HUDPauseView FindScenePreview()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.TryGetComponent<HUDPauseView>(out var view)) return view;
            return null;
        }

        private System.Collections.IEnumerator Start()
        {
            if (!openOnStart) yield break;
            // Let the HUD initialize its preview character, timer, and chances first.
            yield return null;
            if (!ownsPause && hud.CanOpenPause) Open();
        }

        private void Update()
        {
            if (!Application.IsPlaying(gameObject) || settingsBusy || settingsScene.IsValid()) return;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!ownsPause && (SearchUIState.HasOpenModal ||
                    SearchUIState.LastModalEscapeFrame == Time.frameCount))
                    return;
                Toggle();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (!ownsPause && (SearchUIState.HasOpenModal ||
                    SearchUIState.LastModalEscapeFrame == Time.frameCount))
                    return;
                Toggle();
            }
#endif
        }

        /// <summary>A results or Game Over screen is showing, so Pause must not open behind it.</summary>
        private bool LevelFinished => gameObject.scene.name switch
        {
            "Level1" => L1LevelCompletePanel.Completed,
            "L2_House" => L2LevelCompletePanel.Completed,
            _ => false
        } || (LevelHUDBridge.Instance != null && LevelHUDBridge.Instance.IsGameOver);

        public void Toggle()
        {
            if (!Application.IsPlaying(gameObject) || settingsBusy || settingsScene.IsValid()) return;
            if (ownsPause) Resume();
            else if (hud.CanOpenPause && !SearchUIState.HasOpenModal && !LevelFinished) Open();
        }

        private void Open()
        {
            if (overlay == null) Build();
            priorTimeScale = Time.timeScale;
            previousInteractionBlocked = SearchUIState.InteractionBlocked;
            SearchUIState.InteractionBlocked = true;
            if (SearchContainerUI.Instance != null) SearchContainerUI.Instance.Close();
            if (CraftingUI.Instance != null) CraftingUI.Instance.Close();
            ownsPause = true;
            Time.timeScale = 0;
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            hud.RestoreHUDState();
            RefreshInformation();
            overlay.SetActive(true);
            resumeButton?.Select();
            MenuClickAudio.Play();
        }

        public void Resume()
        {
            if (!ownsPause || settingsBusy || settingsScene.IsValid()) return;
            RestoreTime();
            overlay.SetActive(false);
            hud.RestoreHUDState();
            if (EventSystem.current != null && previousSelection != null && previousSelection.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousSelection);
        }

        private void RestoreTime()
        {
            if (!ownsPause) return;
            ownsPause = false;
            Time.timeScale = priorTimeScale;
            SearchUIState.InteractionBlocked = previousInteractionBlocked;
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= ShowEditorPreview;
            UnityEditor.EditorApplication.playModeStateChanged -= SaveBeforePlay;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= SavePreviewOnSceneSave;
            if (!Application.IsPlaying(gameObject))
            {
                if (overlay != null && !linkedEditorPreview) DestroyImmediate(overlay);
                overlay = null;
                linkedEditorPreview = false;
                return;
            }
#endif
            RestoreTime();
            if (overlay != null) overlay.SetActive(false);
            if (settingsScene.IsValid() && settingsScene.isLoaded)
                SceneManager.UnloadSceneAsync(settingsScene);
            settingsScene = default;
        }

        private void OnDestroy()
        {
            if (overlay == null || linkedEditorPreview) return;
            if (Application.IsPlaying(gameObject)) Destroy(overlay);
            else DestroyImmediate(overlay);
        }

        private void RefreshInformation()
        {
            var character = hud.DisplayedCharacter ?? GameSession.selectedCharacter;
            if (nameLabel != null) nameLabel.text = character != null ? character.displayName : "No character selected";
            if (archetypeLabel != null) archetypeLabel.text = character != null ? character.archetype : "";
            if (traitLabel != null) traitLabel.text = character != null && hud.traitLabel != null ? hud.traitLabel.text : "";
            if (characterPortrait != null)
            {
                characterPortrait.texture = character != null ? character.portrait : null;
                characterPortrait.enabled = characterPortrait.texture != null;
                if (characterPortrait.texture != null && characterPortrait.TryGetComponent<AspectRatioFitter>(out var fitter))
                    fitter.aspectRatio = (float)characterPortrait.texture.width / characterPortrait.texture.height;
            }

            if (characterTrait != null)
            {
                characterTrait.texture = character != null && hud.traitIcon != null ? hud.traitIcon.texture : null;
                characterTrait.uvRect = hud.traitIcon != null ? hud.traitIcon.uvRect : FullUV;
                characterTrait.enabled = characterTrait.texture != null;
            }
            if (levelLabel != null) levelLabel.text = hud.CurrentPauseLevelName;
            if (timeLabel != null) timeLabel.text = hud.RemainingTimeLabel;
            if (chancesLabel != null) chancesLabel.text = hud.MaximumStrikes > 0 ? "" : "—";
            for (int i = 0; i < chanceHearts.Length; i++)
            {
                var heart = chanceHearts[i];
                if (heart == null) continue;
                heart.gameObject.SetActive(i < hud.MaximumStrikes);
                heart.texture = i < hud.RemainingStrikes ? hud.fullHeart : hud.emptyHeart;
            }
        }

        private void Restart()
        {
            var scene = gameObject.scene;
            AsyncOperation operation = null;
            if (scene.buildIndex >= 0)
                operation = SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single);
#if UNITY_EDITOR
            else if (!string.IsNullOrEmpty(scene.path))
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            if (operation != null) Resume();
        }

        private void Navigate(string sceneName)
        {
            ExitSave.Save();
            if (MenuSceneNavigation.CanLoadScene(sceneName) && MenuSceneNavigation.LoadSceneAsync(sceneName) != null)
                Resume();
        }

        private void OpenSettings()
        {
            if (settingsBusy || !MenuSceneNavigation.CanLoadScene("Settings")) return;
            var parameters = new LoadSceneParameters(LoadSceneMode.Additive);
            AsyncOperation operation;
            if (Application.CanStreamedLevelBeLoaded("Settings"))
                operation = SceneManager.LoadSceneAsync("Settings", parameters);
#if UNITY_EDITOR
            else
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/MenuUI/Scenes/Settings.unity", parameters);
#else
            else return;
#endif
            if (operation == null) return;
            settingsBusy = true;
            operation.completed += _ =>
            {
                settingsBusy = false;
                settingsScene = SceneManager.GetSceneByName("Settings");
                if (!settingsScene.IsValid()) return;
                foreach (var root in settingsScene.GetRootGameObjects())
                {
                    var settings = root.GetComponentInChildren<SettingsScreen>(true);
                    if (settings == null) continue;
                    foreach (var settingsRoot in settingsScene.GetRootGameObjects())
                        foreach (var camera in settingsRoot.GetComponentsInChildren<Camera>())
                            camera.enabled = false;
                    settings.ConfigureOverlayReturn(CloseSettings);
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                    return;
                }
                CloseSettings();
            };
        }

        private void CloseSettings()
        {
            if (settingsBusy || !settingsScene.IsValid()) return;
            var operation = SceneManager.UnloadSceneAsync(settingsScene);
            if (operation == null) return;
            settingsBusy = true;
            operation.completed += _ =>
            {
                settingsScene = default;
                settingsBusy = false;
                if (resumeButton != null && ownsPause) resumeButton.Select();
            };
        }

        private void Build()
        {
            var prefab = Resources.Load<HUDPauseView>("HUD/PausePopup");
            if (prefab != null)
            {
                BuildFromPrefab(prefab);
                return;
            }

            BuildDefaultLayout();
        }

        private void BuildFromPrefab(HUDPauseView prefab)
        {
            var view = openOnStart ? FindScenePreview() : null;
            if (view == null)
            {
                view = Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(view.gameObject, gameObject.scene);
            }
            overlay = view.gameObject;
            if (!Application.IsPlaying(gameObject)) overlay.hideFlags = HideFlags.DontSave;
            nameLabel = view.characterName;
            archetypeLabel = view.archetype;
            traitLabel = view.trait;
            levelLabel = view.level;
            timeLabel = view.remainingTime;
            chancesLabel = view.chances;
            characterPortrait = view.portrait;
            characterTrait = view.traitIcon;
            for (int i = 0; i < chanceHearts.Length; i++)
                chanceHearts[i] = view.hearts != null && i < view.hearts.Length ? view.hearts[i] : null;
            resumeButton = view.resume;
            BindAction(view.resume, Resume);
            BindAction(view.restart, Restart);
            BindAction(view.selectLevel, () => Navigate("LevelSelection"));
            BindAction(view.settings, OpenSettings);
            BindAction(view.mainMenu, () => Navigate("MainMenu"));
        }

        private static void BindAction(Button button, System.Action action)
        {
            if (button != null)
                button.onClick.AddListener(() => { MenuClickAudio.Play(); action(); });
        }

        private void BuildDefaultLayout()
        {
            overlay = new GameObject("Pause Popup", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
            if (!Application.IsPlaying(gameObject)) overlay.hideFlags = HideFlags.DontSave;
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 150;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1672, 941);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var dim = Rect("Gameplay Scrim", overlay.transform, 0, 0, 0, 0);
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .66f);
            var layout = Rect("Pause Layout", overlay.transform, 0, -14, 1216, 760);
            Art("Cream Frame", layout, panel, 0, 0, 1216, 760).uvRect =
                Crop(1536, 1024, 16, 52, 1508, 918);
            Art("Pause Title Plaque", layout, headingPanel, 0, 369, 525, 108).uvRect = HeadingCrop;
            Label("Pause Title", layout, "✦   PAUSE   ✦", 0, 369, 470, 76, 52, Cream);

            Art("Portrait Frame", layout, portraitFrame, -407, 120, 251, 320);
            var portraitBox = Rect("Portrait Area", layout, -407, 120, 202, 266);
            characterPortrait = Art("Selected Character", portraitBox, null, 0, 0, 202, 266);
            characterPortrait.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            Art("Name Plaque", layout, normalButton, -102, 210, 275, 74).uvRect = DarkBlueCrop;
            Label("Left Name Accent", layout, "✦", -226, 210, 48, 58, 43, Cream);
            Label("Right Name Accent", layout, "✦", 22, 210, 48, 58, 43, Cream);
            nameLabel = Label("Character Name", layout, "", -102, 210, 196, 60, 42, Cream);
            archetypeLabel = Label("Character Archetype", layout, "", -102, 133, 326, 49, 29, Ink);
            archetypeLabel.resizeTextForBestFit = true;
            archetypeLabel.resizeTextMinSize = 21;
            archetypeLabel.resizeTextMaxSize = 29;

            characterTrait = Art("Trait Icon", layout, null, -225, 50, 57, 61);
            Art("Trait Plaque", layout, labelPanel, -56, 50, 234, 51);
            traitLabel = Label("Trait Name", layout, "", -56, 50, 215, 45, 26, Cream);
            traitLabel.resizeTextForBestFit = true;
            traitLabel.resizeTextMinSize = 19;
            traitLabel.resizeTextMaxSize = 26;

            Divider("Column Divider", layout, 82, -8, 3, 530);
            Label("Top Divider Accent", layout, "◇", 82, 261, 36, 35, 27, Ink);
            Label("Bottom Divider Accent", layout, "◇", 82, -277, 36, 35, 27, Ink);
            Divider("Left Summary Divider", layout, -388, -70, 265, 3);
            Divider("Right Summary Divider", layout, -83, -70, 252, 3);
            Label("Summary Divider Accent", layout, "◇", -236, -70, 36, 35, 26, Ink);

            Art("Current Level Panel", layout, contentPanel, -240, -140, 586, 67).uvRect = ContentCrop;
            Art("Current Level Flag", layout, flagIcon, -474, -140, 57, 57).uvRect =
                Crop(1254, 1254, 305, 391, 616, 558);
            levelLabel = Label("Current Level Value", layout, "", -192, -140, 448, 55, 29, Ink);
            levelLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            levelLabel.resizeTextForBestFit = true;
            levelLabel.resizeTextMinSize = 17;
            levelLabel.resizeTextMaxSize = 29;

            Art("Remaining Time and Chances Panel", layout, contentPanel, -240, -244, 586, 81).uvRect = ContentCrop;
            Art("Remaining Time Clock", layout, clockIcon, -461, -244, 57, 57);
            timeLabel = Label("Remaining Time Value", layout, "", -346, -244, 158, 68, 43, Ink);
            Divider("Time and Chances Divider", layout, -234, -244, 4, 43);
            chancesLabel = Label("Remaining Chances Value", layout, "", -93, -244, 160, 55, 26, Ink);
            for (int i = 0; i < chanceHearts.Length; i++)
                chanceHearts[i] = Art("Chance " + (i + 1), layout, hud.fullHeart, -184 + i * 61, -244, 53, 53);

            resumeButton = ActionButton(layout, "Resume", playIcon, 224, Resume);
            ActionButton(layout, "Restart Level", restartIcon, 111, Restart);
            ActionButton(layout, "Select Level", flagIcon, -2, () => Navigate("LevelSelection"));
            ActionButton(layout, "Settings", settingsIcon, -115, OpenSettings);
            ActionButton(layout, "Main Menu", homeIcon, -228, () => Navigate("MainMenu"));
        }

        private static void Divider(string name, Transform parent, float x, float y, float width, float height)
        {
            var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = new Color32(155, 75, 48, 255);
            image.raycastTarget = false;
        }

        private Button ActionButton(Transform parent, string text, Texture icon, float y, System.Action action)
        {
            var art = Art(text + " Button", parent, normalButton, 329, y, 435, 100);
            art.uvRect = DarkBlueCrop;
            art.raycastTarget = true;
            var button = art.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.transition = Selectable.Transition.None;
            var visual = art.gameObject.AddComponent<HUDButtonVisual>();
            visual.normal = normalButton;
            visual.pressed = selectedButton;
            visual.normalUV = DarkBlueCrop;
            visual.pressedUV = BlueCrop;
            visual.normalColor = Color.white;
            visual.pressedColor = Color.white;
            art.texture = normalButton;
            art.uvRect = DarkBlueCrop;
            art.color = Color.white;
            button.onClick.AddListener(() => { MenuClickAudio.Play(); action(); });
            var symbol = Art(text + " Icon", art.transform, icon, -147, 0, 51, 51);
            if (icon == flagIcon) symbol.uvRect = Crop(1254, 1254, 305, 391, 616, 558);
            if (icon == restartIcon) symbol.uvRect = Crop(1254, 1254, 213, 190, 828, 877);
            if (icon == homeIcon) symbol.uvRect = Crop(1312, 1199, 278, 280, 748, 704);
            if (icon == settingsIcon) symbol.uvRect = Crop(1261, 1247, 58, 35, 1146, 1135);
            Label(text + " Label", art.transform, text, 32, 0, 305, 71, 34, Cream);
            return button;
        }

        private static Rect Crop(float width, float height, float x, float y, float w, float h) =>
            new Rect(x / width, y / height, w / width, h / height);

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static RawImage Art(string name, Transform parent, Texture texture, float x, float y, float w, float h)
        {
            var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(string name, Transform parent, string value, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.text = value;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
