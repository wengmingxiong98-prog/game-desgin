using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class L2StairLowerBoundary
{
    const string Request="Temp/L2StairLowerBoundary.request";
    static L2StairLowerBoundary(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(!File.Exists(Request)||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Request);Run();
    }
    [MenuItem("House Arrest/L2/Repair Lower Stair Boundary")]
    public static void Run()
    {
        var scene=EditorSceneManager.GetActiveScene();
        if(scene.name!="L2_House"||EditorApplication.isPlaying)return;
        var root=GameObject.Find("ZStairs").transform;
        var walls=root.Find("Walls");
        var edges=walls.GetComponents<EdgeCollider2D>();
        Undo.RecordObjects(edges,"Inset lower stair boundary");
        // Continuous outer edge: keep both doorways open; inset the bottom flight and
        // its platform joint so the character's feet remain over the stair artwork.
        var outer=edges.First(e=>e.pointCount==6);
        outer.points=new[]{new Vector2(-6,-7),new Vector2(-15,-10),new Vector2(-18,-10),
            new Vector2(-18,-16.55f),new Vector2(-15,-16.55f),new Vector2(-6,-19.55f)};
        foreach(var edge in edges){edge.enabled=true;edge.isTrigger=false;edge.edgeRadius=.08f;}
        var player=GameObject.Find("L2_Player_Alex").GetComponent<Collider2D>();
        foreach(var edge in edges)Physics2D.IgnoreCollision(player,edge,false);
        Physics2D.SyncTransforms();
        Vector2 a=root.TransformPoint(new Vector2(-15,-16.55f));
        Vector2 b=root.TransformPoint(new Vector2(-6,-19.55f));
        var tangent=(b-a).normalized;var inward=new Vector2(-tangent.y,tangent.x);
        int protectedSamples=0;
        for(int i=1;i<=9;i++)
        {
            Vector2 p=Vector2.Lerp(a,b,i/10f);
            var hit=Physics2D.RaycastAll(p+inward,-inward,2f).Any(h=>h.collider==outer);
            if(hit)protectedSamples++;
        }
        // The opposite rail remains >2 units away; no crossbar is added at either door.
        int openSamples=0;
        for(int i=1;i<=9;i++)
        {
            float t=i/10f;Vector2 p=root.TransformPoint(new Vector2(Mathf.Lerp(-15,-6,t),Mathf.Lerp(-15.5f,-18.5f,t)));
            bool blocked=edges.Any(e=>e.OverlapPoint(p));if(!blocked)openSamples++;
        }
        if(protectedSamples!=9||openSamples!=9)throw new System.Exception("Stair boundary validation failed");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2StairLowerBoundary.txt",$"PASS lower edge 9/9 ray tests; centre passage 9/9 clear; inset .45; edge radius .08; no doorway caps. {a} -> {b}");
        Selection.activeGameObject=walls.gameObject;
        SceneView.lastActiveSceneView?.Frame(new Bounds((a+b)/2,new Vector3(13,7,1)),false);
    }
}

