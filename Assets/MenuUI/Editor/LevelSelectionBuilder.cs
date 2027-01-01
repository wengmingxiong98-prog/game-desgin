using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace HouseArrest.MenuUI.Editor
{
 public static class LevelSelectionBuilder
 {
  const string Root="Assets/MenuUI/";
  static readonly Color Cream=new Color32(255,232,185,255), Brown=new Color32(63,26,17,255);
  static Texture2D Tex(string path)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/"+path);
  [MenuItem("Tools/House Arrest Menu/Create Level Selection")]
  public static void Build()
  {
   const string path=Root+"Scenes/LevelSelection.unity";
   if(EditorApplication.isPlaying||File.Exists(path))throw new Exception("Stop Play mode; existing level scene will not be overwritten.");
   foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{Root+"Art/LevelSelection"}))
   {
    var t=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
    t.textureType=TextureImporterType.Default;t.alphaIsTransparency=true;t.mipmapEnabled=false;t.npotScale=TextureImporterNPOTScale.None;
    t.maxTextureSize=4096;t.textureCompression=TextureImporterCompression.Uncompressed;t.wrapMode=TextureWrapMode.Clamp;t.SaveAndReimport();
   }
   var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
   var cam=new GameObject("Level Selection Camera",typeof(Camera),typeof(AudioListener));cam.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;cam.GetComponent<Camera>().backgroundColor=Color.black;cam.GetComponent<Camera>().cullingMask=0;
   var root=new GameObject("LevelSelection",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
   var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(837,470);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
   var black=Rect("Letterbox",root.transform,0,0,0,0);black.anchorMin=Vector2.zero;black.anchorMax=Vector2.one;black.offsetMin=black.offsetMax=Vector2.zero;black.gameObject.AddComponent<Image>().color=Color.black;
   var design=Rect("Level Selection Layout (1920 x 1080)",root.transform,0,0,1674,940);design.anchorMin=design.anchorMax=design.pivot=new Vector2(.5f,.5f);design.anchoredPosition=Vector2.zero;design.gameObject.AddComponent<RectMask2D>();
   Art("Living Room Background",design,"LevelSelection/00_Living_Room_Background.png",0,0,1674,940);
   var header=Rect("Header",design,0,0,1674,140);
   var back=Red("BACK",header,50,28,245,87);Art("Back Arrow",back.transform,"CharacterSelection/Back/back_arrow.png",18,20,60,48);Label("Back Label",back.transform,"BACK",82,8,145,68,22,Cream);
   var title=Art("Title Plaque",header,"CharacterSelection/01_Empty_Title_Plaque.png",425,20,805,101);title.uvRect=new Rect(80f/2172,174f/724,2014f/2172,360f/724);
   var flag=Art("Flag Icon",header,"LevelSelection/gold_flag.png",519,38,64,58);flag.uvRect=new Rect(305f/1254,391f/1254,616f/1254,558f/1254);Label("Title",header,"SELECT LEVEL",602,27,550,85,25,Brown);
   Art("House Arrest Logo",header,"Branding/game_logo.png",1375,8,257,134);
   var main=Rect("Levels",design,0,0,1674,730);Art("Main Panel",main,"LevelSelection/32_blank_main_panel.png",146,130,1382,590);
   string[] names={"Bedroom Breakout","House Lockdown","One Step Ahead","The Facility Breakout"},files={"bedroom_breakout","house_lockdown","one_step_ahead","facility_breakout"};
   var cards=new LevelSelectionController.LevelCard[names.Length];
   for(int i=0;i<cards.Length;i++)
   {
    var frame=Art("Level "+(i+1)+" Card",main,"LevelSelection/"+(i==0?"30_blank_level_card_selected.png":"31_blank_level_card_locked.png"),168+i*338,150,336,540);var select=Button(frame);
    Art("Level Name Plaque",frame.transform,"CharacterSelection/09_Nameplate.png",43,24,334,102);
    Label("Level Number",frame.transform,"LEVEL 0"+(i+1),50,30,320,46,22,Cream);Label("Level Subtitle",frame.transform,names[i],35,79,350,35,13,Cream);
    string unlocked="LevelSelection/09_"+(i+1)+"_"+files[i]+"_unlocked.png",locked="LevelSelection/10_"+(i+1)+"_"+files[i]+"_locked.png";
    bool facility=i==3;
    if(facility)unlocked=locked="LevelSelection/facility_breakout_reference.png";
    var preview=Art("Room Preview",frame.transform,i==0?unlocked:locked,34,132,352,214);
    if(facility)preview.uvRect=new Rect(1201f/1672,439f/941,292f/1672,213f/941);
    var status=Label("Level Status",frame.transform,i==0?"Available":"Locked",32,359,184,50,18,Brown);
    var stars=new RawImage[3];for(int j=0;j<3;j++)stars[j]=Art("Star "+(j+1),frame.transform,"LevelSelection/18_empty_star.png",226+j*49,363,47,48);
    var start=Blue("START",frame.transform,32,428,356,82);Label("Play Icon",start.transform,"\u25b6",17,7,55,65,23,Cream);Label("Start Label",start.transform,"START",76,4,251,69,22,Cream);
    var lockedButton=Art("LOCKED",frame.transform,"LevelSelection/22_locked_button.png",26,426,368,84);start.gameObject.SetActive(i==0);lockedButton.gameObject.SetActive(i!=0);select.interactable=i==0;
    foreach(var child in frame.GetComponentsInChildren<RectTransform>(true))
    {
     if(child==frame.rectTransform)continue;
     child.anchoredPosition=new Vector2(child.anchoredPosition.x*.8f,child.anchoredPosition.y);
     child.sizeDelta=new Vector2(child.sizeDelta.x*.8f,child.sizeDelta.y);
     if(child.TryGetComponent<Text>(out var label))label.fontSize=Mathf.RoundToInt(label.fontSize*.8f);
    }
    cards[i]=new LevelSelectionController.LevelCard{selectButton=select,startButton=start,frame=frame,preview=preview,lockedButton=lockedButton.gameObject,status=status,stars=stars,unlockedPreview=Tex(unlocked),lockedPreview=Tex(locked)};
   }
   var footer=Rect("Current Character",design,0,0,1674,940);FooterArt("Character Panel",footer,"character_panel",78,737,1518,178,new Rect(20f/2172,214f/724,2132f/2172,332f/724));
   FooterArt("Portrait Frame",footer,"portrait_frame",147,752,147,147,new Rect(148f/1254,147f/1254,958f/1254,960f/1254));
   var alex=AssetDatabase.LoadAssetAtPath<CharacterData>(Root+"Data/Characters/Alex.asset");
   var portrait=ArtTexture("Current Portrait",footer,alex.detailPortrait,160,765,121,121);portrait.uvRect=alex.detailPortraitUV;
   FooterArt("Current Character Plaque",footer,"character_label",343,756,328,42,new Rect(106f/2172,186f/724,1960f/2172,375f/724));FooterArt("People Icon",footer,"people",365,762,38,31,new Rect(259f/1254,328f/1254,737f/1254,573f/1254));Label("Current Character Label",footer,"Current Character",407,756,251,42,13,Cream);
   var name=Label("Character Name",footer,"Alex - The Troublemaker",350,799,750,45,20,Brown,TextAnchor.MiddleLeft);
   var icon=ArtTexture("Ability Icon",footer,alex.traitIcon,355,850,40,40);var ability=Label("Character Ability",footer,alex.traitDescription,410,842,689,56,12,Brown,TextAnchor.MiddleLeft);ability.horizontalOverflow=HorizontalWrapMode.Wrap;
   var change=Blue("Change Character",footer,1150,784,388,85);FooterArt("Change Character Icon",change.transform,"change_character",24,21,46,47,new Rect(213f/1254,190f/1254,828f/1254,877f/1254));Label("Change Character Label",change.transform,"Change Character",81,10,285,66,15,Cream);
   var notice=Label("Navigation Hint",design,"",400,692,873,32,10,Cream);
   root.AddComponent<LevelSelectionController>().Configure(cards,Tex("LevelSelection/29_blank_level_card_normal.png"),Tex("LevelSelection/30_blank_level_card_selected.png"),Tex("LevelSelection/31_blank_level_card_locked.png"),Tex("LevelSelection/16_gold_star.png"),Tex("LevelSelection/18_empty_star.png"),back,change,alex,name,ability,notice,portrait,icon);
   new GameObject("Level Selection EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
   PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/LevelSelection.prefab");EditorSceneManager.SaveScene(scene,path);EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(previous);AssetDatabase.SaveAssets();
  }
  public static void VerifyRuntime()
  {
   var controller=UnityEngine.Object.FindFirstObjectByType<LevelSelectionController>();
   if(controller==null)throw new Exception("Open LevelSelection in Play mode first.");
   for(int i=0;i<4;i++)
   {
    var frame=controller.transform.Find("Level Selection Layout (1920 x 1080)/Levels/Level "+(i+1)+" Card");
    bool unlocked=LevelProgress.IsUnlocked(i+1);
    if(frame.GetComponent<Button>().interactable!=unlocked || frame.Find("LOCKED").gameObject.activeSelf==unlocked || frame.Find("START").gameObject.activeSelf!=unlocked)throw new Exception("Lock state mismatch for level "+(i+1));
    if(!unlocked){int previous=controller.SelectedLevel;controller.PressStart(i);if(controller.SelectedLevel!=previous)throw new Exception("Locked level accepted Start.");}
   }
   var expected=GameSession.selectedCharacter;
   controller.PressStart(0);
   if(SceneManager.GetActiveScene().name!="LevelSelection" || GameSession.selectedCharacter!=expected)throw new Exception("Unconnected Start changed scene or session.");
   File.WriteAllText("Temp/LevelSelectionTest.result","PASS: lock controls, locked Start rejection, unconnected Start, selected character retained.");
  }
  public static void Capture(string path)
  {
   var controller=UnityEngine.Object.FindFirstObjectByType<LevelSelectionController>();
   EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
   controller.StartCoroutine(CaptureFrame(path));
  }
  static System.Collections.IEnumerator CaptureFrame(string path){yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(path);}
  static RawImage FooterArt(string name,Transform parent,string file,float x,float y,float w,float h,Rect uv){var image=Art(name,parent,"LevelSelection/CurrentCharacter/"+file+".png",x,y,w,h);image.uvRect=uv;return image;}
  static Button Red(string name,Transform parent,float x,float y,float w,float h){var image=Art(name,parent,"CharacterSelection/Back/back_normal.png",x,y,w,h);var button=Button(image);image.gameObject.AddComponent<ConfirmButtonVisual>().Configure(image.texture,Tex("CharacterSelection/Back/back_pressed.png"),true);return button;}
  static Button Blue(string name,Transform parent,float x,float y,float w,float h){var image=Art(name,parent,"Buttons/normal_button.png",x,y,w,h);var button=Button(image);image.gameObject.AddComponent<ConfirmButtonVisual>().Configure(image.texture,Tex("Buttons/selected_button.png"));return button;}
  static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h){var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x/2,-y/2);r.sizeDelta=new Vector2(w/2,h/2);return r;}
  static RawImage Art(string name,Transform parent,string path,float x,float y,float w,float h)=>ArtTexture(name,parent,Tex(path),x,y,w,h);
  static RawImage ArtTexture(string name,Transform parent,Texture texture,float x,float y,float w,float h){var image=Rect(name,parent,x,y,w,h).gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;return image;}
  static Button Button(RawImage image){image.raycastTarget=true;var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;button.transition=Selectable.Transition.None;return button;}
  static Text Label(string name,Transform parent,string text,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter){var label=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();label.font=AssetDatabase.LoadAssetAtPath<Font>(Root+"Fonts/NotoSans-Bold.ttf");label.text=text;label.fontSize=size;label.color=color;label.alignment=align;label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Overflow;label.verticalOverflow=VerticalWrapMode.Overflow;return label;}
 }
}
