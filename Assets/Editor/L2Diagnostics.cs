using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Read-only report: what blocks each doorway, and where route markers sit.
public static class L2Diagnostics
{
    [MenuItem("House Arrest/L2/Diagnostics Report")]
    public static void Run()
    {
        Physics2D.SyncTransforms();
        foreach (var c in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) c.GenerateGeometry();
        var sb = new StringBuilder();
        var player = GameObject.Find("L2_Player_Alex");
        Collider2D pc = player ? player.GetComponent<Collider2D>() : null;
        sb.AppendLine("PLAYER " + (pc ? pc.GetType().Name + " " + pc.bounds : "none"));
        Vector2 psize = pc ? (Vector2)pc.bounds.size : new Vector2(.6f, .9f);
        foreach (var d in Object.FindObjectsByType<DoorController>(FindObjectsSortMode.None))
        {
            var s = d.solidCollider;
            sb.AppendLine($"DOOR {d.name} pos={d.transform.position} rot={d.transform.eulerAngles.z} scale={d.transform.lossyScale} solid={(s ? s.bounds.ToString() : "-")} open={d.isOpen} locked={d.isLocked} req={d.requiredItem}");
            if (!s) continue;
            var b = s.bounds;
            bool vertical = b.size.y > b.size.x; // thin vertical door => passage is left-right
            foreach (var side in new[] { -1, 1 })
            {
                Vector2 probe = (Vector2)b.center + (vertical ? Vector2.right : Vector2.up) * side * (psize.x * .5f + .35f);
                var hits = Physics2D.OverlapBoxAll(probe, psize * .95f, 0).Where(h => !h.isTrigger && h != s && h != pc).ToArray();
                sb.AppendLine($"   side{side} probe={probe} blockers: " + string.Join(", ", hits.Select(h => h.name + h.bounds)));
            }
            var mid = Physics2D.OverlapBoxAll(b.center, vertical ? new Vector2(.3f, psize.y * .95f) : new Vector2(psize.x * .95f, .3f), 0)
                .Where(h => !h.isTrigger && h != s && h != pc).ToArray();
            sb.AppendLine("   centre blockers: " + string.Join(", ", mid.Select(h => h.name + h.bounds)));
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!(t.name.StartsWith("Item_") || t.name.StartsWith("Window") || t.name.StartsWith("ExitZone") || t.name.StartsWith("Zone_") ||
                  t.name.Contains("Spawn") || t.name.Contains("_WP_") || t.GetComponent<L2RoutePoint>() || t.name.StartsWith("Hiding"))) continue;
            Vector2 p = t.position;
            var floor = t.GetComponentsInParent<Transform>().Last();
            var ground = floor.Find("Ground") ? floor.Find("Ground").GetComponent<Tilemap>() : null;
            bool onFloor = ground && ground.HasTile(ground.WorldToCell(p));
            var block = Physics2D.OverlapPointAll(p).Where(h => !h.isTrigger).Select(h => h.name);
            sb.AppendLine($"MARK {floor.name}/{t.name} at {p} floor={onFloor} solid=[{string.Join(",", block)}]");
        }
        foreach (var name in new[] { "GF", "1F" })
        {
            var f = GameObject.Find(name);
            if (!f) continue;
            sb.AppendLine($"FLOOR {name} pos={f.transform.position}");
            foreach (Transform ch in f.transform)
            {
                var tm = ch.GetComponent<Tilemap>();
                var r = ch.GetComponent<Renderer>();
                sb.AppendLine($"   {ch.name} tilemap={(tm ? tm.cellBounds.ToString() : "-")} col={string.Join("/", ch.GetComponents<Collider2D>().Select(c => c.GetType().Name + (c.enabled ? "" : "(off)")))} bounds={(r ? r.bounds.ToString() : "")}");
            }
        }
        var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2Diag.txt"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, sb.ToString());
        Debug.Log("L2 diagnostics written to " + path);
    }
}
