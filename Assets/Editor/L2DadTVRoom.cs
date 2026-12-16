using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2DadTVRoom
{
    const string Request="Temp/L2DadTVRoom.request";
    static L2DadTVRoom(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try{Run();File.WriteAllText("Temp/L2DadPreview.request","");}
        catch(Exception e){Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2DadTVRoom.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("House Arrest/L2/Convert Public Washroom To Dad TV Room")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        var room=all.First(t=>t.name=="PublicWashroom"||t.name=="DadTVRoom");
        var marker=all.First(t=>t.name=="Room_Bathroom2F"||t.name=="Room_DadTVRoom");
        var region=marker.GetComponent<BoxCollider2D>().bounds;
        var centre=region.center;
        var floorRegion=new Bounds(region.center,region.size+new Vector3(2,0,0));
        var gf=room.root;
        Undo.RecordObject(room.gameObject,"Convert public washroom");room.name="DadTVRoom";
        Undo.RecordObject(marker.gameObject,"Rename television room");marker.name="Room_DadTVRoom";
        var door=room.GetComponentInChildren<DoorController>(true);
        if(door!=null){Undo.RecordObject(door.gameObject,"Rename TV room door");door.name="Door_DadTVRoom";}
        var ground=gf.Find("Ground").GetComponent<Tilemap>();
        var floorTiles=new List<TileBase>();
        foreach(var cell in ground.cellBounds.allPositionsWithin)if(ground.HasTile(cell))floorTiles.Add(ground.GetTile(cell));
        var common=floorTiles.GroupBy(t=>t).OrderByDescending(g=>g.Count()).First().Key;
        Undo.RecordObject(ground,"Wood floor for TV room");int floorCount=0;
        foreach(var c in ground.cellBounds.allPositionsWithin)
            if(ground.HasTile(c)&&floorRegion.Contains(ground.GetCellCenterWorld(c))){ground.SetTile(c,common);floorCount++;}
        // Keep the room walls and door, retire bathroom-only art and placeholder solids.
        foreach(var t in all.Where(t=>t.root==gf && (t.name.StartsWith("Bathtub_2F")||t.name=="Plant_Bath")))
        {Undo.RecordObject(t.gameObject,"Retire bathroom fitting");t.gameObject.SetActive(false);}
        foreach(var t in all.Where(t=>t.name=="Sofa_Top"))foreach(var c in t.GetComponents<Collider2D>())
        {Undo.RecordObject(c,"Remove old sofa footprint");c.enabled=false;}
        var sofa=all.First(t=>t.name=="Sofa_Top Tiles");
        var sofaRenderer=sofa.GetComponent<TilemapRenderer>();
        var target=centre+new Vector3(.85f,.5f,0);
        Undo.SetTransformParent(sofa,room,"Move original white sofa");
        Undo.RecordObject(sofa,"Move original white sofa");sofa.position+=target-sofaRenderer.bounds.center;
        // Put the sofa marker on 1F before fitting: Dad and the TV then inherit the correct floor.
        var spawn=all.First(t=>t.name.StartsWith("DadSpawn"));
        Undo.SetTransformParent(spawn,room,"Move Dad sofa anchor to 1F");
        var tvMarker=all.First(t=>t.name=="TV");
        Undo.SetTransformParent(tvMarker,room,"Move television anchor to 1F");
        L2LivingRoomFit.Run();
        var art=GameObject.Find("Dad Living Room Tiles").transform;
        Undo.SetTransformParent(art,room,"Group television cabinet in TV room");
        var ai=UnityEngine.Object.FindFirstObjectByType<L2DadAI>();
        var member=ai.GetComponent<L2FloorMember>();if(member!=null){Undo.RecordObject(member,"Set Dad floor");member.floor="1F";}
        var route=room.Find("Dad TV Room Patrol");if(route!=null)Undo.DestroyObjectImmediate(route.gameObject);
        route=new GameObject("Dad TV Room Patrol").transform;route.SetParent(room,false);Undo.RegisterCreatedObjectUndo(route.gameObject,"Create TV room patrol");
        var positions=new[]{spawn.position,centre+new Vector3(.1f,-2.1f,0),centre+new Vector3(-1.15f,-1.9f,0),centre+new Vector3(.5f,-1.3f,0)};
        var points=new Transform[positions.Length];
        for(int i=0;i<points.Length;i++){points[i]=new GameObject("Dad_TV_WP_"+i.ToString("00")).transform;points[i].SetParent(route,false);points[i].position=positions[i];}
        Undo.RecordObject(ai,"Bind TV room patrol");ai.waypoints=points;
        if(ai.tvBlindSpot is BoxCollider2D blind)
        {
            Undo.SetTransformParent(blind.transform,room,"Move TV blind spot");Undo.RecordObject(blind.transform,"Move TV blind spot");Undo.RecordObject(blind,"Resize TV blind spot");
            blind.transform.position=target+Vector3.up*1.1f;blind.transform.localScale=Vector3.one;blind.size=new Vector2(2.6f,.8f);blind.offset=Vector2.zero;
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
        var oldDecor=room.Find("TV Room Decoration");if(oldDecor!=null)Undo.DestroyObjectImmediate(oldDecor.gameObject);
        var decor=new GameObject("TV Room Decoration").transform;decor.SetParent(room,false);Undo.RegisterCreatedObjectUndo(decor.gameObject,"Decorate television room");
        var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Scenes/Sprites/Interiors_free_16x16.png").OfType<Sprite>().ToArray();
        var rug=L2LivingRoomFit.Patch(decor,"Warm Rug",sprites,112,240,4,3,.8f,centre+new Vector3(-1.6f,-3.25f,0));
        rug.GetComponent<TilemapRenderer>().sortingOrder=2;
        var shelf=L2LivingRoomFit.Patch(decor,"Bookcase",sprites,80,224,2,4,.6f,centre+new Vector3(-3.1f,-3.25f,0));
        var shelfBox=shelf.gameObject.AddComponent<BoxCollider2D>();shelfBox.size=new Vector2(1.7f,.65f);shelfBox.offset=new Vector2(1,.45f);
        var table=L2LivingRoomFit.Patch(decor,"Side Table",sprites,96,208,1,2,.7f,centre+new Vector3(1.75f,-3.0f,0));
        var tableBox=table.gameObject.AddComponent<BoxCollider2D>();tableBox.size=new Vector2(.8f,.55f);tableBox.offset=new Vector2(.5f,.4f);
        // The item remains a reusable, working pickup prefab; static furniture remains Tilemap.
        var oldSnack=room.Find("TVRoom_Snack");if(oldSnack!=null)Undo.DestroyObjectImmediate(oldSnack.gameObject);
        var snackPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/L2Routes/Snack.prefab");
        var snack=(GameObject)PrefabUtility.InstantiatePrefab(snackPrefab,room);Undo.RegisterCreatedObjectUndo(snack,"Place snack pickup");snack.name="TVRoom_Snack";
        snack.transform.position=centre+new Vector3(2.1f,-2.1f,0);
        var snackMember=snack.GetComponent<L2FloorMember>();if(snackMember!=null){snackMember.floor="1F";PrefabUtility.RecordPrefabInstancePropertyModifications(snackMember);}
        PrefabUtility.RecordPrefabInstancePropertyModifications(snack.transform);
        // Sofa back and arms, leaving the seat front free for Dad to get up.
        Box("Sofa Back",target+Vector3.up*.7f,new Vector2(2.6f,.2f));
        Box("Sofa Left Arm",target+new Vector3(-1.35f,-.05f,0),new Vector2(.18f,.8f));
        Box("Sofa Right Arm",target+new Vector3(1.35f,-.05f,0),new Vector2(.18f,.8f));
        void Box(string n,Vector3 p,Vector2 size){var go=new GameObject(n);go.transform.SetParent(decor,false);go.transform.position=p;go.AddComponent<BoxCollider2D>().size=size;}
        Physics2D.SyncTransforms();
        if(spawn.root.name!="1F"||ai.tv.root.name!="1F"||snack.GetComponent<L2RoutePoint>()==null)throw new Exception("TV room bindings invalid");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2DadTVRoom.txt",$"PASS 1F room={room.name}; bounds={region}; sofa centre={target}; Dad={spawn.position}; TV={ai.tv.position}; patrol={points.Length}; floor tiles={floorCount}; snack prefab connected={PrefabUtility.IsPartOfPrefabInstance(snack)}. TV remains scenery.");
        Selection.activeGameObject=room.gameObject;SceneView.lastActiveSceneView?.Frame(region,false);
    }
}


