using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Unity.Cinemachine;
using Kind = L4Point.Kind;
using Item = SearchItemType;
using Object = UnityEngine.Object;

// Builds a separate scene. Never saves the team's base scene or source prefabs.
public static class L4Assembly
{
    const string Base = "Assets/Scenes/L4_Base.unity";
    const string Main = "Assets/Scenes/L4_Main.unity";
    const string Props = "Assets/Prefabs/L4/Props/L4_";
    const string People = "Assets/Characters/";
    static Transform map, npcs;
    static L4Level level;
    static T Asset<T>(string path) where T:Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);

    [MenuItem("L4 Tools/Assemble Main Scene #&4",false,20)]
    public static void Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount!=1 ||
            SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save other edits first.");
        if(File.Exists(Main)) throw new InvalidOperationException("L4_Main already exists. Preserve your scene edits.");
        var scene=EditorSceneManager.OpenScene(Base);
        map=GameObject.Find("Map").transform;
        var systems=new GameObject("L4 Gameplay");
        level=systems.AddComponent<L4Level>();
        level.bridge=systems.AddComponent<LevelHUDBridge>();
        Set(level.bridge,"hudPrefab",Asset<GameObject>("Assets/HUD UI/Prefabs/HUD.prefab"));
        Set(level.bridge,"levelName","L4 - Night Shift");
        Set(level.bridge,"objective","Find a hanger and craft a lockpick in the common room.");
        var ui=Place("Assets/Prefabs/Shared/SearchSystem_UI.prefab",systems.transform,"SearchSystem_UI",0,0);
        if(!ui.GetComponent<SearchContainerUI>() || !ui.GetComponent<CraftingUI>()) throw new Exception("Missing shared UI.");
        level.cameraRig=Object.FindFirstObjectByType<CinemachineCamera>();
        Object.FindFirstObjectByType<Camera>().tag="MainCamera";
        level.ground=map.Find("Ground").GetComponent<Tilemap>();
        level.Doors=map.GetComponentsInChildren<L4Door>(true);
        npcs=new GameObject("L4 NPCs").transform;
        Characters();
        Rooms();
        SetupItems();
        foreach(var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(behaviour && PrefabUtility.IsPartOfPrefabInstance(behaviour))
                PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
        if (!EditorSceneManager.SaveScene(scene,Main)) throw new Exception("Could not save L4_Main.");
        AssetDatabase.SaveAssets();
        Debug.Log("[L4] Assembled "+Main+" with "+level.Doors.Length+" doors, 4 players and 12 bushes.");
        Selection.activeGameObject=systems;
    }

    static void Set(Object obj,string field,object value)
    {
        var so=new SerializedObject(obj);
        var prop=so.FindProperty(field) ?? throw new Exception(obj.name+" missing "+field);
        if(value is string s) prop.stringValue=s;
        else if(value is bool b) prop.boolValue=b;
        else prop.objectReferenceValue=(Object)value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject Place(string path,Transform parent,string name,float x,float y)
    {
        var go=(GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(path),parent);
        go.name=name;
        go.transform.localPosition=new Vector3(x,y,0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        return go;
    }

    static GameObject Prop(string room,string id,string name,float x,float y)
    {
        var parent=map.Find(room+"/Furniture-Dynamic");
        if(!parent) throw new Exception(room+" has no Furniture-Dynamic");
        var go=Place(Props+id+".prefab",parent,name,x,y);
        // Reused L1-L3 objects bring their own input scripts. Keep the art and the authored colliders.
        foreach(var old in go.GetComponentsInChildren<MonoBehaviour>(true))
            if(old && !(old is L4DepthSort)) old.enabled=false;
        if(!go.GetComponent<L4DepthSort>()) go.AddComponent<L4DepthSort>();
        return go;
    }

    static L4Point Point(GameObject go,Kind kind,string label,float reach=2.2f)
    {
        var p=go.AddComponent<L4Point>();
        p.label=label;
        p.kind=kind;
        p.reach=reach;
        return p;
    }

    static void Characters()
    {
        string[] ids={"Alex","Leo","Nina","Mia"};
        level.players=new PlayerMovement[4];
        level.classmates=new GameObject[4];
        var roots=SceneManager.GetActiveScene().GetRootGameObjects();
        Vector2[] places={new(-4.4f,-23), new(-1.6f,-23), new(5.5f,-23),new(2.5f,-23)};
        for(int i=0;i<4;i++)
        {
            var id=ids[i];
            var player=roots.Single(o=>o.name=="L4_Player_"+id);
            level.players[i]=player.GetComponent<PlayerMovement>();
            var visual=player.transform.Find("visual");
            var act=Place(People+"L4Actions/"+id+"_L4Actions.prefab",visual,id+"_L4Actions",0,0);
            act.transform.localScale=Vector3.one;
            PrefabUtility.RecordPrefabInstancePropertyModifications(act.transform);
            var mate=Place(People+"NPCs/Classmates/NPC_Classmate_"+id+".prefab",npcs,"Classmate "+id,places[i].x,places[i].y);
            Point(mate,Kind.Friend,"Talk to "+id,1.65f).clue=i;
            level.classmates[i]=mate;
            if(i==0) { mate.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(mate); }
        }
        level.director=Watch("Warden",new Vector2(10,-14),new Vector2(-2,-14));
        level.guard=Watch("Guard",new Vector2(27,-26),new Vector2(21,-26),new Vector2(21,-37),new Vector2(14,-45));
        var cook=Place(People+"NPCs/LunchLady/NPC_LunchLady.prefab",npcs,"Lunch Lady",33,-34);
        Point(cook,Kind.Cook,"Talk to cook");
    }

    static L4Watch Watch(string id,params Vector2[] route)
    {
        bool boss=id=="Warden";
        var go=Place(People+"NPCs/"+id+"/NPC_"+id+".prefab",npcs,boss?"Director":"Guard",route[0].x,route[0].y);
        Point(go,boss?Kind.Director:Kind.Guard,"Steal",2);
        var watch=go.AddComponent<L4Watch>();
        watch.director=boss;
        watch.patrol=route;
        watch.keyVisual=go.transform.Find("Facing/"+(boss?"MasterKey":"WarehouseKey")).gameObject;
        return watch;
    }

    static L4Point Loot(GameObject go,Kind kind,string label,params Item[] items)
    {
        var p=Point(go,kind,label);
        var c=go.GetComponent<SearchContainer>() ?? go.AddComponent<SearchContainer>();
        c.enabled=false; // Storage and shared transfer UI only. L4Level owns range, locks and input.
        Set(c,"containerName",label);
        Set(c,"initializeWithHangers",false);
        var so=new SerializedObject(c);
        var sections=so.FindProperty("sections");
        sections.arraySize=kind==Kind.Safe?2:0;
        SerializedProperty slots=so.FindProperty("slots");
        if(kind==Kind.Safe)
        {
            for(int n=0;n<2;n++)
            {
                var sec=sections.GetArrayElementAtIndex(n);
                sec.FindPropertyRelative("name").stringValue=n==0?"Bed":"Safe Box";
                sec.FindPropertyRelative("expandForNina").boolValue=n==1;
                sec.FindPropertyRelative("initializeWithHangers").boolValue=false;
                var arr=sec.FindPropertyRelative("slots");
                arr.arraySize=n==0?4:2;
                for(int j=0;j<arr.arraySize;j++) arr.GetArrayElementAtIndex(j).intValue=0;
                if(n==0) slots=arr;
            }
        }
        slots.arraySize=4;
        for(int i=0;i<4;i++) slots.GetArrayElementAtIndex(i).intValue=i<items.Length?(int)items[i]:0;
        so.ApplyModifiedPropertiesWithoutUndo();
        p.contents=c;
        if(go.transform.Find("InteractPoint")) p.offset=go.transform.Find("InteractPoint").localPosition;
        return p;
    }

    static void Door(string room,Kind kind)
    {
        var door=map.Find(room).GetComponentsInChildren<L4Door>(true).Single();
        var p=Point(door.gameObject,kind,room,1.55f);
        p.door=door;
        Set(door,"isLocked",true);
    }

    static void Rooms()
    {
        Door("Isolation Cell",Kind.Cell);
        Door("Storage Room",Kind.Storage);
        Door("Kitchen",Kind.Kitchen);
        var cell=Prop("Isolation Cell","ConfinementDoor","Cell latch",8,-11.15f);
        cell.GetComponent<BoxCollider2D>().enabled=false; // Original door owns collision and occupancy checks.
        PrefabUtility.RecordPrefabInstancePropertyModifications(cell.GetComponent<BoxCollider2D>());
        var original=map.Find("Isolation Cell").GetComponentInChildren<L4Door>().transform.Find("DoorVisual");
        original.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(original.gameObject);
        level.cellArt=Point(cell,Kind.Cell,"Cell latch");
        level.gate=Point(Prop("Main Gate","MainGate","Main gate",14.5f,-49),Kind.Reader,"Main gate");
        Point(Prop("Main Gate","CardReader","Card reader",12.8f,-48),Kind.Reader,"Swipe card");
        level.panel=Point(Prop("Boiler Room","PowerBox","Power box",-3,-44.8f),Kind.Panel,"Power box");
        Prop("Boiler Room","Boiler","Boiler",4,-41.7f);
        Point(Prop("Kitchen","CargoCrate","Delivery crate",41,-41),Kind.Cargo,"Delivery");
        level.beams=new Transform[2];
        for(int i=0;i<2;i++)
            level.beams[i]=Prop("Yard","Searchlight","Searchlight "+(i+1),24+12*i,-3).transform.Find("BeamPivot");
        level.bushes=new L4Point[12];
        for(int i=0;i<12;i++)
        {
            var bush=Prop("Yard","Bush","Bush "+(i+1),25+5*(i%4),-8-6*(i/4));
            var p=Loot(bush,Kind.Bush,"Bush",i%2==0?Item.Stone:Item.Twig);
            p.reach=1.55f;
            level.bushes[i]=p;
        }
        Loot(Prop("Common Area","Wardrobe","Coat closet",6,-25.4f),Kind.Container,"Coat closet",Item.Hanger,Item.Hanger).letter=0;  // in scene: lives on the map group's top-right wardrobe
        var desk=Prop("Common Area","CraftingDesk","Workbench",4.9f,-28.6f);
        Point(desk,Kind.Desk,"Craft");
        Loot(Prop("Laundry Room","UniformLocker","Uniform locker",17.3f,-19f),Kind.Uniform,"Uniform locker",Item.GuardUniform);
        Loot(Prop("Common Area","Toolbox","Maintenance drawer",1.91f,-25.48f),Kind.Container,"Tool drawer",Item.Screwdriver);  // visual: map group's L4_ToolDrawer
        Loot(Prop("Boiler Room","Toolbox","Tool cabinet",-4,-41.8f),Kind.Tools,"Tool cabinet",Item.Crowbar);
        Loot(Prop("Canteen","Toolbox","Snack box",26,-32),Kind.Container,"Snack box",Item.Snack,Item.Snack,Item.Snack);
        Loot(Prop("Storage Room","Toolbox","Delivery kit",41,-30.5f),Kind.Container,"Delivery kit",Item.CourierUniform,Item.DeliveryPass);
        for(int i=0;i<2;i++)
        {
            string room=i==0?"Boys’ Dorm":"Girls’ Dorm";
            var safe=Prop(room,"Toolbox","Bedside safe",i==0?-3:4,-19.7f);
            Loot(safe,Kind.Safe,"Bedside safe");
        }
    }

    static void SetupItems()
    {
        var db=Asset<SearchItemDatabase>("Assets/Resources/SearchItemDatabase.asset");
        var so=new SerializedObject(db);
        var entries=so.FindProperty("entries");
        foreach(Item item in Enum.GetValues(typeof(Item)))
        {
            if((int)item<19 || (int)item>28) continue;
            int index=0;
            while(index<entries.arraySize && entries.GetArrayElementAtIndex(index).FindPropertyRelative("type").intValue!=(int)item) index++;
            if(index==entries.arraySize) entries.arraySize++;
            var entry=entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("type").intValue=(int)item;
            entry.FindPropertyRelative("displayName").stringValue=SearchItemNames.DisplayName(item);
            string color=item==Item.MasterKey?"Yellow":item==Item.KitchenKey?"Red":item==Item.WarehouseKey?"Blue":null;
            var sprite=color!=null?Asset<Sprite>("Assets/Art/L4/Pickups/L4_Pickup_Key_"+color+".png"):Badge(item);
            entry.FindPropertyRelative("icon").objectReferenceValue=sprite;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(db);
    }

    // Compact fallback icons for the new inventory IDs until the UI team's art arrives.
    static Sprite Badge(Item item)
    {
        string path="Assets/Art/L4/Pickups/Slot_"+item+".png";
        if (File.Exists(path)) return Asset<Sprite>(path);
        var image=new Texture2D(24,24,TextureFormat.RGBA32,false);
        image.SetPixels32(new Color32[576]);
        var ink=new Color32(51,38,45,255);
        var light=new Color32(255,237,179,255);
        var gold=new Color32(250,173,62,255);
        var navy=new Color32(67,108,153,255);
        void Rect(int x,int y,int w,int h,Color32 c)
        {
            for(int a=x;a<x+w;a++) for(int b=y;b<y+h;b++) image.SetPixel(a,b,c);
        }
        if(item==Item.CourierUniform || item==Item.GuardUniform)
        {
            var fabric=item==Item.GuardUniform?navy:gold;
            Rect(5,2,14,19,ink); Rect(1,11,22,8,ink); Rect(2,12,20,6,fabric);
            Rect(6,3,12,17,fabric); Rect(9,18,6,3,ink); Rect(10,18,4,2,light);
            Rect(11,3,1,14,ink); Rect(14,12,3,3,light); Rect(6,5,12,2,ink);
        }
        else if(item==Item.AccessCard || item==Item.DeliveryPass)
        {
            Rect(1,5,22,15,ink); Rect(2,6,20,13,light);
            Rect(2,15,20,4,item==Item.AccessCard?navy:gold);
            Rect(4,8,5,5,ink); Rect(11,11,9,2,ink); Rect(11,8,6,1,ink);
        }
        else if(item==Item.Ring)
        {
            for(int x=1;x<23;x++) for(int y=1;y<20;y++)
            {
                float d=Vector2.Distance(new Vector2(x,y),new Vector2(11.5f,10));
                if(d>=4 && d<9) image.SetPixel(x,y,d>5 && d<8?gold:ink);
            }
            Rect(8,17,8,5,ink); Rect(9,18,6,3,Color.cyan); Rect(10,19,2,2,Color.white);
        }
        else if(item==Item.Stone)
        {
            Rect(2,6,20,9,ink); Rect(5,4,13,14,ink); Rect(8,16,8,4,ink);
            Rect(4,7,16,7,navy); Rect(6,6,11,11,navy); Rect(9,15,6,4,navy); Rect(7,13,5,2,light);
        }
        else
        {
            for(int i=2;i<19;i++) Rect(i,i,4,4,ink);
            Rect(10,12,4,10,ink); Rect(11,13,2,8,gold);
            for(int i=3;i<18;i++) Rect(i+1,i,1,2,gold);
        }
        image.Apply();
        File.WriteAllBytes(path,image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;
        importer.spriteImportMode=SpriteImportMode.Single;
        importer.filterMode=FilterMode.Point;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled=false;
        importer.spritePixelsPerUnit=24;
        importer.SaveAndReimport();
        return Asset<Sprite>(path);
    }
}
