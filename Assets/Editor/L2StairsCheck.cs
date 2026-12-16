using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Read-only: samples points along the 1F -> GF stairs and lists what blocks each one.
public static class L2StairsCheck
{
    [MenuItem("House Arrest/L2/Diagnostics: Stairs Walk Check")]
    public static void Run()
    {
        Physics2D.SyncTransforms();
        foreach (var c in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) c.GenerateGeometry();
        var grounds = Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Ground")).ToArray();
        var player = GameObject.Find("L2_Player_Alex").GetComponent<Collider2D>();
        var probe = new Vector2(player.bounds.size.x * .9f, Mathf.Min(1.5f, player.bounds.size.y * .85f));
        var sb = new StringBuilder($"probe {probe}\n");
        var points = new[] { new Vector2(-2, -7.5f), new Vector2(-3.5f, -7.5f), new Vector2(-4.5f, -7.5f), new Vector2(-5.5f, -7.5f), new Vector2(-8, -7.5f),
            new Vector2(-15, -7.5f), new Vector2(-24.5f, -7.5f), new Vector2(-24.5f, -5), new Vector2(-27, 0), new Vector2(-30, 6), new Vector2(-33, 12),
            new Vector2(-31, 20), new Vector2(-27, 27), new Vector2(-24.5f, 30), new Vector2(-24.5f, 32), new Vector2(-23.5f, 32), new Vector2(-22.5f, 32),
            new Vector2(-21.5f, 32), new Vector2(-20, 32), new Vector2(-19, 32) };
        foreach (var p in points)
        {
            var on = grounds.Where(m => m.HasTile(m.WorldToCell(p))).Select(m => m.transform.parent.name + "/" + m.name);
            var hits = Physics2D.OverlapBoxAll(p, probe, 0).Where(h => !h.isTrigger && h != player).Select(h => h.transform.parent != null ? h.transform.parent.name + "/" + h.name : h.name);
            sb.AppendLine($"{p}: ground[{string.Join(",", on)}] blockers[{string.Join(",", hits)}]");
        }
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2StairsCheck.txt")), sb.ToString());
        Debug.Log(sb);
    }
}
