using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
[InitializeOnLoad]
public static class L2BlockerProbe
{
    static double next;
    static L2BlockerProbe(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if (!EditorApplication.isPlaying && File.Exists("Temp/L2RemovePhantomDesk.request") && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            File.Delete("Temp/L2RemovePhantomDesk.request");
            var scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if(scene.name!="L2_House")return;
            var desk=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(t=>t.name.StartsWith("CraftingDesk (") && t.root.name=="GF");
            var boxes=desk.GetComponents<Collider2D>();
            foreach(var box in boxes){Undo.RecordObject(box,"Remove obsolete desk obstruction");box.isTrigger=true;PrefabUtility.RecordPrefabInstancePropertyModifications(box);}
            Physics2D.SyncTransforms();
            if(boxes.Any(box=>!box.isTrigger))throw new System.Exception("Obsolete desk collider remains solid");
            int craftPoints=Object.FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).Count(p=>p.Kind==L2RoutePoint.Action.Craft);
            if(craftPoints==0)throw new System.Exception("Craft point missing");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2PhantomDeskFix.txt",$"PASS obsolete desk colliders {boxes.Length} converted to triggers; crafting points retained {craftPoints}; no gameplay script changes.");
            Selection.activeGameObject=desk.gameObject;
        }
        if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup<next||File.Exists("Logs/L2PhantomDeskFix.txt"))return;
        next=EditorApplication.timeSinceStartup+1;
        var player=Object.FindFirstObjectByType<L2FrontDoorRoute>();if(player==null)return;
        var body=player.GetComponent<Collider2D>();if(body==null)return;
        var sb=new StringBuilder($"Player {player.transform.position} collider {body.bounds} floor {player.CurrentFloor}\n");
        var contacts=new ContactPoint2D[32];int count=body.GetContacts(contacts);
        for(int i=0;i<count;i++)sb.AppendLine($"CONTACT {Path(contacts[i].collider.transform)} / {Path(contacts[i].otherCollider.transform)} at {contacts[i].point}");
        foreach(var c in Physics2D.OverlapBoxAll(body.bounds.center,body.bounds.size+Vector3.one*2,0).Where(c=>c!=body&&!c.isTrigger))
            sb.AppendLine($"NEAR {Path(c.transform)} {c.GetType().Name} bounds {c.bounds} ignored={Physics2D.GetIgnoreCollision(body,c)} floor={L2Floors.FloorOf(c.transform)}");
        Directory.CreateDirectory("Logs");File.WriteAllText("Logs/L2BlockerProbe.txt",sb.ToString());
    }
    static string Path(Transform t)=>t.parent==null?t.name:Path(t.parent)+"/"+t.name;
}

