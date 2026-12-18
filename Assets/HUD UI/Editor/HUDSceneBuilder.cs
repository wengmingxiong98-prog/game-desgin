using System;
using System.IO;
using System.Linq;
using System.Collections;
using HouseArrest.MenuUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace HouseArrest.HUDUI.Editor
{
    [InitializeOnLoad]
    public static class HUDSceneBuilder
    {
        const string Root="Assets/HUDUI/";
        const string ScenePath=Root+"Scenes/HUD.unity";
        static readonly Color Brown=new Color32(64,36,23,255),Cream=new Color32(255,239,208,255);
        static HUDSceneBuilder()=>EditorApplication.update+=ProcessRequest;
        static void ProcessRequest()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Temp/HUDUI.request"))return;
            string command;try{command=File.ReadAllText("Temp/HUDUI.request").Trim();if(command.Length==0)return;File.Delete("Temp/HUDUI.request");}catch(IOException){return;}
            try
            {
                if(command=="build")Build();
                else if(command=="open")Open();
                else if(command=="verify")Verify();
                else if(command=="play")EditorApplication.isPlaying=true;
                else if(command=="stop")EditorApplication.isPlaying=false;
                else if(command=="runtimeverify")VerifyRuntime();
                else if(command.StartsWith("capture|"))Capture(command.Substring(8));
                else if(command=="refresh")AssetDatabase.Refresh();
                else throw new Exception("Unknown HUD request.");
                File.WriteAllText("Temp/HUDUI.result",command+": PASS");
            }
            catch(Exception e){File.WriteAllText("Temp/HUDUI.result",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Tools/House Arrest HUD/Create HUD Scene and Prefabs")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new Exception("Stop Play mode before generating the HUD.");
            if(File.Exists(ScenePath)||File.Exists(Root+"Prefabs/HUD.prefab"))throw new Exception("HUD already exists. Edit its saved hierarchy; generation will not overwrite it.");
            AssetDatabase.Refresh();
            foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{Root+"Art"}))
            {
                var t=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));t.textureType=TextureImporterType.Default;t.mipmapEnabled=false;t.alphaIsTransparency=true;t.npotScale=TextureImporterNPOTScale.None;t.textureCompression=TextureImporterCompression.Uncompressed;t.maxTextureSize=4096;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Point;t.SaveAndReimport();
            }
            var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var camera=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";var cam=camera.GetComponent<Camera>();cam.orthographic=true;cam.orthographicSize=5;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color32(28,25,33,255);camera.transform.position=new Vector3(0,0,-10);
            var root=new GameObject("HUD_Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;scaler.matchWidthOrHeight=.5f;
            var controller=root.AddComponent<HUDController>();var preview=root.AddComponent<HUDPreviewData>();controller.preview=preview;preview.Configure(controller);preview.usePreviewData=true;
            controller.characters=new[]{"Alex","Leo","Mia","Nina"}.Select(n=>AssetDatabase.LoadAssetAtPath<CharacterData>("Assets/MenuUI/Data/Characters/"+n+".asset")).ToArray();
            controller.agilityIcon=Tex("agility_icon");controller.fullHeart=Tex("heart_full");controller.emptyHeart=Tex("heart_empty");
            var effects=Stretch("ScreenEffects",root.transform);
            controller.hidingOverlay=Art("Hiding_Vignette",effects,"hiding_vignette",0,0,100,100);Full(controller.hidingOverlay.rectTransform);controller.hidingOverlay.color=new Color(1,1,1,0);
            controller.detectedOverlay=Art("Detection_RedOverlay",effects,"detected_vignette",0,0,100,100);Full(controller.detectedOverlay.rectTransform);controller.detectedOverlay.color=new Color(1,1,1,0);
            var hud=Stretch("HUD_Root",root.transform);controller.standardGroup=hud.gameObject.AddComponent<CanvasGroup>();
            var logo=Anchor("Previous House Arrest Logo",hud,new Vector2(0,1),new Vector2(0,1),new Vector2(24,-16),new Vector2(200,108));
            var logoImage=logo.gameObject.AddComponent<RawImage>();logoImage.texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MenuUI/Art/Branding/game_logo.png");logoImage.raycastTarget=false;
            var objective=Anchor("TopLeft_Objective",hud,new Vector2(0,1),new Vector2(0,1),new Vector2(236,-24),new Vector2(570,140));controller.objectivePanel=objective;
            Art("Objective_Background",objective,"level_panel",0,0,502,76).uvRect=new Rect(82f/2172,230f/724,2002f/2172,305f/724);
            controller.levelBadge=Label("LevelBadge_Text",objective,"L1",78,17,62,48,25,Cream);
            controller.levelName=Label("LevelName_Text",objective,"The Bedroom Breakout",151,17,304,48,25,Cream,TextAnchor.MiddleLeft);Fit(controller.levelName,19,25);
            var collapse=Art("Collapse_Button",objective,"blank_keycap",510,16,40,40);controller.collapseButton=Button(collapse);controller.collapseLabel=Label("Collapse_Icon",collapse.transform,"v",0,-3,40,40,32,Brown);
            var body=Rect("Objective_Body",objective,26,69,518,49);controller.objectiveBody=body.gameObject;
            Art("Target_Icon",body,"objective_target_icon",0,5,32,32);controller.objective=Label("Objective_Text",body,"Objective: Escape the bedroom.",42,0,468,43,21,Brown,TextAnchor.MiddleLeft);Fit(controller.objective,16,21);
            var timer=Anchor("TopRight_Timer",hud,new Vector2(1,1),new Vector2(1,1),new Vector2(-24,-24),new Vector2(390,112));
            Art("Timer_Background",timer,"party_countdown_panel",-42,24,278,58).uvRect=new Rect(156f/2172,204f/724,1864f/2172,370f/724);
            Label("Party_Label",timer,"Party Countdown",8,40,132,36,15,Cream).verticalOverflow=VerticalWrapMode.Overflow;
            controller.countdown=Label("PartyTimer_Text",timer,"03:00",141,34,79,48,30,Cream);
            controller.countdown.verticalOverflow=VerticalWrapMode.Overflow;
            var pause=Art("Pause_Button",timer,"pause_button_selected",302,11,78,84);controller.pauseButton=Button(pause);var pv=pause.gameObject.AddComponent<HUDButtonVisual>();pv.normal=pv.pressed=Tex("pause_button_selected");pause.color=pv.normalColor;
            // Reuse the approved blue frame with a cream pause icon; no pause menu or time-scale changes.
            var footer=Anchor("Bottom_Bar",hud,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,24),new Vector2(1872,174));Art("Footer_Background",footer,"blank_long_panel",0,0,1872,174);
            var character=Anchor("BottomLeft_Character",hud,new Vector2(0,0),new Vector2(0,0),new Vector2(44,43),new Vector2(564,134));controller.characterPanel=character.gameObject;
            var frame=Art("Portrait_Frame",character,"blank_portrait_frame",0,0,124,132);
            controller.portrait=TextureArt("Character_Portrait",frame.transform,controller.characters[0].detailPortrait,13,16,98,98);controller.portrait.uvRect=controller.characters[0].detailPortraitUV;
            controller.characterName=Label("CharacterName_Text",character,"Alex",144,9,200,42,30,Brown,TextAnchor.MiddleLeft);
            Art("Trait_Background",character,"blank_ability_label",140,65,218,42);
            controller.traitIcon=TextureArt("Trait_Icon",character,controller.characters[0].traitIcon,149,70,29,29);
            controller.traitLabel=Label("Trait_Text",character,"Lock Trick ×1",184,66,165,39,30,Cream,TextAnchor.MiddleLeft);Fit(controller.traitLabel,13,30);
            var strikes=Rect("Strike_Container",character,385,13,173,108);controller.strikeLabel=Label("Strikes_Label",strikes,"Chances",0,1,173,33,30,Brown);controller.strikeLabel.verticalOverflow=VerticalWrapMode.Overflow;
            controller.hearts=new RawImage[4];for(int i=0;i<4;i++)controller.hearts[i]=Art("Strike_0"+(i+1),strikes,"heart_full",i*43,45,39,38);
            var centre=Anchor("BottomCenter_Interaction",hud,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,43),new Vector2(690,134));
            var prompt=Rect("Interaction_Prompt",centre,0,31,310,82);controller.interactionPrompt=prompt.gameObject;
            Art("Prompt_Background",prompt,"blank_blue_button",0,0,310,82);Art("Key_Background",prompt,"blank_keycap",25,18,43,43);Label("Key_Text",prompt,"E",25,18,43,43,25,Brown);
            controller.interactionAction=Label("Action_Text",prompt,"Open Door",82,13,204,53,30,Cream,TextAnchor.MiddleLeft);Fit(controller.interactionAction,16,30);
            var item=Rect("SelectedItem_Container",centre,328,31,342,82);controller.selectedItemPanel=item.gameObject;Art("SelectedItem_Background",item,"interaction_plain",0,0,342,82);
            controller.selectedItemIcon=Art("Item_Icon",item,"door_key_icon",17,16,47,47);controller.selectedItemName=Label("ItemName_Text",item,"",77,13,194,54,21,Brown,TextAnchor.MiddleLeft);Fit(controller.selectedItemName,14,21);controller.selectedItemQuantity=Label("ItemQuantity_Text",item,"",274,13,47,54,20,Brown);item.gameObject.SetActive(false);
            var inventory=Anchor("BottomRight_Inventory",hud,new Vector2(1,0),new Vector2(1,0),new Vector2(-44,43),new Vector2(520,134));
            Art("Backpack_Icon",inventory,"backpack_icon",24,1,43,44);controller.inventoryCount=Label("InventoryCount_Text",inventory,"Inventory 0/4",78,2,416,38,30,Brown,TextAnchor.MiddleLeft);controller.inventoryCount.verticalOverflow=VerticalWrapMode.Overflow;
            var row=Rect("Inventory_Slots",inventory,78,52,414,64);controller.slots=new HUDItemSlot[6];
            for(int i=0;i<6;i++)
            {
                var slot=Art("Slot_0"+(i+1),row,"inventory_slot_normal",i*68,0,61,61);var view=slot.gameObject.AddComponent<HUDItemSlot>();view.background=slot;view.button=Button(slot);view.normalTexture=Tex("inventory_slot_normal");view.selectedTexture=Tex("inventory_slot_selected");view.itemIcon=Art("Item_Icon",slot.transform,"door_key_icon",12,10,36,36);view.itemIcon.enabled=false;view.quantity=Label("Quantity_Text",slot.transform,"",28,33,29,24,15,Brown);controller.slots[i]=view;slot.gameObject.SetActive(i<4);
            }
            var note=Anchor("Notification_Panel",hud,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-190),new Vector2(480,88));
            Art("Notification_Background",note,"blank_long_panel",0,0,480,88);var notification=note.gameObject.AddComponent<HUDNotification>();notification.group=note.gameObject.AddComponent<CanvasGroup>();notification.group.alpha=0;notification.group.blocksRaycasts=false;notification.icon=Art("Notification_Icon",note,"warning_icon",24,23,40,40);notification.icon.enabled=false;notification.message=Label("Notification_Text",note,"",76,14,374,59,23,Brown,TextAnchor.MiddleLeft);Fit(notification.message,18,23);controller.notification=notification;
            // The reusable suspicion view is world-space and independent of a player object.
            var meterRoot=CreateSuspicionPrefab();
            var meter=(GameObject)PrefabUtility.InstantiatePrefab(meterRoot,scene);meter.name="SuspicionMeter_Preview";meter.transform.position=new Vector3(0,2.4f,0);
            controller.suspicionMeter=meter.GetComponent<SuspicionMeter>();controller.suspicionMeter.usePreviewData=false;controller.suspicionMeter.SetVisible(false);
            controller.ApplyPreviewData(preview);
            // The reusable HUD defaults to live-data mode, never silently shipping preview values.
            preview.usePreviewData=false;var sceneMeter=controller.suspicionMeter;controller.suspicionMeter=null;
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/HUD.prefab");
            preview.usePreviewData=true;controller.suspicionMeter=sceneMeter;controller.ApplyPreviewData(preview);
            var events=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            EditorSceneManager.SaveScene(scene,ScenePath);EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(previous);AssetDatabase.SaveAssets();Verify();
        }
        static GameObject CreateSuspicionPrefab()
        {
            var root=new GameObject("SuspicionMeter",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup),typeof(SuspicionMeter));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=20;
            var r=root.GetComponent<RectTransform>();r.sizeDelta=new Vector2(300,90);r.localScale=Vector3.one*.008f;
            var meter=root.GetComponent<SuspicionMeter>();meter.group=root.GetComponent<CanvasGroup>();meter.group.blocksRaycasts=false;
            Art("Suspicion_Label_Background",root.transform,"alertness_label",15,0,270,49);Label("Suspicion_Label",root.transform,"Suspicion",77,5,198,35,22,Cream);
            meter.frame=Art("Meter_Frame",root.transform,"alertness_bar",0,48,300,48);
            // Blank track covers the supplied baked sample fill. The live Image holds the actual value.
            Art("Empty_Track",root.transform,"alertness_empty_track",10,58,280,28);
            var fill=Rect("Meter_Fill",root.transform,16,64,268,15).gameObject.AddComponent<Image>();fill.raycastTarget=false;fill.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;fill.fillOrigin=0;meter.fill=fill;
            meter.usePreviewData=true;meter.previewVisible=true;meter.previewSuspicion=0;meter.UpdateSuspicionMeter(0);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/SuspicionMeter.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;
        }
        [MenuItem("Tools/House Arrest HUD/Open HUD Development Scene")]
        public static void Open()
        {
            if(EditorApplication.isPlaying)throw new Exception("Stop Play mode before opening the editable HUD scene.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new Exception("Save your open scene before opening HUD; unsaved work is preserved.");
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            Selection.activeGameObject=UnityEngine.Object.FindFirstObjectByType<HUDController>()?.gameObject;
        }
        static Texture2D Tex(string name)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/"+name+".png");
        static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
        static RectTransform Anchor(string name,Transform parent,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size)
        {var r=Rect(name,parent,0,0,size.x,size.y);r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=position;return r;}
        static RectTransform Stretch(string name,Transform parent){var r=Rect(name,parent,0,0,0,0);Full(r);return r;}
        static void Full(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        static RawImage Art(string name,Transform parent,string file,float x,float y,float w,float h)=>TextureArt(name,parent,Tex(file),x,y,w,h);
        static RawImage TextureArt(string name,Transform parent,Texture image,float x,float y,float w,float h){var r=Rect(name,parent,x,y,w,h).gameObject.AddComponent<RawImage>();r.texture=image;r.raycastTarget=false;return r;}
        static Text Label(string name,Transform parent,string text,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FusionPixel/fusion-pixel-12px-proportional-zh_hans.ttf");t.fontSize=size;t.text=text;t.color=color;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;}
        static void Fit(Text t,int min,int max){t.resizeTextMinSize=min;t.resizeTextMaxSize=max;t.resizeTextForBestFit=true;}
        static Button Button(RawImage image){image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;b.transition=Selectable.Transition.None;return b;}
        public static void Verify() { VerifyAssets(); }
        static void VerifyAssets()
        {
            if(!File.Exists(ScenePath))throw new Exception("HUD scene missing.");
            var root=PrefabUtility.LoadPrefabContents(Root+"Prefabs/HUD.prefab");
            try
            {
                if(root.GetComponentInChildren<Camera>(true)!=null || root.GetComponentInChildren<EventSystem>(true)!=null || root.GetComponentInChildren<AudioListener>(true)!=null)throw new Exception("HUD prefab must not contain a camera, EventSystem or AudioListener.");
                var hud=root.GetComponent<HUDController>();if(hud.hearts.Length!=4 || hud.slots.Length!=6)throw new Exception("HUD must contain four hearts and six slots.");if(root.GetComponent<HUDLayout>()==null)throw new Exception("HUD layout component missing.");
                if(root.GetComponent<HUDPreviewData>().usePreviewData)throw new Exception("Reusable prefab must default to live data.");
                var previous=GameSession.selectedCharacter;
                try
                {
                    var preview=root.GetComponent<HUDPreviewData>();preview.usePreviewData=true;
                    for(int i=0;i<4;i++)
                    {
                        preview.previewCharacter=(HUDPreviewData.Character)i;preview.previewRemainingStrikes=4;hud.ApplyPreviewData(preview);
                        if(hud.InventoryCapacity!=(i==3?6:4)||hud.MaximumStrikes!=(i==1?4:3)||hud.DisplayedCharacter!=hud.characters[i])throw new Exception("Character capacity or portrait mismatch: index="+i+", capacity="+hud.InventoryCapacity+", strikes="+hud.MaximumStrikes+", data="+(hud.characters[i]==null?"NULL":hud.characters[i].id));
                        preview.previewTraitAvailable=false;hud.ApplyPreviewData(preview);if(i==0 && !hud.traitLabel.text.EndsWith("×0"))throw new Exception("Used Alex trait missing.");preview.previewTraitAvailable=true;
                    }
                    hud.UpdateStrikeDisplay(2,3);if(hud.hearts[2].texture!=hud.emptyHeart)throw new Exception("Lost strike not empty.");hud.ResetStrikeDisplay();if(hud.hearts[2].texture!=hud.fullHeart)throw new Exception("Strike reset failed.");
                    hud.SetObjectiveExpanded(false);if(hud.objectiveBody.activeSelf||!hud.levelName.gameObject.activeSelf)throw new Exception("Collapse hid the level name.");hud.SetObjectiveExpanded(true);
                    if(HUDController.FormatPartyTime(10740)!="02:59"||HUDController.FormatPartyTime(-1)!="00:00")throw new Exception("HH:MM formatting failed.");
                    var item=new HUDItemData{itemName="Door Key",itemIcon=Tex("door_key_icon"),quantity=2};hud.UpdateInventoryDisplay(new[]{item},4,0);if(!hud.selectedItemPanel.activeSelf || (hud.inventoryCount != null && hud.inventoryCount.text!="Inventory 1/4"))throw new Exception("Inventory preview failed.");hud.UpdateInventoryDisplay(Array.Empty<HUDItemData>(),4,0);if(hud.selectedItemPanel.activeSelf)throw new Exception("Empty selected slot not cleared.");
                    hud.ShowInteractionPrompt("Open Door");hud.SetHidingState(true);hud.SetPausedState(true);if(hud.interactionPrompt.activeSelf)throw new Exception("Paused prompt visible.");hud.SetPausedState(false);if(!Mathf.Approximately(hud.standardGroup.alpha,.5f))throw new Exception("Hiding not restored after pause.");hud.SetCutsceneState(true);if(hud.standardGroup.alpha!=0)throw new Exception("Cutscene HUD visible.");hud.SetCutsceneState(false);
                    preview.usePreviewData=false;GameSession.selectedCharacter=hud.characters[3];hud.InitializeHUD();if(hud.DisplayedCharacter!=hud.characters[3]||hud.InventoryCapacity!=0||hud.selectedItemPanel.activeSelf)throw new Exception("Production mode used preview inventory or lost session character.");GameSession.selectedCharacter=null;hud.InitializeHUD();if(hud.characterPanel.activeSelf)throw new Exception("Production mode silently used fallback character.");
                }
                finally{GameSession.selectedCharacter=previous;}
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            File.WriteAllText("Temp/HUDUI.verify.result","PASS: four characters, traits, 3/4 strikes, 4/6 slots, HH:MM, objective collapse, inventory clearing, state restoration, session character, preview/live separation, clean prefab dependencies.");
        }
        public static void VerifyRuntime()
        {
            if(!EditorApplication.isPlaying)throw new Exception("Enter Play mode in HUD first.");
            var hud=UnityEngine.Object.FindFirstObjectByType<HUDController>();if(hud==null)throw new Exception("Open HUD scene first.");
            bool requested=false;float timeScale=Time.timeScale;hud.pauseRequested.AddListener(()=>requested=true);hud.pauseButton.onClick.Invoke();if(!requested||Time.timeScale!=timeScale)throw new Exception("Pause must request integration without changing time scale.");
            hud.collapseButton.onClick.Invoke();if(hud.IsObjectiveExpanded)throw new Exception("Collapse button listener missing.");hud.collapseButton.onClick.Invoke();
            hud.PlayDetectionEffect();hud.PlayStrikeLostEffect(0);hud.ShowNotification("Item collected.",.5f);
            File.WriteAllText("Temp/HUDUI.runtime.result","PASS: independent HUD runs without gameplay; pause request leaves time scale unchanged; collapse button works; notification/detection/strike animations invoked.");
        }
        static void Capture(string path)
        {
            if(!EditorApplication.isPlaying)throw new Exception("Capture requires Play mode.");
            var hud=UnityEngine.Object.FindFirstObjectByType<HUDController>();if(hud==null)throw new Exception("Open HUD first.");
            EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();hud.StartCoroutine(CaptureFrame(path));
        }
        static IEnumerator CaptureFrame(string path){yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(path);}
    }
}
