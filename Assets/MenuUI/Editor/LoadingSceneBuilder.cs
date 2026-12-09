using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HouseArrest.MenuUI.Editor
{
    public static class LoadingSceneBuilder
    {
        private const string Root = "Assets/MenuUI/";
        private const string PrefabPath = Root + "Prefabs/LoadingScreen.prefab";
        private const string ScenePath = Root + "Scenes/Loading.unity";

        [MenuItem("Tools/House Arrest Menu/Create Loading Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new Exception("Stop Play mode before creating loading assets.");
            if (System.IO.File.Exists(PrefabPath) || System.IO.File.Exists(ScenePath))
                throw new Exception("Loading assets already exist; edit the saved hierarchy directly.");
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Art/Loading" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            Scene previous = SceneManager.GetActiveScene();
            Scene loadingScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(loadingScene);
            var camera = new GameObject("Loading Camera", typeof(Camera));
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = Color.black;
            camera.GetComponent<Camera>().cullingMask = 0;
            var root = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var black = Rect("Letterbox", root.transform, 0, 0, 0, 0);
            black.anchorMin = Vector2.zero; black.anchorMax = Vector2.one;
            black.offsetMin = black.offsetMax = Vector2.zero;
            black.gameObject.AddComponent<Image>().color = Color.black;
            var design = Rect("Loading Layout (1920 x 1080)", root.transform, 0, 0, 836, 470.5f);
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f,.5f);
            design.anchoredPosition = Vector2.zero;
            design.localScale = new Vector3(1920f/836,1080f/470.5f,1);
            design.gameObject.AddComponent<RectMask2D>();
            Art("Background", design, "Loading/background.png", 0,0,1672,941);
            Art("Game Logo", design, "Branding/game_logo.png", 476,156,720,376);
            var labelRect = Rect("LOADING - Noto Sans", design, 623.5f/2, 596f/2, 425f/2, 85f/2);
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "Fonts/NotoSans-Bold.ttf");
            label.fontSize = 30;
            label.text = "LOADING...";
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color32(255,232,185,255);
            label.raycastTarget = false;
            Sparkle(design,600,630); Sparkle(design,1048,630);
            var bar = Rect("Progress Bar", design, 440f/2, 697f/2, 792f/2, 88f/2);
            var frame = Art("Frame",bar,"Loading/bar_frame.png",0,0,792,88);
            frame.uvRect = new Rect(6f/928,7f/135,914f/928,118f/135);
            var track = Art("Empty Slots",bar,"Loading/empty_segments.png",20,20,752,43);
            track.uvRect = new Rect(11f/773,15f/84,752f/773,62f/84);
            var segmentsRoot = Rect("Blue Segments",bar,14,10,368,21.5f);
            var segments = new RawImage[11];
            for(int i=0;i<segments.Length;i++)
            {
                segments[i]=Art("Segment "+(i+1).ToString("00"),segmentsRoot,"Loading/blue_segment.png",i*(736f/11),0,736f/11-2,43);
                segments[i].uvRect=new Rect(792f/2172,181f/724,588f/2172,391f/724);
            }
            var controller=root.AddComponent<LoadingScreenController>();
            controller.Configure(segments,label,false);
            root.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            root.SetActive(true);
            controller.Configure(segments,label,true);
            EditorSceneManager.SaveScene(loadingScene,ScenePath);
            EditorSceneManager.CloseScene(loadingScene,true);
            SceneManager.SetActiveScene(previous);

            // Save real editor-visible hierarchy into both existing menu assets.
            var prefab = PrefabUtility.LoadPrefabContents(Root+"Prefabs/MainMenu.prefab");
            try
            {
                Attach(prefab.GetComponent<MainMenuController>());
                PrefabUtility.SaveAsPrefabAsset(prefab,Root+"Prefabs/MainMenu.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            if(menu != null && menu.gameObject.scene.path == Root+"Scenes/MainMenu.unity")
            {
                Attach(menu);
                EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
                EditorSceneManager.SaveScene(menu.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Loading scene, prefab and MainMenu hierarchy saved. No Build Settings changed.");
        }

        private static void Attach(MainMenuController menu)
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath),menu.gameObject.scene);
            instance.transform.SetParent(menu.transform,false);
            var rect=(RectTransform)instance.transform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            menu.ConfigureLoading(instance.GetComponent<LoadingScreenController>());
        }

        private static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        private static RawImage Art(string name,Transform parent,string relative,float x,float y,float w,float h)
        {
            var r=Rect(name,parent,x/2,y/2,w/2,h/2).gameObject.AddComponent<RawImage>();
            r.texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/"+relative);r.raycastTarget=false;return r;
        }
        private static void Sparkle(Transform parent,float x,float y)
        {
            foreach(var shape in new[]{new Vector4(8,0,8,24),new Vector4(0,8,24,8)})
                Rect("Loading Sparkle",parent,(x+shape.x)/2,(y+shape.y)/2,shape.z/2,shape.w/2).gameObject.AddComponent<Image>().color=new Color32(255,232,185,255);
        }

        public static void VerifyFlow()
        {
            if(!EditorApplication.isPlaying) throw new Exception("Enter Play mode first.");
            var menu=UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            string destination=menu.GetComponentsInChildren<LoadingScreenController>(true).Single().NextScene;
            EditorApplication.isPaused=false;
            var observed=new HashSet<int>();
            bool sawLoading=false;
            bool confirmed=false;
            bool sawCharacterSelection=false;
            var viewType=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
            EditorWindow.GetWindow(viewType).Focus();
            double deadline=EditorApplication.timeSinceStartup+30;
            menu.Press(0);
            void Poll()
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if(SceneManager.GetActiveScene().name == "CharacterSelection")
                {
                    sawCharacterSelection=true;
                    var selection=UnityEngine.Object.FindFirstObjectByType<CharacterSelectionController>();
                    if(selection != null && !confirmed) { confirmed=true; selection.Confirm(); }
                }
                if(SceneManager.GetActiveScene().name == "Loading")
                {
                    sawLoading=true;
                    var loading=UnityEngine.Object.FindFirstObjectByType<LoadingScreenController>();
                    if(loading != null) observed.Add(loading.FilledSegments);
                }
                if(SceneManager.GetActiveScene().name == destination)
                {
                    EditorApplication.update-=Poll;
                    bool complete=sawCharacterSelection && sawLoading && Enumerable.Range(1,11).All(observed.Contains);
                    System.IO.File.WriteAllText("Temp/MenuUILoadingTest.result",complete
                        ? "PASS: MainMenu -> CharacterSelection -> actual Loading scene -> all 11 segments -> full bar -> "+destination
                        : "FAIL: missing Loading scene or segment step.");
                    EditorApplication.isPlaying=false;
                }
                else if(EditorApplication.timeSinceStartup>deadline)
                {
                    EditorApplication.update-=Poll;
                    System.IO.File.WriteAllText("Temp/MenuUILoadingTest.result","FAIL: scene flow timed out. Active="+SceneManager.GetActiveScene().name);
                }
            }
            EditorApplication.update+=Poll;
        }
    }
}
