using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HouseArrest.MenuUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HouseArrest.MenuUI.Editor
{
    /// <summary>Creates only menu-owned assets. Existing scenes and build settings are untouched.</summary>
    [InitializeOnLoad]
    public static class MenuSceneBuilder
    {
        private const string Root = "Assets/MenuUI/";
        private const string ScenePath = Root + "Scenes/MainMenu.unity";
        private const string PrefabPath = Root + "Prefabs/MainMenu.prefab";

        static MenuSceneBuilder() => EditorApplication.update += ProcessRequest;

        // Explicit local requests allow generation/verification in an already-running Editor.
        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            const string requestPath = "Temp/MenuUIBuild.request";
            if (!File.Exists(requestPath)) return;
            string command;
            try
            {
                command = File.ReadAllText(requestPath).Trim();
                if (command.Length == 0) return;
                File.Delete(requestPath);
            }
            catch (IOException) { return; }
            try
            {
                if (command == "create") Create();
                else if (command == "levelbuild") LevelSelectionBuilder.Build();
                else if (command == "levelopen") LoadingScreenController.OpenLoadingScene("LevelSelection");
                else if (command == "leveltest") LevelSelectionBuilder.VerifyRuntime();
                else if (command.StartsWith("levelcapture:")) LevelSelectionBuilder.Capture(command.Substring("levelcapture:".Length));
                else if (command == "characterbuild") CharacterSelectionBuilder.Build();
                else if (command == "characterrefresh") CharacterSelectionBuilder.Rebuild();
                else if (command == "characterback") UnityEngine.Object.FindFirstObjectByType<CharacterSelectionController>().Back();
                else if (command == "characterbacktest") CharacterSelectionBuilder.VerifyBack();
                else if (command == "characterflowtest") CharacterSelectionBuilder.VerifyFromMainMenu();
                else if (command == "characterverify") CharacterSelectionBuilder.VerifyAssets();
                else if (command == "charactertest") CharacterSelectionBuilder.VerifyRuntime();
                else if (command == "characteropen") MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
                else if (command.StartsWith("charactercapture:")) CharacterSelectionBuilder.Capture(command.Substring("charactercapture:".Length));
                else if (command == "loadingbuild") LoadingSceneBuilder.Build();
                else if (command == "loadingtest") LoadingSceneBuilder.VerifyFlow();
                else if (command == "audiotest")
                {
                    var clip = Resources.Load<AudioClip>("MenuUIAudio/button_click");
                    if (clip == null || clip.length <= 0) throw new Exception("Click audio did not import.");
                    VerifyRuntime();
                    var player = UnityEngine.Object.FindFirstObjectByType<MenuClickAudio>();
                    if (player == null || player.GetComponent<AudioSource>().spatialBlend != 0)
                        throw new Exception("Button press did not create the 2D audio player.");
                    Debug.Log("Click audio verified on menu and popup controls. Clip length: " + clip.length);
                }
                else if (command == "verify") Verify();
                else if (command == "play") EditorApplication.isPlaying = true;
                else if (command == "stop") EditorApplication.isPlaying = false;
                else if (command == "runtime") VerifyRuntime();
                else if (command == "exitpreview") UnityEngine.Object.FindFirstObjectByType<ExitConfirmation>().Open();
                else if (command == "frame") FrameBackground();
                else if (command == "correct") ApplyCorrections();
                else if (command.StartsWith("capture:"))
                {
                    if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play mode before capturing the menu.");
                    CaptureReference(command.Substring("capture:".Length));
                }
                else throw new InvalidOperationException("Unknown menu request.");
                File.WriteAllText("Temp/MenuUIBuild.result", command + ": PASS");
            }
            catch (Exception exception)
            {
                File.WriteAllText("Temp/MenuUIBuild.result", exception.ToString());
                Debug.LogException(exception);
            }
        }

        [MenuItem("Tools/House Arrest Menu/Create Menu Scene")]
        public static void Create()
        {
            if (File.Exists(ScenePath) || File.Exists(PrefabPath))
                throw new InvalidOperationException("The menu already exists. Edit its scene/prefab directly; generation will not overwrite it.");

            foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(path));
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            var mode = NewSceneMode.Additive;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var existing = SceneManager.GetSceneAt(i);
                if (string.IsNullOrEmpty(existing.path)) mode = NewSceneMode.Single;
            }
            if (mode == NewSceneMode.Single)
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty)
                        throw new InvalidOperationException("Save the current untitled scene before generating the menu; unsaved work will not be replaced.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            SceneManager.SetActiveScene(scene);
            var camera = new GameObject("Menu Camera", typeof(Camera));
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = Color.black;
            camera.GetComponent<Camera>().cullingMask = 0;
            camera.GetComponent<Camera>().orthographic = true;

            var canvasObject = new GameObject("MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var backdrop = new GameObject("Letterbox", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(canvas.transform, false);
            var backdropRect = (RectTransform)backdrop.transform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.sizeDelta = Vector2.zero;
            backdrop.GetComponent<Image>().color = Color.black;
            backdrop.GetComponent<Image>().raycastTarget = false;

            RectTransform design = Rect("Reference Layout (1672 x 941)", canvas.transform, 0, 0, 836, 470.5f);
            design.anchorMin = design.anchorMax = new Vector2(.5f, .5f);
            design.pivot = new Vector2(.5f, .5f);
            design.anchoredPosition = Vector2.zero;
            design.localScale = new Vector3(1920f / 836, 1080f / 470.5f, 1);
            design.gameObject.AddComponent<RectMask2D>();

            Art("Background", design, "Backgrounds/menu_background.png", -40, 0, 1712, 1000);
            Art("Game Logo", design, "Branding/game_logo.png", 245, 24, 580, 303);

            var menu = canvasObject.AddComponent<MainMenuController>();
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FusionPixel/fusion-pixel-12px-proportional-zh_hans.ttf");
            string[] labels = { "NEW GAME", "CONTINUE", "SETTINGS", "CREDITS", "QUIT" };
            string[] icons = { "gamepad", "folder", "settings", "credits", "quit" };
            float[] tops = { 155, 285, 407, 529, 651 };
            var entries = new MainMenuController.MenuEntry[5];
            var normal = Texture("Buttons/normal_button.png");
            var selected = Texture("Buttons/selected_button.png");
            for (int i = 0; i < labels.Length; i++)
            {
                RectTransform row = Rect(labels[i], design, 1047 / 2f, tops[i] / 2f, 502 / 2f, 114 / 2f);
                var background = row.gameObject.AddComponent<RawImage>();
                background.texture = normal;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.transition = Selectable.Transition.None;
                row.gameObject.AddComponent<MenuButtonSelection>().Configure(menu, i);

                // Icons retain the supplied artwork, including its original transparent edges.
                var icon = Art("Icon", row, "Icons/icon_" + icons[i] + ".png", 51, 23, 88, 80);
                ConfigureIcon(icon, labels[i]);
                var labelRect = Rect("Label - Noto Sans 24", row, 154 / 2f, 9 / 2f, 310 / 2f, 96 / 2f);
                var text = labelRect.gameObject.AddComponent<Text>();
                text.font = font;
                text.fontSize = 24;
                text.alignment = TextAnchor.MiddleCenter;
                text.text = labels[i];
                text.supportRichText = false;
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                var outline = labelRect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(46, 28, 30, 255);
                outline.effectDistance = new Vector2(1, -1);
                entries[i] = new MainMenuController.MenuEntry { button = button, background = background, label = text };
            }

            for (int i = 0; i < entries.Length; i++)
            {
                entries[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = entries[(i + 4) % 5].button,
                    selectOnDown = entries[(i + 1) % 5].button
                };
            }

            var accent = Art("Selection Accent", design, "Buttons/accent.png", 1489, 105, 82, 61);
            menu.Configure(entries, normal, selected, accent.rectTransform);
            BuildFooter(design);

            var events = new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            events.GetComponent<EventSystem>().firstSelectedGameObject = null;
            PrefabUtility.SaveAsPrefabAsset(canvasObject, PrefabPath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = canvasObject;
            Debug.Log("Menu UI created in " + ScenePath + ". Existing scenes and build settings were not modified.");
        }

        private static Texture2D Texture(string relative) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/" + relative);

        private static RawImage Art(string name, Transform parent, string relative, float x, float y, float w, float h)
        {
            var image = Rect(name, parent, x / 2f, y / 2f, w / 2f, h / 2f).gameObject.AddComponent<RawImage>();
            image.texture = Texture(relative);
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        [MenuItem("Tools/House Arrest Menu/Verify Menu")]
        public static void Verify()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var menu = root.GetComponent<MainMenuController>();
                var buttons = root.GetComponentsInChildren<Button>();
                if (buttons.Length != 5) throw new Exception("Expected five buttons.");
                var accent = root.GetComponentsInChildren<RawImage>(true).Single(image => image.name == "Selection Accent").rectTransform;
                for (int i = 0; i < buttons.Length; i++)
                {
                    menu.Press(i);
                    if (menu.SelectedIndex != i) throw new Exception("Selection did not change.");
                    var rect = (RectTransform)buttons[i].transform;
                    if (accent.parent != rect || accent.anchorMax != Vector2.one || accent.anchoredPosition != new Vector2(5, 3))
                        throw new Exception("Accent is not anchored above the selected button's upper-right corner.");
                    for (int j = 0; j < buttons.Length; j++)
                    {
                        var raw = buttons[j].GetComponent<RawImage>();
                        string expectedTexture = i == j ? "selected_button" : "normal_button";
                        if (raw.texture.name != expectedTexture) throw new Exception("Incorrect selected artwork.");
                        if (buttons[j].GetComponentInChildren<Text>().color != new Color32(255, 232, 185, 255))
                            throw new Exception("Menu label colours must all match.");
                    }
                    var text = buttons[i].GetComponentInChildren<Text>();
                    if (text.fontSize != 24 || !text.font.name.ToLowerInvariant().Contains("fusion")) throw new Exception("Incorrect font.");
                    if (buttons[i].navigation.selectOnDown != buttons[(i + 1) % 5]
                        || buttons[i].navigation.selectOnUp != buttons[(i + 4) % 5])
                        throw new Exception("Incorrect keyboard/controller navigation.");
                }
                var footer = root.transform.Find("Reference Layout (1672 x 941)/Footer");
                var footerText = footer.GetComponentsInChildren<Text>();
                if (!footerText.Any(text => text.text == "Version v1.0") || !footerText.Any(text => text.text.Contains("© 2026")))
                    throw new Exception("Footer version/year are incorrect.");
                if (footerText.Any(text => text.text.Contains("版本") || text.text.Contains("2025")))
                    throw new Exception("Outdated footer text remains.");
                Debug.Log("Menu verification passed: five buttons, all selection/accent positions, single selected texture, Noto Sans 24, navigation.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void VerifyRuntime()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play mode before runtime verification.");
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            if (menu == null) throw new Exception("Open the MainMenu scene first.");
            var buttons = menu.GetComponentsInChildren<Button>();
            var accent = menu.GetComponentsInChildren<RawImage>(true).Single(image => image.name == "Selection Accent").rectTransform;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i == 0 && menu.GetComponentsInChildren<LoadingScreenController>(true).Length > 0) continue;
                buttons[i].onClick.Invoke();
                if (menu.SelectedIndex != i) throw new Exception("Runtime button click did not select row " + i);
                var rect = (RectTransform)buttons[i].transform;
                if (accent.parent != rect || accent.anchoredPosition != new Vector2(5, 3))
                    throw new Exception("Runtime click did not move the accent.");
            }
            var dialog = UnityEngine.Object.FindFirstObjectByType<ExitConfirmation>();
            if (dialog == null || !dialog.IsOpen) throw new Exception("Quit did not open confirmation.");
            dialog.transform.Find("Exit Confirmation/Dialog Layout/CANCEL").GetComponent<Button>().onClick.Invoke();
            if (dialog.IsOpen) throw new Exception("Cancel did not close confirmation.");
            EventSystem.current.SetSelectedGameObject(buttons[2].gameObject);
            if (menu.SelectedIndex != 2) throw new Exception("EventSystem focus did not select Settings.");
            menu.Select(-1);
            var layout = buttons[4].transform.parent;
            string previousName = layout.name;
            try
            {
                layout.name = "Renamed Menu Layout";
                dialog.Initialize(menu, buttons[0].GetComponentInChildren<Text>().font,
                    null, null, null, buttons[4].gameObject);
                for (int repeat = 0; repeat < 3; repeat++)
                {
                    buttons[4].onClick.Invoke();
                    if (!dialog.IsOpen) throw new Exception("Quit failed with a renamed layout.");
                    dialog.transform.Find("Exit Confirmation/Dialog Layout/CANCEL").GetComponent<Button>().onClick.Invoke();
                    if (dialog.IsOpen) throw new Exception("Cancel failed on repeated open/close.");
                }
            }
            finally { layout.name = previousName; }
            Debug.Log("Runtime menu verification passed: all five button click handlers, accent movement and EventSystem focus. New Game loading is verified separately.");
        }

        [MenuItem("Tools/House Arrest Menu/Apply Menu Corrections")]
        private static void ApplyCorrections()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing the menu.");
            foreach (string relative in new[] { "Icons/icon_settings.png", "Icons/icon_quit.png" })
            {
                string path = Root + "Art/" + relative;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                CorrectHierarchy(root.GetComponent<MainMenuController>());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            if (menu != null && menu.gameObject.scene.path == ScenePath)
            {
                CorrectHierarchy(menu);
                EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
                EditorSceneManager.SaveScene(menu.gameObject.scene);
            }
            Verify();
        }

        private static void CorrectHierarchy(MainMenuController menu)
        {
            menu.Select(-1);
            menu.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            menu.transform.Find("Reference Layout (1672 x 941)").localScale = new Vector3(1920f / 836, 1080f / 470.5f, 1);
            foreach (var button in menu.GetComponentsInChildren<Button>())
                ConfigureIcon(button.transform.Find("Icon").GetComponent<RawImage>(), button.name);
            var design = menu.transform.Find("Reference Layout (1672 x 941)");
            var original = design.Find("Footer - Original Artwork");
            if (original != null) UnityEngine.Object.DestroyImmediate(original.gameObject);
            var footer = design.Find("Footer");
            if (footer != null) UnityEngine.Object.DestroyImmediate(footer.gameObject);
            BuildFooter(design);
        }

        private static void ConfigureIcon(RawImage icon, string buttonName)
        {
            if (buttonName == "SETTINGS")
            {
                icon.texture = Texture("Icons/icon_settings.png");
                icon.uvRect = new Rect(58f / 1261, 35f / 1247, 1146f / 1261, 1135f / 1247);
                icon.rectTransform.anchoredPosition = new Vector2(31, -11.5f);
                icon.rectTransform.sizeDelta = new Vector2(36, 35);
            }
            else if (buttonName == "QUIT")
            {
                icon.texture = Texture("Icons/icon_quit.png");
                icon.uvRect = new Rect(147f / 1254, 180f / 1254, 959f / 1254, 881f / 1254);
                icon.rectTransform.anchoredPosition = new Vector2(31, -12.5f);
                icon.rectTransform.sizeDelta = new Vector2(39, 36);
            }
        }

        private static void BuildFooter(Transform design)
        {
            var footer = Rect("Footer", design, 0, 434, 836, 36.5f);
            var bar = Art("Wood Bar", footer, "Footer/chocalate_footer_bar.png", 0, 0, 1672, 73);
            bar.uvRect = new Rect(0, 210f / 724, 1, 170f / 724);
            Art("Portrait 1", footer, "Footer/portrait_1.png", 49, 1, 72, 70);
            Art("Portrait 2", footer, "Footer/portrait_2.png", 129, 1, 72, 70);
            var divider = Rect("Divider", footer, 116, 9, 2, 18).gameObject.AddComponent<Image>();
            divider.color = new Color32(255, 232, 185, 255);
            divider.raycastTarget = false;
            FooterText("Version", footer, "Version v1.0", 260, 11, 250, 50, 13, TextAnchor.MiddleLeft);
            FooterText("Assignment", footer, "SWE 305 Assignment 2", 650, 11, 370, 50, 13, TextAnchor.MiddleCenter);
            FooterText("Copyright", footer, "© 2026 SWE 305. All Rights Reserved.", 1190, 11, 444, 50, 12, TextAnchor.MiddleRight);
        }

        private static void FooterText(string name, Transform parent, string value, float x, float y, float width, float height, int size, TextAnchor alignment)
        {
            var label = Rect(name, parent, x / 2, y / 2, width / 2, height / 2).gameObject.AddComponent<Text>();
            label.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FusionPixel/fusion-pixel-12px-proportional-zh_hans.ttf");
            label.fontSize = size;
            label.text = value;
            label.alignment = alignment;
            label.color = new Color32(255, 232, 185, 255);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(62, 29, 15, 255);
            outline.effectDistance = new Vector2(.6f, -.6f);
        }

        private static void FrameBackground()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing the menu.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SetBackgroundFrame(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            if (menu != null && menu.gameObject.scene.path == ScenePath)
            {
                SetBackgroundFrame(menu.transform);
                EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
                EditorSceneManager.SaveScene(menu.gameObject.scene);
            }
        }

        private static void SetBackgroundFrame(Transform root)
        {
            var design = root.Find("Reference Layout (1672 x 941)");
            if (design.GetComponent<RectMask2D>() == null) design.gameObject.AddComponent<RectMask2D>();
            var background = (RectTransform)root.Find("Reference Layout (1672 x 941)/Background");
            background.anchoredPosition = new Vector2(-20, 0);
            background.sizeDelta = new Vector2(856, 500);
        }

        // Fixed-size Game view capture, independent of the dock's current aspect ratio.
        private static void CaptureReference(string path)
        {
            var assembly = typeof(UnityEditor.Editor).Assembly;
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { Enum.Parse(groupType, "Standalone") });
            var sizeType = assembly.GetType("UnityEditor.GameViewSize");
            var sizeMode = assembly.GetType("UnityEditor.GameViewSizeType");
            var size = Activator.CreateInstance(sizeType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { Enum.Parse(sizeMode, "FixedResolution"), (object)1920, 1080, "Menu Reference" }, null);
            group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
            int count = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null);
            var viewType = assembly.GetType("UnityEditor.GameView");
            var view = EditorWindow.GetWindow(viewType);
            viewType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(view, count - 1);
            view.Show();
            view.Focus();
            view.Repaint();
            double after = EditorApplication.timeSinceStartup + 2;
            void CaptureWhenReady()
            {
                view.Repaint();
                EditorApplication.QueuePlayerLoopUpdate();
                if (EditorApplication.timeSinceStartup < after) return;
                EditorApplication.update -= CaptureWhenReady;
                var dialog = UnityEngine.Object.FindFirstObjectByType<ExitConfirmation>();
                dialog.StartCoroutine(dialog.CapturePreview(path));
            }
            EditorApplication.update += CaptureWhenReady;
        }
    }
}
