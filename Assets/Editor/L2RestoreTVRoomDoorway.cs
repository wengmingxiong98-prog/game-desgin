using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Restores the Dad TV room doorway air wall to the version the player could walk through
// (before commit bc08f29): opening 3 units tall (local y 0..3), no horizontal jamb stubs.
public static class L2RestoreTVRoomDoorway
{
    [MenuItem("HouseArrest/L2/Restore TV Room Doorway (player height)")]
    public static void Run()
    {
        var air = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == "AirWall_DadTVRoom");
        if (air == null) { Debug.LogError("[L2] AirWall_DadTVRoom not found"); return; }
        int changed = 0;
        foreach (var e in air.GetComponents<EdgeCollider2D>())
        {
            var p = e.points;
            bool onDoorLine = p.Any(v => Mathf.Abs(v.x + 6f) < .01f);
            if (!onDoorLine) continue;
            // Upper jamb: was (-5.59,2) (-6,2) (-6,5)  -> (-6,3) (-6,5)
            if (p.Any(v => Mathf.Abs(v.y - 5f) < .01f) && p.Any(v => Mathf.Abs(v.y - 2f) < .01f))
            {
                Undo.RecordObject(e, "Restore TV room doorway");
                e.points = new[] { new Vector2(-6f, 3f), new Vector2(-6f, 5f) };
                changed++;
            }
            // Lower jamb: was (-6,-2) (-6,0) (-5.59,0) -> (-6,-2) (-6,0)
            else if (p.Any(v => Mathf.Abs(v.y + 2f) < .01f) && p.Length > 2)
            {
                Undo.RecordObject(e, "Restore TV room doorway");
                e.points = new[] { new Vector2(-6f, -2f), new Vector2(-6f, 0f) };
                changed++;
            }
            // Separate horizontal stub edges added by later rebuilds (y = 0 or 2 between x -6 and the door)
            else if (p.Length == 2 && Mathf.Abs(p[0].y - p[1].y) < .01f && (Mathf.Abs(p[0].y) < .01f || Mathf.Abs(p[0].y - 2f) < .01f)
                     && Mathf.Abs(p[0].x - p[1].x) < 1f)
            {
                Undo.DestroyObjectImmediate(e);
                changed++;
            }
        }
        if (changed > 0)
        {
            EditorSceneManager.MarkSceneDirty(air.gameObject.scene);
            EditorSceneManager.SaveScene(air.gameObject.scene);
        }
        Debug.Log($"[L2] TV room doorway restored ({changed} edge(s) changed)");
        System.IO.File.WriteAllText("Logs/L2TVDoorway.txt", $"changed {changed}\n" + string.Join("\n",
            air.GetComponents<EdgeCollider2D>().Select(e => string.Join(" ", e.points.Select(v => v.ToString())))));
    }
}
