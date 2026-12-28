using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// L2Grid's half-tile routing, adapted to L4 feet and doors. Only cache static geometry.
internal sealed class L4WalkGrid
{
    readonly Tilemap ground;
    readonly Dictionary<Vector2Int,bool> terrain = new();
    readonly Dictionary<Vector2Int,L4Door> doors = new();
    readonly List<Collider2D> hits = new();
    readonly ContactFilter2D filter = new() { useTriggers = false };
    static readonly Vector2Int[] Directions = {Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
    static Vector2Int Key(Vector2 p) => Vector2Int.RoundToInt(p * 2);
    static Vector2 Center(Vector2Int k) => (Vector2)k * .5f;
    public L4WalkGrid(Tilemap ground) { this.ground = ground; }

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

    public List<Vector2> Route(Vector2 from, Vector2 to)
    {
        var start=Key(from);
        var goal=Key(to);
        var best=start;
        var previous=new Dictionary<Vector2Int,Vector2Int> { [start]=start };
        var queue=new Queue<Vector2Int>();
        queue.Enqueue(start);
        while(queue.Count>0 && previous.Count<18000)
        {
            var k=queue.Dequeue();
            if ((k-goal).sqrMagnitude < (best-goal).sqrMagnitude) best=k;
            if (best==goal) break;
            foreach(var direction in Directions)
            {
                var next=k+direction;
                if (previous.ContainsKey(next) || !Free(next)) continue;
                previous[next]=k;
                queue.Enqueue(next);
            }
        }
        var result=new List<Vector2>();
        for(var k=best;k!=start;k=previous[k]) result.Add(Center(k));
        result.Reverse();
        return result;
    }
}
