using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2TVWallMatchReference
{
    const string Request="Temp/L2TVWallMatchReference.request";
    static L2TVWallMatchReference(){EditorApplication.update+=Poll;}
    // Extend both jambs to the door collider, even when its prefab pivot is offset.
    internal static float DoorCenterX(Transform room, float fallback)
    {
        var door = room.GetComponentInChildren<DoorController>(true);
        if (door == null || door.solidCollider == null) return fallback;
        var solid = door.solidCollider;
        return solid.transform.TransformPoint(solid.offset).x;
    }

    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try{Run();}catch(Exception e){File.WriteAllText("Logs/L2TVWallMatchReference.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("House Arrest/L2/Match TV Wall To Existing Room Construction")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        var room=GameObject.Find("DadTVRoom").transform;var gf=room.root;
        var wall=room.GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Wall"||m.name=="WallTilemap_Upper");
        var nonCollision=room.Cast<Transform>().First(t=>t.name.Trim()=="Non-Collision");
        var group=room.Find("WallGroup_DadTVRoom_Upper");if(group!=null)group.gameObject.SetActive(true);
        Undo.SetTransformParent(wall.transform,nonCollision,"Restore reference room wall hierarchy");
        Undo.RecordObject(wall.gameObject,"Restore wall name");wall.name="Wall";wall.gameObject.SetActive(true);
        var zone=room.Find("RoomZone_DadTVRoom");if(zone!=null)Undo.DestroyObjectImmediate(zone.gameObject);
        if(group!=null)Undo.DestroyObjectImmediate(group.gameObject);
        var source=gf.Find("PlayerRoom").GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Wall");
        var ground=gf.Find("Ground").GetComponent<Tilemap>();
        Undo.RecordObject(wall.transform,"Match existing wall grid placement");wall.transform.SetPositionAndRotation(ground.transform.position,ground.transform.rotation);wall.transform.localScale=Vector3.one;
        Undo.RecordObject(wall,"Match reference wall courses");wall.tileAnchor=source.tileAnchor;wall.ClearAllTiles();
        for(int y=0;y<4;y++)for(int x=-14;x<=-7;x++)
        {
            int sx=x==-14?2:x==-7?13:3+(x+13)%2;
            wall.SetTile(new Vector3Int(x,4+y,0),source.GetTile(new Vector3Int(sx,-2+y,0)));
        }
        wall.CompressBounds();
        var renderer=wall.GetComponent<TilemapRenderer>();var sourceRenderer=source.GetComponent<TilemapRenderer>();
        Undo.RecordObject(renderer,"Use reference wall sorting");renderer.sortingLayerID=sourceRenderer.sortingLayerID;renderer.sortingOrder=sourceRenderer.sortingOrder;
        // The reference wall's end tiles contain 12px transparent margins. Restore the matching
        // original floor border instead of filling those margins with full floor squares.
        Undo.RecordObject(ground,"Restore native room border joints");int restored=0;
        foreach(var line in File.ReadAllLines("Assets/Editor/L2TVRoomOriginalBorder.txt"))
        {
            var fields=line.Split(',');var tile=AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(fields[2]));
            if(tile==null)throw new Exception("Original border tile missing");
            if(tile.name=="floors-walls02_114"||tile.name=="floors-walls02_115")continue;
            ground.SetTile(new Vector3Int(int.Parse(fields[0]),int.Parse(fields[1]),0),tile);restored++;
        }
        var fullFloor=AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(File.ReadAllLines("Assets/Editor/L2TVRoomOriginalBorder.txt")[0].Split(',')[2])); foreach(var candidate in AssetDatabase.FindAssets("floors-walls02_111 t:Tile")){var t=AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(candidate));if(t!=null && t.name=="floors-walls02_111"){fullFloor=t;break;}} if(fullFloor.name!="floors-walls02_111")throw new Exception("Floor tile missing"); for(int y=-2;y<=3;y++){ground.SetTile(new Vector3Int(-14,y,0),fullFloor);ground.SetTile(new Vector3Int(-7,y,0),fullFloor);} var air=room.Find("AirWall_DadTVRoom")??room.Find("Room Perimeter Collision");
        foreach(var c in air.GetComponents<Collider2D>())Undo.DestroyObjectImmediate(c);
        float left=gf.position.x-14,right=gf.position.x-6,bottom=gf.position.y-2,top=gf.position.y+5,doorX=DoorCenterX(room,right);
        Edge(new Vector2(left,bottom),new Vector2(right,bottom));
        Edge(new Vector2(left,bottom),new Vector2(left,top));
        Edge(new Vector2(left,top),new Vector2(right,top));
        Edge(new Vector2(right,bottom),new Vector2(right,gf.position.y));
        Edge(new Vector2(right,gf.position.y+2),new Vector2(right,top));
        Edge(new Vector2(right,gf.position.y),new Vector2(doorX,gf.position.y));
        Edge(new Vector2(right,gf.position.y+2),new Vector2(doorX,gf.position.y+2));
        void Edge(Vector2 a,Vector2 b){if(Vector2.Distance(a,b)<.001f)return;var e=Undo.AddComponent<EdgeCollider2D>(air.gameObject);e.points=new[]{(Vector2)air.InverseTransformPoint(a),(Vector2)air.InverseTransformPoint(b)};e.edgeRadius=.04f;}
        var desk=room.Find("TV Room Decoration/Computer Desk Grid");
        if(desk!=null)
        {
            var r=desk.GetComponentInChildren<TilemapRenderer>();float correction=left+.04f-r.bounds.min.x;
            if(correction>0){Undo.RecordObject(desk,"Keep desk inside restored border");desk.position+=Vector3.right*correction;}
        }
        Physics2D.SyncTransforms();
        if(room.Find("RoomZone_DadTVRoom")!=null||room.Find("WallGroup_DadTVRoom_Upper")!=null)throw new Exception("Unrequested hide setup remains");
        if(renderer.sortingLayerID!=sourceRenderer.sortingLayerID||renderer.sortingOrder!=sourceRenderer.sortingOrder)throw new Exception("Reference layer mismatch");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/L2TVWallMatchReference.txt",$"PASS reference PlayerRoom wall courses, anchor, grid and sorting matched; {restored} original border/junction tiles restored; opaque wall ends and side rails={left:F2}..{right:F2}; door throat retained. Hide group/zone removed. Furniture and public Dad route retained.");
        Selection.activeGameObject=wall.gameObject;SceneView.lastActiveSceneView?.Frame(new Bounds(new Vector3((left+right)/2,(bottom+top+4)/2,0),new Vector3(10,11,1)),false);
    }
}



