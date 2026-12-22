using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Diagnostic: does a player-sized parent fit at every patrol point of the open L2 scene?
// Writes Logs/L2ParentFootprint.txt
[InitializeOnLoad]
public static class L2ParentFootprintCheck
{
    // One automatic run per editor session (after the next script reload), so it works without clicking the menu.
    static L2ParentFootprintCheck()
    {
        if (SessionState.GetBool("L2ParentFootprintCheck.v3", false)) return;
        SessionState.SetBool("L2ParentFootprintCheck.v3", true);
        EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Run(); };
    }

    [MenuItem("HouseArrest/L2/Parents: Check Patrol Points Fit")]
    public static void Run()
    {
        Physics2D.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var dad in Object.FindObjectsByType<L2DadAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            sb.AppendLine($"DAD {dad.name} at {(Vector2)dad.transform.position}");
            Check(sb, "sofaSpot", dad.sofaSpot, dad.gameObject);
            if (dad.waypoints != null) for (int i = 0; i < dad.waypoints.Length; i++) Check(sb, "wp" + i, dad.waypoints[i], dad.gameObject);
        }
        foreach (var mom in Object.FindObjectsByType<L2MomAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            sb.AppendLine($"MOM {mom.name} at {(Vector2)mom.transform.position}");
            Check(sb, "cookSpot", mom.cookSpot, mom.gameObject);
            if (mom.waypoints != null) for (int i = 0; i < mom.waypoints.Length; i++) Check(sb, "wp" + i, mom.waypoints[i], mom.gameObject);
        }
        System.IO.File.WriteAllText("Logs/L2ParentFootprint.txt", sb.ToString());
        Debug.Log("[L2 Parents] footprint check written to Logs/L2ParentFootprint.txt");
    }

    // Move patrol waypoints (not the sofa / stove seats) that a player-sized parent cannot stand on
    // to the nearest free spot within 1.5 units. Marks the scene dirty; save the scene to keep it.
    [MenuItem("HouseArrest/L2/Parents: Fix Blocked Patrol Points")]
    public static void FixBlocked()
    {
        Physics2D.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var mom in Object.FindObjectsByType<L2MomAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mom.waypoints != null) foreach (var w in mom.waypoints) Nudge(sb, w, mom.gameObject, mom.cookSpot);
        foreach (var dad in Object.FindObjectsByType<L2DadAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (dad.waypoints != null) foreach (var w in dad.waypoints) Nudge(sb, w, dad.gameObject, dad.sofaSpot);
        System.IO.File.AppendAllText("Logs/L2ParentFootprint.txt", "\nFIX\n" + sb);
        Debug.Log("[L2 Parents] " + sb);
    }

    static bool Free(Vector2 point, GameObject owner)
    {
        string floor = L2Floors.FloorOf(owner.transform);
        return !Physics2D.OverlapCapsuleAll(point + L2ParentBody.Offset, L2ParentBody.Size, CapsuleDirection2D.Vertical, 0)
            .Any(c => !c.isTrigger && !c.transform.IsChildOf(owner.transform) && (string.IsNullOrEmpty(floor) || L2Floors.CountsOn(c, floor))
                      && c.GetComponentInParent<PlayerMovement>() == null && c.GetComponentInParent<DoorController>() == null);
    }

    static void Nudge(StringBuilder sb, Transform w, GameObject owner, Transform seat)
    {
        if (w == null) return;
        Vector2 p = w.position;
        if (seat != null && Vector2.Distance(p, seat.position) < .5f) return;   // seats stay where they are
        if (Free(p, owner)) return;
        for (float r = .1f; r <= 1.5f; r += .1f)
            for (int a = 0; a < 24; a++)
            {
                float ang = a * Mathf.PI * 2f / 24f;
                Vector2 q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if (!Free(q, owner)) continue;
                Undo.RecordObject(w, "Nudge patrol point");
                w.position = new Vector3(q.x, q.y, w.position.z);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(w.gameObject.scene);
                sb.AppendLine($"  moved {w.name} {p} -> {q} ({r:0.0})");
                return;
            }
        sb.AppendLine($"  {w.name} {p}: no free spot within 1.5");
    }

    static void Check(StringBuilder sb, string label, Transform t, GameObject owner)
    {
        if (t == null) { sb.AppendLine($"  {label}: null"); return; }
        string floor = L2Floors.FloorOf(owner.transform);
        Vector2 p = (Vector2)t.position + L2ParentBody.Offset;
        var hits = Physics2D.OverlapCapsuleAll(p, L2ParentBody.Size, CapsuleDirection2D.Vertical, 0)
            .Where(c => !c.isTrigger && !c.transform.IsChildOf(owner.transform) && (string.IsNullOrEmpty(floor) || L2Floors.CountsOn(c, floor))
                        && c.GetComponentInParent<PlayerMovement>() == null)
            .Select(c => GetPath(c.transform) + (c.GetComponentInParent<DoorController>() != null ? " [door]" : ""));
        var list = hits.ToList();
        sb.AppendLine($"  {label} {GetPath(t)} {(Vector2)t.position}: " + (list.Count == 0 ? "OK" : "BLOCKED by " + string.Join(" | ", list)));
    }

    static string GetPath(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
}
