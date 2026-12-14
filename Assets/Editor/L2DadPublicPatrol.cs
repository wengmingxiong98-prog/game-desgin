using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2DadPublicPatrol
{
    const string Request="Temp/L2DadPublicPatrol.request";
    static L2DadPublicPatrol(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);
        try{Run();File.WriteAllText("Temp/L2DadPreview.request","");}
        catch(Exception e){File.WriteAllText("Logs/L2DadPublicPatrol.txt",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("House Arrest/L2/Dad Patrol Outside TV Room")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        var ai=UnityEngine.Object.FindFirstObjectByType<L2DadAI>();
        var gf=GameObject.Find("GF").transform;
        var ground=gf.Find("Ground").GetComponent<Tilemap>();
        var room=GameObject.Find("DadTVRoom").transform;
        var door=room.GetComponentInChildren<DoorController>(true);
        Undo.RecordObject(door,"Allow Dad to leave TV room");door.isLocked=false;PrefabUtility.RecordPrefabInstancePropertyModifications(door);
        Physics2D.SyncTransforms();
        var report=new StringBuilder();
        Vector2 Snap(Vector2 target)
        {
            var closest=target;float best=float.PositiveInfinity;
            for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)
            {
                var p=new Vector2(Mathf.Round(target.x*2)/2+x*.5f,Mathf.Round(target.y*2)/2+y*.5f);
                if(!L2Grid.Walkable(ground,p))continue;
                float d=(p-target).sqrMagnitude;if(d<best){closest=p;best=d;}
            }
            if(float.IsPositiveInfinity(best))throw new Exception("No walkable patrol point near "+target);
            return closest;
        }
        Vector2 At(float x,float y)=>(Vector2)gf.position+new Vector2(x,y);
        var positions=new[]{(Vector2)ai.sofaSpot.position,Snap(new Vector2(-46,34.56f)),Snap(At(-4,1)),Snap(At(-3,7)),Snap(At(-3,1)),Snap(At(-3,-7)),Snap(At(-4,1)),Snap(new Vector2(-46,34.56f))};
        var names=new[]{"00_Sofa","01_Leave_TVRoom","02_Corridor_Outside","03_North_Hall","04_Central_Hall","05_South_Hall","06_Return_To_Door","07_Enter_TVRoom"};
        // Check every full leg, including the final return; the grid may otherwise return a partial path.
        float length=0;
        for(int i=0;i<positions.Length;i++)
        {
            var from=positions[i];var to=positions[(i+1)%positions.Length];var path=L2Grid.FindPath(ground,from,to);
            bool boardingSofa = i == positions.Length-1 && path.Count>0 && Vector2.Distance(path[path.Count-1],to)<.65f;
            if(path.Count==0||(Vector2.Distance(path[path.Count-1],to)>.15f&&!boardingSofa))throw new Exception("Incomplete patrol leg "+names[i]+" -> "+names[(i+1)%names.Length]);
            var previous=from;foreach(var point in path){length+=Vector2.Distance(previous,point);previous=point;}
            report.AppendLine($"{names[i]} {from} -> {to}: complete walk / seat approach, {path.Count} corners");
        }
        var old=room.Find("Dad TV Room Patrol");if(old!=null)Undo.DestroyObjectImmediate(old.gameObject);
        var oldPublic=gf.Find("Dad Public Patrol");if(oldPublic!=null)Undo.DestroyObjectImmediate(oldPublic.gameObject);
        var root=new GameObject("Dad Public Patrol").transform;root.SetParent(gf,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"Extend Dad patrol to public hallway");
        var points=new Transform[positions.Length];
        for(int i=0;i<points.Length;i++){points[i]=new GameObject("Dad_WP_"+names[i]).transform;points[i].SetParent(root,false);points[i].position=positions[i];}
        Undo.RecordObject(ai,"Bind expanded Dad patrol");ai.waypoints=points;PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
        report.AppendLine($"PASS {positions.Length} validated legs including sofa boarding, route {length:F1} units; starts by leaving the TV room, traverses north/central/south hallway, returns through its unlocked door to sofa. No other-floor points.");
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2DadPublicPatrol.txt",report.ToString());
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Selection.activeGameObject=root.gameObject;
    }
}
