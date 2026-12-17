using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Reuses complete furniture from the map's existing tilesheet. No generated art.
[InitializeOnLoad]
public static class L2LivingRoomFit
{
    const string Sheet="Assets/Scenes/Sprites/Interiors_free_16x16.png";
    const string Folder="Assets/Art/L2/LivingRoomTiles";
    const string Request="Temp/L2LivingRoomFit.request";
    static L2LivingRoomFit(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try { Run(); File.WriteAllText("Temp/L2DadPreview.request",""); }
        catch(Exception e){Debug.LogException(e);File.WriteAllText("Logs/L2LivingRoomFit.txt",e.ToString());}
    }
    [MenuItem("House Arrest/L2/Fit Living Room To Dad")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||scene.name!="L2_House")throw new InvalidOperationException("Open L2_House outside Play mode.");
        var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        var dad=all.First(t=>t.name.StartsWith("DadSpawn"));
        var tv=all.First(t=>t.name=="TV");
        var floor=dad.root;
        var sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToArray();
        Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
        // Disable only the previous Dad sofa drawing and its obsolete footprint.
        foreach(var t in all.Where(t=>t.name.StartsWith("Sofa_Dad")))
        {
            if(t.GetComponent<Tilemap>()!=null){Undo.RecordObject(t.gameObject,"Replace sofa");t.gameObject.SetActive(false);}
            foreach(var c in t.GetComponents<Collider2D>()){Undo.RecordObject(c,"Replace sofa footprint");c.enabled=false;}
        }
        foreach(var t in all.Where(t=>t.name=="TV Art"||t.name=="Dad Living Room Tiles").ToArray())
            Undo.DestroyObjectImmediate(t.gameObject);
        var root=new GameObject("Dad Living Room Tiles");Undo.RegisterCreatedObjectUndo(root,"Fit living room");
        root.transform.SetParent(floor,false);
        var sofa=all.First(t=>t!=null && t.name.StartsWith("Sofa_Top") && t.GetComponent<Tilemap>()!=null).GetComponent<Tilemap>();
        Undo.RecordObject(sofa.gameObject,"Use original upstairs sofa");sofa.gameObject.SetActive(true);
        sofa.CompressBounds();
        var bounds=sofa.GetComponent<TilemapRenderer>().bounds;
        var previous=dad.position;
        // The seated character uses a centred sprite pivot; its hip is below that pivot.
        // Place the hip in the original sofa's seat, rather than placing the feet there.
        var p=new Vector3(bounds.center.x-.22f,bounds.center.y-.33f,previous.z);
        Undo.RecordObject(dad,"Seat Dad on original sofa");dad.position=p;
        var ai=UnityEngine.Object.FindFirstObjectByType<L2DadAI>();
        if(ai!=null)
        {
            Undo.RecordObject(ai.transform,"Seat Dad on original sofa");ai.transform.position=p;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai.transform);
            if(ai.waypoints!=null && ai.waypoints.Length>0 && ai.waypoints[0]!=null && Vector2.Distance(ai.waypoints[0].position,previous)<1.5f)
            {Undo.RecordObject(ai.waypoints[0],"Move sofa waypoint");ai.waypoints[0].position=p;}
            if(ai.tvBlindSpot!=null)
            {Undo.RecordObject(ai.tvBlindSpot.transform,"Move sofa blind spot");ai.tvBlindSpot.transform.position+=p-previous;}
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(dad);
        // Real CRT television: 32x32px at (208,640), on Dad's left (the pose faces left).
        Vector3 cabinetBottom=new Vector3(p.x-3.8f,p.y-1.05f,0);
        var cabinet=Patch(root.transform,"Wooden TV Cabinet",sprites,80,880,2,2,1f,cabinetBottom);
        var cabinetBox=cabinet.gameObject.AddComponent<BoxCollider2D>();
        cabinetBox.size=new Vector2(1.9f,.65f);cabinetBox.offset=new Vector2(1,.42f);
        Vector3 tvBottom=cabinetBottom+new Vector3(.2f,1.45f,0);
        var screen=Patch(root.transform,"Television",sprites,208,640,2,2,.8f,tvBottom);
        // The cabinet footprint supplies collision; the raised screen adds no floating barrier.
        screen.GetComponent<TilemapRenderer>().sortingOrder=21;
        Undo.RecordObject(tv,"Align television");tv.position=tvBottom+new Vector3(.8f,.8f,0);
        var oldBox=tv.GetComponent<BoxCollider2D>();if(oldBox!=null){Undo.RecordObject(oldBox,"Replace television footprint");oldBox.enabled=false;}
        var stub=tv.GetComponent<SpriteRenderer>();if(stub!=null){Undo.RecordObject(stub,"Replace television drawing");stub.enabled=false;}
        PrefabUtility.RecordPrefabInstancePropertyModifications(tv);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        string report=$"Original sofa {sofa.name}, bounds {bounds.min}..{bounds.max}; Dad seated {p}. TV: 2x2 true CRT tiles, {screen.transform.position}. Dad {p}; TV marker {tv.position}.";
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2LivingRoomFit.txt",report);Debug.Log(report);
    }
    public static Tilemap Patch(Transform root,string name,Sprite[] sprites,int left,int top,int cols,int rows,float scale,Vector3 bottom)
    {
        var grid=new GameObject(name+" Grid",typeof(Grid));grid.transform.SetParent(root,false);grid.transform.position=bottom;grid.transform.localScale=Vector3.one*scale;
        var go=new GameObject(name+" Tiles",typeof(Tilemap),typeof(TilemapRenderer));go.transform.SetParent(grid.transform,false);
        var map=go.GetComponent<Tilemap>();go.GetComponent<TilemapRenderer>().sortingOrder=20;
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
        {
            int px=left+x*16,py=1424-(top+(rows-y)*16);
            var s=sprites.FirstOrDefault(s=>Mathf.Abs(s.rect.x-px)<.1f&&Mathf.Abs(s.rect.y-py)<.1f&&s.rect.width==16&&s.rect.height==16);
            if(s==null)throw new Exception($"Missing source tile at {px},{py}");
            string path=Folder+"/"+s.name+".asset";
            var tile=AssetDatabase.LoadAssetAtPath<Tile>(path);
            if(tile==null){tile=ScriptableObject.CreateInstance<Tile>();tile.sprite=s;tile.colliderType=Tile.ColliderType.None;AssetDatabase.CreateAsset(tile,path);}
            map.SetTile(new Vector3Int(x,y,0),tile);
        }
        map.CompressBounds();AssetDatabase.SaveAssets();return map;
    }
}


