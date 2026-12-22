using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HouseArrest.MenuUI.Editor
{
    public static class CharacterSelectionBuilder
    {
        private const string Root = "Assets/MenuUI/";
        private const string ArtRoot = Root + "Art/CharacterSelection/";
        private const string ScenePath = Root + "Scenes/CharacterSelection.unity";
        private const string PrefabPath = Root + "Prefabs/CharacterSelection.prefab";
        private static readonly Color Cream = new Color32(255,232,185,255);
        private static readonly Color Brown = new Color32(63,26,17,255);
        private static bool allowRebuild;

        [MenuItem("Tools/House Arrest Menu/Refresh Character Selection Layout")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlaying) throw new Exception("Stop Play mode before refreshing the layout.");
            for (int i=0;i<SceneManager.sceneCount;i++)
                if (SceneManager.GetSceneAt(i).path == ScenePath)
                    throw new Exception("Close the CharacterSelection scene before refreshing it; its editable data assets are preserved.");
            allowRebuild=true;
            try { Build(); }
            finally { allowRebuild=false; }
        }

        [MenuItem("Tools/House Arrest Menu/Create Character Selection")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            if (!allowRebuild && (File.Exists(ScenePath) || File.Exists(PrefabPath))) throw new InvalidOperationException("Character selection already exists; edit its saved hierarchy.");
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{ArtRoot.TrimEnd('/')}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=path.Contains("/Characters/Selection/") ? TextureImporterType.Sprite : TextureImporterType.Default;
                if (importer.textureType == TextureImporterType.Sprite) { importer.spriteImportMode=SpriteImportMode.Single; importer.spritePixelsPerUnit=100; }
                importer.alphaIsTransparency=true;
                importer.mipmapEnabled=false;
                importer.npotScale=TextureImporterNPOTScale.None;
                importer.maxTextureSize=4096;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.filterMode=FilterMode.Bilinear;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            var data=BuildData();
            Scene previous=SceneManager.GetActiveScene();
            Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var camera=new GameObject("Character Selection Camera",typeof(Camera),typeof(AudioListener));
            camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor=Color.black;
            camera.GetComponent<Camera>().cullingMask=0;

            var root=new GameObject("CharacterSelection",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(837,470);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var black=Rect("Letterbox",root.transform,0,0,0,0);
            black.anchorMin=Vector2.zero;black.anchorMax=Vector2.one;black.offsetMin=black.offsetMax=Vector2.zero;
            black.gameObject.AddComponent<Image>().color=Color.black;
            var design=Rect("Character Selection Layout (1920 x 1080)",root.transform,0,0,837,470);
            design.anchorMin=design.anchorMax=design.pivot=new Vector2(.5f,.5f);
            design.anchoredPosition=Vector2.zero;
            design.localScale=Vector3.one;
            design.gameObject.AddComponent<RectMask2D>();
            Art("Living Room Background",design,"00_Living_Room_Background.png",0,0,1674,940);
            var header=Rect("Header",design,0,0,837,110);
            var backArt=Art("BACK",header,"Back/back_normal.png",122,76,250,96);
            var back=Button(backArt);
            backArt.gameObject.AddComponent<ConfirmButtonVisual>().Configure(backArt.texture,AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot+"Back/back_pressed.png"),true);
            Art("Back Arrow",backArt.transform,"Back/back_arrow.png",18,23,65,50);
            Label("Back Label",backArt.transform,"BACK",84,17,143,62,22,Cream);
            var plaque=Art("Title Plaque",header,"01_Empty_Title_Plaque.png",435,72,785,104);
            plaque.uvRect=new Rect(80f/2172,174f/724,2014f/2172,360f/724);
            ArtTexture("Previous People Icon",header,AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/Icons/icon_credits.png"),516,93,82,76);
            Label("Title",header,"CHARACTER SELECTION",600,86,542,73,23,Brown);
            ArtTexture("House Arrest Logo",header,AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/Branding/game_logo.png"),1302,40,270,141);
            Sparkle(header,384,99,39);Sparkle(header,1233,99,39);
            Line(header,"Left Subtitle Rule",346,195,229,3,new Color32(246,195,67,255));
            Line(header,"Right Subtitle Rule",1095,195,238,3,new Color32(246,195,67,255));
            Sparkle(header,590,176,34);Sparkle(header,1044,176,34);
            Label("Subtitle",header,"Select your character.",636,168,389,49,16,Cream);

            var controller=root.AddComponent<CharacterSelectionController>();
            var cardsRoot=Rect("Character Cards",design,0,0,504,360);
            var views=new CharacterSelectionController.CardView[4];
            for(int i=0;i<data.Length;i++)
            {
                float x=190+205*i;
                var glow=Art(data[i].displayName+" Selection Glow",cardsRoot,"06_Selected_Card.png",x-6,228,217,486);
                var frame=Art(data[i].displayName+" Card",cardsRoot,"05_Normal_Card.png",x,249,205,465);
                var button=Button(frame);
                frame.gameObject.AddComponent<CharacterCardSelection>().Configure(controller,i);
                var paper=Art("Paper Inset",frame.transform,"05_Normal_Card.png",18,285,169,155);
                paper.uvRect=new Rect(32f/284,170f/495,220f/284,140f/495);
                float width=230f*data[i].portrait.width/(data[i].portrait.height*.6f);
                var portrait=ArtTexture("Portrait",frame.transform,data[i].portrait,(205-width)/2,26,width,230);
                portrait.uvRect=new Rect(0,.4f,1,.6f);
                Art("Name Plaque",frame.transform,"10_Label_Plaque.png",19,256,170,49);
                Label("Character Name",frame.transform,data[i].displayName.ToUpperInvariant(),18,256,173,48,18,Cream);
                var ability=ArtTexture("Trait Icon",frame.transform,data[i].traitIcon,34,312,32,36);
                if(i==3) ability.uvRect=new Rect(22f/256,46f/256,208f/256,171f/256);
                Label("Trait Name",frame.transform,data[i].traitName,70,311,130,38,9,Brown,TextAnchor.MiddleLeft);
                Dashed(frame.transform,"Card Divider",27,361,154);
                Label("Difficulty Caption",frame.transform,"Difficulty",25,366,155,32,12,Brown);
                for(int star=0;star<5;star++) Art("Difficulty Star "+(star+1),frame.transform,
                    star<data[i].difficultyStars?"13_Filled_Star.png":"14_Empty_Star.png",27+30*star,398,29,29);
                var badge=Art("Selected Check Badge",frame.transform,"12_Selected_Badge.png",128,-22,96,96);
                views[i]=new CharacterSelectionController.CardView {button=button,frame=frame,selectionGlow=glow,badge=badge};
            }

            var details=Rect("Character Details",design,0,0,837,360);
            Art("Detail Paper",details,"07_Detail_Panel.png",1003,214,558,500);
            Art("Name Brush",details,"10_Label_Plaque.png",1038,278,209,78);
            var name=Label("Selected Name",details,"ALEX",1049,280,188,70,24,Cream);
            Line(details,"Archetype Ribbon",1234,303,183,39,new Color32(255,204,78,255));
            var archetype=Label("Archetype",details,"The Troublemaker",1239,303,174,40,9,Brown);
            var photo=Rect("Pinned Portrait",details,1428f/2,264f/2,130f/2,145f/2);
            photo.localRotation=Quaternion.Euler(0,0,-12);
            var photoPaper=photo.gameObject.AddComponent<Image>();photoPaper.color=new Color32(255,243,218,255);photoPaper.raycastTarget=false;
            var photoBorder=photo.gameObject.AddComponent<Outline>();photoBorder.effectColor=Brown;photoBorder.effectDistance=new Vector2(1.5f,-1.5f);
            var detailPortrait=ArtTexture("Detail Portrait",photo,data[0].detailPortrait,8,18,112,106);
            Paperclip(details);
            Badge(details,"Ability Icon Badge",1043,384,72,72);
            var traitIcon=ArtTexture("Selected Trait Icon",details,data[0].traitIcon,1056,395,45,49);
            Badge(details,"Ability Label",1127,376,211,45);
            Label("Special Ability",details,"Special Ability",1135,377,195,43,13,Cream);
            var description=Label("Trait Description",details,data[0].traitDescription,1135,425,377,64,11,Brown,TextAnchor.UpperLeft);
            Dashed(details,"Ability Divider",1046,487,465);
            Badge(details,"Difficulty Icon Badge",1043,501,72,72);
            Art("Difficulty Icon",details,"19_Difficulty_Icon.png",1053,512,52,50);
            Badge(details,"Difficulty Label",1127,509,140,45);
            Label("Difficulty",details,"Difficulty",1134,510,126,43,12,Cream);
            var stars=new RawImage[5];
            for(int i=0;i<stars.Length;i++) stars[i]=Art("Selected Difficulty Star "+(i+1),details,"13_Filled_Star.png",1270+31*i,516,30,30);
            Line(details,"Difficulty Tag Ribbon",1435,514,91,39,new Color32(255,204,78,255));
            var difficulty=Label("Difficulty Tag",details,"(Normal)",1435,514,91,39,10,Brown);
            Dashed(details,"Difficulty Divider",1046,577,465);
            Badge(details,"Playstyle Icon Badge",1043,591,72,72);
            Art("Playstyle Icon",details,"20_Playstyle_Icon.png",1051,598,56,56);
            Badge(details,"Playstyle Label",1127,601,140,45);
            Label("Playstyle",details,"Playstyle",1134,602,126,43,12,Cream);
            var playstyle=Label("Selected Playstyle",details,"Shortcut Specialist",1285,601,237,45,12,Brown,TextAnchor.MiddleLeft);
            Dashed(details,"Playstyle Divider",1046,667,465);

            var footer=Rect("Confirmation",design,0,0,837,470);
            Art("Confirmation Banner",footer,"Confirmation/Blank_Confirmation_Banner.png",258,739,852,100);
            Art("Confirmation Target Icon",footer,"Confirmation/Gold_Target_Icon.png",304,754,66,66);
            Art("Confirmation Arrows",footer,"Confirmation/Gold_Triple_Arrows.png",982,766,63,38);
            Label("Confirmation Instruction",footer,"Confirm your choice and start the game.",395,752,583,65,14,Cream);
            var normalButton=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/Buttons/normal_button.png");
            var selectedButton=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Art/Buttons/selected_button.png");
            var confirmArt=ArtTexture("CONFIRM",footer,normalButton,1050,731,365,113);
            var confirm=Button(confirmArt);
            confirmArt.gameObject.AddComponent<ConfirmButtonVisual>().Configure(normalButton,selectedButton);
            Art("Previous Confirm Checkmark",confirmArt.transform,"Confirmation/White_Checkmark_Icon.png",40,30,68,55);
            Label("Confirm Label",confirmArt.transform,"CONFIRM",133,18,216,73,22,Cream);

            for(int i=0;i<views.Length;i++) views[i].button.navigation=new Navigation {mode=Navigation.Mode.Explicit,
                selectOnLeft=views[(i+3)%4].button,selectOnRight=views[(i+1)%4].button,selectOnUp=back,selectOnDown=confirm};
            back.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnDown=views[0].button,selectOnRight=views[0].button};
            confirm.navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=views[0].button,selectOnLeft=back};
            controller.Configure(data,views,Texture("05_Normal_Card.png"),Texture("06_Selected_Card.png"),name,archetype,description,difficulty,playstyle,
                detailPortrait,traitIcon,stars,Texture("13_Filled_Star.png"),Texture("14_Empty_Star.png"),back,confirm);
            var events=new GameObject("Character Selection EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            events.GetComponent<EventSystem>().firstSelectedGameObject=views[0].button.gameObject;
            PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorSceneManager.CloseScene(scene,true);
            SceneManager.SetActiveScene(previous);
            AssetDatabase.SaveAssets();
            VerifyAssets();
            Debug.Log("Character selection scene, prefab and four CharacterData assets saved. Build Settings unchanged.");
        }

        private static CharacterData[] BuildData()
        {
            if(!AssetDatabase.IsValidFolder(Root+"Data")) AssetDatabase.CreateFolder(Root.TrimEnd('/'),"Data");
            if(!AssetDatabase.IsValidFolder(Root+"Data/Characters")) AssetDatabase.CreateFolder(Root+"Data","Characters");
            string[] names={"Alex","Leo","Mia","Nina"};
            string[] roles={"The Troublemaker","The Optimist","The Sprinter","The Organizer"};
            string[] traits={"Lock Trick","Extra Chance","Agility","Extra Storage"};
            string[] ids={"lock_trick","extra_chance","agility","extra_storage"};
            string[] styles={"Shortcut Specialist","Chance Specialist","High Mobility","Resource Manager"};
            string[] descriptions={"Unlock one basic lock per level\nwithout an item.","Gain one extra chance\nwhen you fail a challenge.",
                "Move faster and avoid pursuers\nmore easily.","Gain two extra inventory slots\nand one extra safe storage slot."};
            string[] icons={"15_Lock_Icon.png","16_Heart_Icon.png","17_Lightning_Icon.png","18_Storage_Icon.png"};
            string[] tags={"Normal","Easy","Hard","Normal"}; int[] stars={3,1,4,3};
            Rect[] bounds={new Rect(55,164,1151,978),new Rect(81,156,1124,974),new Rect(35,185,1191,887),new Rect(110,114,1007,1006)};
            var result=new CharacterData[4];
            for(int i=0;i<4;i++)
            {
                string path=Root+"Data/Characters/"+names[i]+".asset";
                if(File.Exists(path))
                {
                    if(!allowRebuild) throw new Exception("Existing character data will not be overwritten: "+path);
                    result[i]=AssetDatabase.LoadAssetAtPath<CharacterData>(path);
                    continue;
                }
                var data=ScriptableObject.CreateInstance<CharacterData>();
                data.id=names[i].ToLowerInvariant();data.displayName=names[i];data.archetype=roles[i];
                data.traitId=ids[i];data.traitName=traits[i];data.playstyle=styles[i];data.traitDescription=descriptions[i];
                data.difficultyTag=tags[i];data.difficultyStars=stars[i];
                data.maxStrikes=i==1?4:3;data.inventorySlots=i==3?6:4;data.safeBoxSlots=i==3?3:2;
                string portraitPath=ArtRoot+"Characters/Selection/"+names[i]+".png";
                data.portrait=AssetDatabase.LoadAssetAtPath<Texture2D>(portraitPath);
                data.sprite=AssetDatabase.LoadAllAssetsAtPath(portraitPath).OfType<Sprite>().First();
                data.detailPortrait=Texture("Characters/Detail Info/"+names[i]+".png");
                data.detailPortraitUV=new Rect(bounds[i].x/1254,bounds[i].y/1254,bounds[i].width/1254,bounds[i].height/1254);
                data.traitIcon=Texture(icons[i]);
                AssetDatabase.CreateAsset(data,path);result[i]=data;
            }
            return result;
        }

        private static Texture2D Texture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot+path);
        private static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        private static RawImage Art(string name,Transform parent,string path,float x,float y,float w,float h) => ArtTexture(name,parent,Texture(path),x,y,w,h);
        private static RawImage ArtTexture(string name,Transform parent,Texture texture,float x,float y,float w,float h)
        {
            var image=Rect(name,parent,x/2,y/2,w/2,h/2).gameObject.AddComponent<RawImage>();
            image.texture=texture;image.raycastTarget=false;return image;
        }
        private static Button Button(RawImage image)
        {
            image.raycastTarget=true;var button=image.gameObject.AddComponent<Button>();
            button.targetGraphic=image;button.transition=Selectable.Transition.None;return button;
        }
        private static Text Label(string name,Transform parent,string text,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var label=Rect(name,parent,x/2,y/2,w/2,h/2).gameObject.AddComponent<Text>();
            label.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FusionPixel/fusion-pixel-12px-proportional-zh_hans.ttf");
            label.text=text;label.fontSize=size;label.color=color;label.alignment=align;
            label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Overflow;label.verticalOverflow=VerticalWrapMode.Overflow;
            return label;
        }
        private static void Line(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var image=Rect(name,parent,x/2,y/2,w/2,h/2).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
        }
        private static void Dashed(Transform parent,string name,float x,float y,float width)
        {
            var row=Rect(name,parent,x/2,y/2,width/2,1);
            for(float position=0;position<width;position+=14) Line(row,"Dash",position,0,Mathf.Min(10,width-position),2,new Color32(207,139,103,255));
        }
        private static void Sparkle(Transform parent,float x,float y,float size) => Art("Sparkle",parent,"21_Sparkle.png",x,y,size,size);
        private static void Badge(Transform parent,string name,float x,float y,float w,float h) => Art(name,parent,"10_Label_Plaque.png",x,y,w,h);
        private static void Paperclip(Transform parent)
        {
            var clip=Rect("Paperclip",parent,1467f/2,224f/2,15,35);
            clip.localRotation=Quaternion.Euler(0,0,-14);
            foreach(var r in new[]{new Vector4(0,0,4,66),new Vector4(24,0,4,66),new Vector4(0,0,28,4),new Vector4(0,62,28,4),
                new Vector4(8,9,3,47),new Vector4(17,9,3,47),new Vector4(8,53,12,3)})
            {
                var line=Rect("Clip Metal",clip,r.x/2,r.y/2,r.z/2,r.w/2).gameObject.AddComponent<Image>();
                line.color=new Color32(249,178,48,255);line.raycastTarget=false;
                var outline=line.gameObject.AddComponent<Outline>();outline.effectColor=Brown;outline.effectDistance=new Vector2(.6f,-.6f);
            }
        }

        [MenuItem("Tools/House Arrest Menu/Verify Character Selection")]
        public static void VerifyAssets()
        {
            string[] names={"Alex","Leo","Mia","Nina"};
            foreach(var name in names)
            {
                var data=AssetDatabase.LoadAssetAtPath<CharacterData>(Root+"Data/Characters/"+name+".asset");
                if(data==null || data.portrait==null || data.sprite==null || data.detailPortrait==null) throw new Exception("Missing data/art: "+name);
                if(data.maxStrikes!=(name=="Leo"?4:3) || data.inventorySlots!=(name=="Nina"?6:4) || data.safeBoxSlots!=(name=="Nina"?3:2))
                    throw new Exception("Incorrect character stats: "+name);
            }
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var controller=root.GetComponent<CharacterSelectionController>();
                for(int i=0;i<4;i++)
                {
                    controller.SelectCharacter(i,false);
                    if(controller.SelectedCharacter.displayName!=names[i] || controller.DisplayedName!=names[i].ToUpperInvariant()
                        || controller.DisplayedDescription!=controller.SelectedCharacter.traitDescription)
                        throw new Exception("Selection detail panel mismatch for "+names[i]);
                }
                if(root.GetComponentsInChildren<Button>().Length!=6) throw new Exception("Expected 4 cards, Back and Confirm.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("Character data stats, portraits, sprites, four detail panels and six buttons verified.");
        }

        public static void VerifyRuntime()
        {
            if(!EditorApplication.isPlaying) throw new Exception("Enter Play mode first.");
            var controller=UnityEngine.Object.FindFirstObjectByType<CharacterSelectionController>();
            if(controller==null) throw new Exception("Open CharacterSelection first.");
            for(int i=0;i<4;i++)
            {
                var button=controller.transform.Find("Character Selection Layout (1920 x 1080)/Character Cards/"+new[]{"Alex","Leo","Mia","Nina"}[i]+" Card").GetComponent<Button>();
                EventSystem.current.SetSelectedGameObject(button.gameObject);button.onClick.Invoke();
                if(controller.SelectedCharacter.id!=new[]{"alex","leo","mia","nina"}[i]) throw new Exception("Card click did not update info.");
            }
            var expected=controller.SelectedCharacter;
            bool sawLoading=false;var observed=new HashSet<int>();double deadline=EditorApplication.timeSinceStartup+90;
            var confirm=controller.transform.Find("Character Selection Layout (1920 x 1080)/Confirmation/CONFIRM").GetComponent<ConfirmButtonVisual>();
            if(confirm==null || confirm.GetComponent<RawImage>().texture.name!="normal_button") throw new Exception("Confirm must start with the normal button.");
            confirm.GetComponent<Button>().onClick.Invoke();
            if(confirm.GetComponent<RawImage>().texture.name!="selected_button") throw new Exception("Confirm must turn light blue on click.");
            if(GameSession.selectedCharacter!=expected) throw new Exception("Confirm did not set GameSession.selectedCharacter.");
            void Poll()
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if(SceneManager.GetActiveScene().name=="Loading")
                {
                    sawLoading=true;
                    var loading=UnityEngine.Object.FindFirstObjectByType<LoadingScreenController>();
                    if(loading!=null) observed.Add(loading.FilledSegments);
                }
                if(SceneManager.GetActiveScene().name=="LevelSelection")
                {
                    EditorApplication.update-=Poll;
                    bool passed=sawLoading && GameSession.selectedCharacter==expected && Enumerable.Range(1,11).All(observed.Contains);
                    File.WriteAllText("Temp/CharacterSelectionTest.result",passed?"PASS: all 4 card clicks, dynamic info, Nina stats, Confirm -> Loading -> LevelSelection; GameSession character retained.":"FAIL: loading steps or session retention.");
                    EditorApplication.isPlaying=false;
                }
                else if(EditorApplication.timeSinceStartup>deadline)
                {
                    EditorApplication.update-=Poll;
                    File.WriteAllText("Temp/CharacterSelectionTest.result","FAIL: flow timeout. Active="+SceneManager.GetActiveScene().name);
                }
            }
            EditorApplication.update+=Poll;
        }

        public static void VerifyBack()
        {
            var controller=UnityEngine.Object.FindFirstObjectByType<CharacterSelectionController>();
            controller.transform.Find("Character Selection Layout (1920 x 1080)/Header/BACK").GetComponent<Button>().onClick.Invoke();
            double deadline=EditorApplication.timeSinceStartup+45;
            void Poll()
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if(SceneManager.GetActiveScene().name=="MainMenu")
                {
                    EditorApplication.update-=Poll;
                    File.WriteAllText("Temp/CharacterBackTest.result","PASS: Back button returned to MainMenu.");
                }
                else if(EditorApplication.timeSinceStartup>deadline)
                {
                    EditorApplication.update-=Poll;
                    File.WriteAllText("Temp/CharacterBackTest.result","FAIL: Back timed out.");
                }
            }
            EditorApplication.update+=Poll;
        }

        public static void VerifyFromMainMenu()
        {
            UnityEngine.Object.FindFirstObjectByType<MainMenuController>().Press(0);
            bool sawIntroLoading=false;
            var introSteps=new HashSet<int>();
            double deadline=EditorApplication.timeSinceStartup+60;
            void Poll()
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if(SceneManager.GetActiveScene().name=="Loading")
                {
                    sawIntroLoading=true;
                    var loading=UnityEngine.Object.FindFirstObjectByType<LoadingScreenController>();
                    if(loading!=null) introSteps.Add(loading.FilledSegments);
                }
                if(SceneManager.GetActiveScene().name=="CharacterSelection")
                {
                    EditorApplication.update-=Poll;
                    if(!sawIntroLoading || !Enumerable.Range(1,11).All(introSteps.Contains))
                    {
                        File.WriteAllText("Temp/CharacterSelectionTest.result","FAIL: loading before character selection was skipped or incomplete.");
                        return;
                    }
                    File.WriteAllText("Temp/CharacterSelectionIntroTest.result","PASS: MainMenu -> Loading, all 11 segments -> CharacterSelection.");
                    VerifyRuntime();
                }
                else if(EditorApplication.timeSinceStartup>deadline)
                {
                    EditorApplication.update-=Poll;
                    File.WriteAllText("Temp/CharacterSelectionTest.result","FAIL: New Game did not open CharacterSelection.");
                }
            }
            EditorApplication.update+=Poll;
        }

        public static void Capture(string request)
        {
            if(!EditorApplication.isPlaying) throw new Exception("Enter Play mode first.");
            var parts=request.Split('|');
            var controller=UnityEngine.Object.FindFirstObjectByType<CharacterSelectionController>();
            controller.SelectCharacter(int.Parse(parts[0]),false);
            EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
            controller.StartCoroutine(CaptureAtEndOfFrame(parts[1]));
        }
        private static IEnumerator CaptureAtEndOfFrame(string path)
        {
            yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(path);
        }
    }
}
