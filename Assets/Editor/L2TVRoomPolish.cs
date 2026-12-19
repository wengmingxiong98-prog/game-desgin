using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2TVRoomPolish
{
    const string Request="Temp/L2TVRoomPolish.request";
    static L2TVRoomPolish(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try{Run();File.WriteAllText("Temp/L2DadPreview.request","");}
        catch(Exception e){File.WriteAllText("Logs/L2TVRoomPolish.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("House Arrest/L2/Polish TV Room Walls And Collision")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        var room=GameObject.Find("DadTVRoom").transform;var gf=room.root;
        var wall=room.GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Wall"||m.name=="WallTilemap_Upper");
        var source=gf.Find("PlayerRoom").GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Wall");
        Undo.RecordObject(wall,"Warm continuous television room wall");
        wall.ClearAllTiles();
        for(int y=0;y<4;y++)for(int x=0;x<8;x++)
        {
            int sx=x==0?2:x==7?13:3+(x-1)%2;
            wall.SetTile(new Vector3Int(-14+x,4+y,0),source.GetTile(new Vector3Int(sx,-2+y,0)));
        }
        // Only furniture's floor footprint is solid. Seat arms and cushion art add no extra barriers.
        var decor=room.Find("TV Room Decoration");
        foreach(var n in new[]{"Sofa Back","Sofa Left Arm","Sofa Right Arm"})
        {
            var old=decor.Find(n);if(old==null)continue;
            foreach(var c in old.GetComponents<Collider2D>()){Undo.RecordObject(c,"Correct sofa footprint");c.enabled=false;}
        }
        var oldFoot=decor.Find("Sofa Floor Footprint");if(oldFoot!=null)Undo.DestroyObjectImmediate(oldFoot.gameObject);
        var sofa=room.GetComponentsInChildren<Tilemap>(true).First(m=>m.name=="Sofa_Top Tiles");
        var b=sofa.GetComponent<TilemapRenderer>().bounds;
        var foot=new GameObject("Sofa Floor Footprint");foot.transform.SetParent(decor,false);foot.transform.position=new Vector3(b.center.x,b.min.y+.22f,0);
        Undo.RegisterCreatedObjectUndo(foot,"Correct sofa footprint");foot.AddComponent<BoxCollider2D>().size=new Vector2(2.5f,.35f);
        // Clear only the obsolete bathroom boundary. Restore its perimeter at the visible floor edge.
        var area=new Rect(-53.02f,31.56f,8,6);
        var clearArea=new Rect(area.xMin-.06f,area.yMin-.06f,area.width+.12f,area.height+.12f);
        var air=gf.Find("AirWall").GetComponent<Tilemap>();Undo.RecordObject(air,"Align TV room air walls");
        int removed=0;
        foreach(var c in air.cellBounds.allPositionsWithin)
        {
            if(!air.HasTile(c))continue;
            var p=air.GetCellCenterWorld(c);
            if(p.x>=area.xMin-.51f&&p.x<=area.xMax+.51f&&p.y>=area.yMin-.51f&&p.y<=area.yMax+.51f){air.SetTile(c,null);removed++;}
        }
        var refresh=air.GetComponent<WallCollisionRefresh>();if(refresh!=null)refresh.Rebuild();
        // Trim old floor-perimeter runs from this room; retain every run outside it.
        var ground=gf.Find("Ground");
        int trimmed=0;
        foreach(var edge in ground.GetComponentsInChildren<EdgeCollider2D>(true).ToArray())
        {
            var runs=new List<Vector2[]>();var run=new List<Vector2>();bool intersects=false;
            void Flush(){if(run.Count>=2)runs.Add(run.ToArray());run.Clear();}
            var points=edge.points;
            for(int i=0;i<points.Length-1;i++)
            {
                var a=edge.transform.TransformPoint(points[i]);var z=edge.transform.TransformPoint(points[i+1]);
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,z)/.05f));
                for(int j=0;j<=steps;j++)
                {
                    var p=Vector3.Lerp(a,z,j/(float)steps);
                    if(clearArea.Contains(p)){intersects=true;Flush();}
                    else {var local=(Vector2)edge.transform.InverseTransformPoint(p);if(run.Count==0||Vector2.Distance(run[run.Count-1],local)>.001f)run.Add(local);}
                }
            }
            Flush();if(!intersects)continue;
            var go=edge.gameObject;float radius=edge.edgeRadius;
            Undo.DestroyObjectImmediate(edge);trimmed++;
            foreach(var pointsRun in runs){var e=Undo.AddComponent<EdgeCollider2D>(go);e.points=pointsRun;e.edgeRadius=radius;}
        }
        var previous=room.Find("AirWall_DadTVRoom")??room.Find("Room Perimeter Collision");if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);
        var perimeter=new GameObject("AirWall_DadTVRoom");perimeter.transform.SetParent(room,false);Undo.RegisterCreatedObjectUndo(perimeter,"Align room boundary");
        Edge(new Vector2(area.xMin,area.yMin),new Vector2(area.xMax,area.yMin));
        Edge(new Vector2(area.xMin,area.yMin),new Vector2(area.xMin,area.yMax));
        Edge(new Vector2(area.xMin,area.yMax),new Vector2(area.xMax,area.yMax));
        Edge(new Vector2(area.xMax,area.yMin),new Vector2(area.xMax,33.56f));
        Edge(new Vector2(area.xMax,35.56f),new Vector2(area.xMax,area.yMax));
        float doorX=L2TVWallMatchReference.DoorCenterX(room,area.xMax);
        Edge(new Vector2(area.xMax,33.56f),new Vector2(doorX,33.56f));
        Edge(new Vector2(area.xMax,35.56f),new Vector2(doorX,35.56f));
        void Edge(Vector2 a,Vector2 z){if(Vector2.Distance(a,z)<.001f)return;var e=perimeter.AddComponent<EdgeCollider2D>();e.points=new[]{(Vector2)perimeter.transform.InverseTransformPoint(a),(Vector2)perimeter.transform.InverseTransformPoint(z)};e.edgeRadius=.04f;}
        Physics2D.SyncTransforms();
        var openPoints=new[]{new Vector2(-49.1f,33.0f),new Vector2(-48.0f,32.8f),new Vector2(-48.0f,36.6f),new Vector2(-46.0f,34.5f)};
        int clear=0;
        foreach(var p in openPoints)
        {
            bool blocked=Physics2D.OverlapBoxAll(p,new Vector2(.6f,1.65f),0).Any(c=>!c.isTrigger&&L2Floors.CountsOn(c,"1F")&&c.GetComponentInParent<L2FrontDoorRoute>()==null&&c.GetComponentInParent<DoorController>()==null);
            if(!blocked)clear++;
        }
        if(clear!=openPoints.Length)throw new Exception($"TV room free-space samples {clear}/{openPoints.Length}");
        var capsule=GameObject.Find("L2_Player_Alex").GetComponent<CapsuleCollider2D>();
        Vector2 actualSize=Vector2.Scale(capsule.size,new Vector2(Mathf.Abs(capsule.transform.lossyScale.x),Mathf.Abs(capsule.transform.lossyScale.y)));
        var passage=new[]{new Vector2(-44,34.56f),new Vector2(-46,34.56f),new Vector2(-46,33.6f),new Vector2(-48.5f,33.6f),new Vector2(-48.5f,32.8f),new Vector2(-49.4f,32.8f)};
        int traversable=0;
        for(int i=0;i<passage.Length-1;i++)
        {
            var d=passage[i+1]-passage[i];
            var blocked=Physics2D.CapsuleCastAll(passage[i],actualSize,capsule.direction,0,d.normalized,d.magnitude)
                .Where(h=>!h.collider.isTrigger&&L2Floors.CountsOn(h.collider,"1F")&&h.collider.GetComponentInParent<L2FrontDoorRoute>()==null&&h.collider.GetComponentInParent<DoorController>()==null).ToArray();
            if(blocked.Length==0)traversable++;
            else throw new Exception("Blocked passage "+i+": "+string.Join(",",blocked.Select(h=>h.collider.name)));
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L2TVRoomPolish.txt",$"PASS 4/4 player-sized free-space probes, {traversable}/5 actual-player capsule sweeps from hallway through doorway and across rug. Warm wall 8 columns x 4 rows, matched PlayerRoom. Removed obsolete air tiles={removed}; trimmed old perimeter paths={trimmed}; true sofa footprint; rug remains non-solid; doorway unchanged.");
        Selection.activeGameObject=room.gameObject;
    }
}

