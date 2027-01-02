using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Half-tile checks for dashes, item throws and spawn points. Only cache static geometry.
internal sealed class L4WalkGrid
{
    readonly Tilemap ground;
    readonly Dictionary<Vector2Int,bool> terrain = new();
    readonly Dictionary<Vector2Int,L4Door> doors = new();
    readonly List<Collider2D> hits = new();
    readonly ContactFilter2D filter = new() { useTriggers = false };
    static Vector2Int Key(Vector2 p) => Vector2Int.RoundToInt(p * 2);
    static Vector2 Center(Vector2Int k) => (Vector2)k * .5f;
    public L4WalkGrid(Tilemap ground) { this.ground = ground; }

    // A straight shortcut must not cross a gap in the floor tilemap.
    internal bool HasGroundAlong(Vector2 from, Vector2 to)
    {
        int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / .4f));
        for (int i = 1; i <= count; i++)
            if (!ground.HasTile(ground.WorldToCell(Vector2.Lerp(from, to, (float)i / count)))) return false;
        return true;
    }

    public bool Walkable(Vector2 p) => Free(Key(p));
    bool Free(Vector2Int k)
    {
        if (!terrain.TryGetValue(k, out bool ok))
        {
            Vector2 p = Center(k);
            ok = ground.HasTile(ground.WorldToCell(p));
            if (ok)
            {
                Physics2D.OverlapBox(p + Vector2.up * .18f, new Vector2(.74f,.38f), 0, filter, hits);
                foreach (var hit in hits)
                {
                    if (hit.TryGetComponent<L4Door>(out var door)) { doors[k]=door; continue; }
                    if (hit.attachedRigidbody && hit.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
                    ok=false;
                    break;
                }
            }
            terrain[k]=ok;
        }
        return ok && (!doors.TryGetValue(k,out var d) || !d.IsLocked);
    }
}
