using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Diagnostic: can a player-sized parent walk each leg of its patrol (opening unlocked doors on the way)?
// Grid search with the same sweep rules as ParentMotor2D. Writes Logs/L2ParentRoutes.txt
[InitializeOnLoad]
public static class L2ParentRouteCheck
{
    static L2ParentRouteCheck()
    {
        if (SessionState.GetBool("L2ParentRouteCheck.v2", false)) return;
        SessionState.SetBool("L2ParentRouteCheck.v2", true);
        EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Run(); };
    }

    const float Cell = .25f;
    static Vector2 size = L2ParentBody.Size, offset = L2ParentBody.Offset;
    static readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
    static ContactFilter2D filter = new ContactFilter2D { useTriggers = false };

    [MenuItem("HouseArrest/L2/Parents: Check Patrol Routes")]
    public static void Run()
    {
        Physics2D.SyncTransforms();
        var sb = new StringBuilder();
        var doors = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        sb.AppendLine("DOORS");
        foreach (var d in doors.OrderBy(d => L2Floors.FloorOf(d.transform)))
            sb.AppendLine($"  [{L2Floors.FloorOf(d.transform)}] {d.name} at {(Vector2)d.transform.position} locked={d.isLocked} unavailableL2={d.UnavailableInLevel2} open={d.isOpen} parentCanOpen={CanOpen(d, d.solidCollider)}");

        foreach (var mom in Object.FindObjectsByType<L2MomAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string f = L2Floors.FloorOf(mom.transform); if (f == "") f = mom.cookSpot != null ? mom.cookSpot.root.name : "";
            sb.AppendLine($"MOM floor={f}");
            Legs(sb, mom.gameObject, f, mom.cookSpot, mom.waypoints);
            sb.AppendLine("  from stove to every door on her floor:");
            foreach (var d in doors.Where(d => L2Floors.FloorOf(d.transform) == f)) Leg(sb, mom.gameObject, f, "stove", mom.cookSpot.position, d.name, d.transform.position);
        }
        foreach (var dad in Object.FindObjectsByType<L2DadAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string f = L2Floors.FloorOf(dad.transform); if (f == "") f = dad.sofaSpot != null ? dad.sofaSpot.root.name : "";
            sb.AppendLine($"DAD floor={f}");
            Legs(sb, dad.gameObject, f, dad.sofaSpot, dad.waypoints);
            sb.AppendLine("  from sofa to every door on his floor:");
            foreach (var d in doors.Where(d => L2Floors.FloorOf(d.transform) == f)) Leg(sb, dad.gameObject, f, "sofa", dad.sofaSpot.position, d.name, d.transform.position);
        }
        System.IO.File.WriteAllText("Logs/L2ParentRoutes.txt", sb.ToString());
        Debug.Log("[L2 Parents] route check written to Logs/L2ParentRoutes.txt");
    }

    // Which capsule heights get Mom out of the kitchen and Dad out of the TV room (width = player's 0.9)?
    [MenuItem("HouseArrest/L2/Parents: Door Fit Test")]
    public static void DoorFit()
    {
        Physics2D.SyncTransforms();
        var sb = new StringBuilder();
        var doors = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var mom = Object.FindFirstObjectByType<L2MomAI>(FindObjectsInactive.Include);
        var dad = Object.FindFirstObjectByType<L2DadAI>(FindObjectsInactive.Include);
        var kd = doors.First(d => d.name == "Door_Kitchen"); var td = doors.First(d => d.name == "Door_DadTVRoom");
        var dadWp = dad.waypoints;
        foreach (float h in new[] { 2.29f, 2.0f, 1.8f, 1.6f, 1.4f, 1.2f, 1.0f, .72f })
        foreach (float w in new[] { .9f, .7f, .44f })
        {
            size = new Vector2(w, h);
            offset = new Vector2(0f, L2PlayerPhysics.WorldOffset.y - (L2PlayerPhysics.WorldSize.y - h) * .5f); // keep the feet where the player's feet are
            sb.Append($"w={w} h={h}: ");
            Leg(sb, mom.gameObject, "GF", "stove", mom.cookSpot.position, "past Door_Kitchen", (Vector2)kd.transform.position + new Vector2(2.5f, 0));
            sb.Append("            ");
            Leg(sb, dad.gameObject, "1F", "sofa", dad.sofaSpot.position, "Dad_WP_02_Corridor", dadWp[2].position);
        }
        size = L2ParentBody.Size; offset = L2ParentBody.Offset;
        System.IO.File.WriteAllText("Logs/L2ParentDoorFit.txt", sb.ToString());
    }

    static void Legs(StringBuilder sb, GameObject owner, string floor, Transform home, Transform[] wps)
    {
        if (wps == null) return;
        Vector2 prev = home != null ? (Vector2)home.position : (Vector2)owner.transform.position;
        string prevName = home != null ? home.name : "start";
        foreach (var w in wps)
        {
            if (w == null) continue;
            Leg(sb, owner, floor, prevName, prev, w.name, w.position);
            prev = w.position; prevName = w.name;
        }
        if (home != null) Leg(sb, owner, floor, prevName, prev, home.name, home.position);
    }

    static void Leg(StringBuilder sb, GameObject owner, string floor, string an, Vector2 a, string bn, Vector2 b)
    {
        var stuck = new HashSet<Collider2D>(Physics2D.OverlapCapsuleAll(a + offset, size, CapsuleDirection2D.Vertical, 0).Where(c => !c.isTrigger));
        float best; Vector2 bestP; Collider2D blocker;
        bool ok = Search(owner, floor, a, b, stuck, out best, out bestP, out blocker);
        sb.AppendLine(ok ? $"  OK      {an} -> {bn}" : $"  BLOCKED {an} -> {bn}: closest {best:0.0} at {bestP} (blocked near: {Path(blocker)})");
    }

    static bool Search(GameObject owner, string floor, Vector2 a, Vector2 b, HashSet<Collider2D> stuck, out float best, out Vector2 bestP, out Collider2D blocker)
    {
        var seen = new HashSet<Vector2Int> { Vector2Int.zero };
        var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero);
        best = Vector2.Distance(a, b); bestP = a; blocker = null;
        var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        int budget = 60000;
        while (q.Count > 0 && budget-- > 0)
        {
            var k = q.Dequeue(); Vector2 p = a + (Vector2)k * Cell;
            float d = Vector2.Distance(p, b);
            if (d < best) { best = d; bestP = p; }
            if (d < .35f) return true;
            foreach (var dir in dirs)
            {
                var n = k + dir; if (seen.Contains(n)) continue;
                Vector2 np = a + (Vector2)n * Cell;
                if ((np - a).sqrMagnitude > 40f * 40f) continue;
                var hit = Blocked(owner, floor, p, np, stuck);
                if (hit != null) { if (blocker == null || Vector2.Distance(np, b) < best + .5f) blocker = hit; continue; }
                seen.Add(n); q.Enqueue(n);
            }
        }
        return false;
    }

    static Collider2D Blocked(GameObject owner, string floor, Vector2 from, Vector2 to, HashSet<Collider2D> stuck)
    {
        Vector2 delta = to - from;
        Physics2D.CapsuleCast(from + offset, size, CapsuleDirection2D.Vertical, 0, delta.normalized, filter, hits, delta.magnitude + .015f);
        foreach (var h in hits)
        {
            var c = h.collider;
            if (c.transform.IsChildOf(owner.transform) || stuck.Contains(c)) continue;
            if (!string.IsNullOrEmpty(floor) && !L2Floors.CountsOn(c, floor)) continue;
            if (c.CompareTag("Player") || c.GetComponentInParent<PlayerMovement>() != null) continue;
            if (CanOpen(c.GetComponentInParent<DoorController>(), c)) continue;
            return c;
        }
        return null;
    }

    static bool CanOpen(DoorController door, Collider2D c) =>
        door != null && c == door.solidCollider && !door.isLocked && !door.UnavailableInLevel2 &&
        !door.name.StartsWith("Door_Front") && !door.name.StartsWith("Door_Backyard");

    static string Path(Component c) { if (c == null) return "-"; var t = c.transform; var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
}
