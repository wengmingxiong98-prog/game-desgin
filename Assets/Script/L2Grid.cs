using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Small grid path finder for Level 2 NPCs: walks on the floor's Ground tiles and avoids
// solid colliders (AirWall, furniture). Unlocked doors are passable (the NPC opens them); locked doors block.
public static class L2Grid
{
    const float Cell = .5f;
    static readonly Dictionary<Tilemap, Dictionary<Vector2Int, bool>> Cache = new Dictionary<Tilemap, Dictionary<Vector2Int, bool>>();
    static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.y / Cell));
    static Vector2 Pos(Vector2Int k) => new Vector2(k.x * Cell, k.y * Cell);

    public static bool Walkable(Tilemap ground, Vector2 p)
    {
        if (!Cache.TryGetValue(ground, out var map)) Cache[ground] = map = new Dictionary<Vector2Int, bool>();
        var k = Key(p);
        if (map.TryGetValue(k, out bool ok)) return ok;
        ok = ground.HasTile(ground.WorldToCell(Pos(k)));
        if (ok)
            foreach (var hit in Physics2D.OverlapBoxAll(Pos(k), new Vector2(.45f, .8f), 0))
            {
                if (hit.isTrigger || hit.GetComponentInParent<L2FrontDoorRoute>() != null) continue;
                if (!L2Floors.CountsOn(hit, ground.transform.root.name)) continue;   // other floor
                var door = hit.GetComponentInParent<DoorController>();
                if (door != null && !door.isLocked) continue;   // NPCs open unlocked doors; locked ones block
                ok = false; break;
            }
        map[k] = ok;
        return ok;
    }

    public static List<Vector2> FindPath(Tilemap ground, Vector2 from, Vector2 to)
    {
        var start = Key(from); var goal = Key(to);
        var prev = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        var best = start; float bestDistance = (start - goal).sqrMagnitude;
        while (queue.Count > 0 && prev.Count < 20000)
        {
            var k = queue.Dequeue();
            float d = (k - goal).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = k; }
            if (d == 0) break;
            foreach (var dir in Dirs)
            {
                var n = k + dir;
                if (prev.ContainsKey(n) || !Walkable(ground, Pos(n))) continue;
                prev[n] = k; queue.Enqueue(n);
            }
        }
        var cells = new List<Vector2>();
        for (var k = best; ; k = prev[k]) { cells.Add(Pos(k)); if (k == start) break; }
        cells.Reverse();
        var path = new List<Vector2>();
        for (int i = 1; i < cells.Count; i++)
            if (i == cells.Count - 1 || (cells[i] - cells[i - 1]) != (cells[i + 1] - cells[i])) path.Add(cells[i]);
        if (best == goal) { if (path.Count > 0) path[path.Count - 1] = to; else path.Add(to); }
        return path;
    }
}
