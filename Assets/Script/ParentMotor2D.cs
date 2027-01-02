using System.Collections.Generic;
using UnityEngine;

// Both levels submit movement intent from Update. Only FixedUpdate advances the body.
public sealed class ParentMotor2D
{
    const float Cell = .4f, Skin = .015f;
    // Fallback for callers without an authored body.
    public static readonly Vector2 DefaultSize = new Vector2(.44f, .72f);
    Vector2 Size, Offset;
    static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    readonly Rigidbody2D body;
    readonly CapsuleCollider2D shape;
    readonly string floor;
    readonly ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
    // Furniture the body already stands in (sofa seat, kitchen counter). It may walk OUT of these;
    // everything else still blocks. Normal steps never create an overlap, because every step is swept first.
    readonly HashSet<Collider2D> stuckIn = new HashSet<Collider2D>();
    readonly List<Collider2D> overlaps = new List<Collider2D>(8);
    readonly List<Vector2> path = new List<Vector2>();
    readonly Dictionary<Vector2Int, Vector2Int> previous = new Dictionary<Vector2Int, Vector2Int>();
    readonly Dictionary<Vector2Int, int> cost = new Dictionary<Vector2Int, int>();
    readonly SortedSet<(int score, int h, int x, int y)> open = new SortedSet<(int,int,int,int)>();
    float speed, retryAt, nextPlan, arrival;
    int searchBudget = 1800;
    public int SearchBudget { get => searchBudget; set => searchBudget = Mathf.Max(200, value); }
    Vector2 goal, plannedGoal;
    public Vector2 Direction { get; private set; }
    public bool Blocked { get; private set; }

    // L4 keeps its dynamic body and horizontal foot capsule for dash physics.
    readonly L4WalkGrid levelGrid;
    internal ParentMotor2D(Rigidbody2D existingBody, CapsuleCollider2D feet, L4WalkGrid grid)
    {
        body = existingBody;
        shape = feet;
        levelGrid = grid;
        var scale = feet.transform.lossyScale;
        Size = Vector2.Scale(feet.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        Offset = feet.transform.TransformVector(feet.offset);
        SearchBudget = 8000;
    }

    public void InvalidatePath()
    {
        path.Clear();
        retryAt = nextPlan = 0;
        Blocked = false;
    }

    public ParentMotor2D(GameObject owner, string floorName)
        : this(owner, floorName, DefaultSize, Vector2.zero, null) { }

    // worldSize / worldOffset are in world units (independent of the owner's scale).
    // existing: a capsule already authored on the owner (Level 2 parents carry one like the player); null = add one.
    public ParentMotor2D(GameObject owner, string floorName, Vector2 worldSize, Vector2 worldOffset, CapsuleCollider2D existing)
    {
        floor = floorName;
        body = owner.GetComponent<Rigidbody2D>();
        if (body == null) body = owner.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0;
        body.freezeRotation = true;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        // Keep the original L3 pickpocket trigger separate from the movement collider.
        shape = existing != null ? existing : owner.AddComponent<CapsuleCollider2D>();
        shape.direction = CapsuleDirection2D.Vertical;
        shape.isTrigger = false;
        shape.enabled = true;
        SetFootprint(worldSize, worldOffset);
    }

    // Keep the physical capsule and the pathfinder's sweeps in sync on pose changes.
    public void SetFootprint(Vector2 worldSize, Vector2 worldOffset)
    {
        if (Size == worldSize && Offset == worldOffset) return;
        Size = worldSize;
        Offset = worldOffset;
        path.Clear();
        retryAt = nextPlan = 0;
        Blocked = false;
        var scale = shape.transform.lossyScale;
        float sx = Mathf.Max(1e-4f, Mathf.Abs(scale.x)), sy = Mathf.Max(1e-4f, Mathf.Abs(scale.y));
        shape.size = new Vector2(Size.x / sx, Size.y / sy);
        shape.offset = new Vector2(Offset.x / sx, Offset.y / sy);
    }

    // resolveOverlap = false keeps the body on an authored seat (sofa, stove) even if it overlaps the furniture;
    // the parent can still walk out of it afterwards.
    public void Reset(Vector2 position, bool resolveOverlap = true)
    {
        body.position = position;
        // Authored sofa and cooking anchors can sit inside the furniture footprint.
        // Resolve the initial overlap at spawn/reset only, never warp on a chase step.
        Physics2D.SyncTransforms();
        for (int pass = 0; pass < 5 && shape.enabled && resolveOverlap; pass++)
        {
            bool corrected = false;
            foreach (var c in Physics2D.OverlapCapsuleAll(body.position + Offset, Size, CapsuleDirection2D.Vertical, 0))
            {
                if (c.isTrigger || Ignore(c) || c.attachedRigidbody != null && c.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
                var gap = shape.Distance(c);
                if (!gap.isValid || !gap.isOverlapped) continue;
                body.position += gap.normal * (gap.distance - Skin * 2);
                corrected = true;
            }
            if (!corrected) break;
        }
        path.Clear();
        Direction = Vector2.zero;
        speed = retryAt = nextPlan = 0;
        Blocked = false;
    }

    public void Stop() => speed = 0;

    // Body-to-body contact. With player-sized capsules the centres can stay farther apart than the
    // catch distance (side by side ~0.9, stacked ~2.3), so a catch also counts when the bodies touch.
    public bool Touching(Collider2D other, float gap)
    {
        if (other == null || shape == null || !shape.enabled || !other.enabled) return false;
        var d = shape.Distance(other);
        return d.isValid && d.distance <= gap;
    }

    public bool Seek(Vector2 target, float rate, float tolerance)
    {
        if ((goal - target).sqrMagnitude > .25f)
        {
            path.Clear();
            retryAt = 0;
            Blocked = false;
        }
        goal = target;
        arrival = tolerance;
        bool arrived = (body.position - goal).sqrMagnitude <= tolerance * tolerance;
        speed = arrived ? 0 : rate;
        return arrived;
    }

    void RefreshStuck()
    {
        stuckIn.Clear();
        if (!shape.enabled) return;
        overlaps.Clear();
        shape.Overlap(filter, overlaps);
        foreach (var c in overlaps)
        {
            if (c == null || c.isTrigger) continue;
            // Only the authored cooking/sofa poses may intersect furniture. A grazing
            // contact with a composite wall must never exempt the entire floor.
            if (c.name == "Solid Footprint" || c.name == "Sofa Floor Footprint")
                stuckIn.Add(c);
        }
    }

    bool Ignore(Collider2D c) => c.attachedRigidbody == body || stuckIn.Contains(c) ||
        (!string.IsNullOrEmpty(floor) && !L2Floors.CountsOn(c, floor));

    static bool CanOpen(DoorController door, Collider2D c) =>
        door != null && c == door.solidCollider && !door.isLocked && !door.UnavailableInLevel2 &&
        !door.name.StartsWith("Door_Front") && !door.name.StartsWith("Door_Backyard");

    // Test swept edges, not just grid centres. An edge collider may sit between two clear cells.
    bool Clear(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        if (delta.sqrMagnitude < .000001f) return true;
        if (levelGrid != null && !levelGrid.HasGroundAlong(from, to)) return false;
        Physics2D.CapsuleCast(from + Offset, Size, shape.direction, 0, delta.normalized,
            filter, hits, delta.magnitude + Skin);
        foreach (var hit in hits)
        {
            var c = hit.collider;
            if (Ignore(c) || c.CompareTag("Player") || c.GetComponentInParent<PlayerMovement>() != null) continue;
            if (levelGrid != null)
            {
                if (c.TryGetComponent<L4Door>(out var gate)) { if (!gate.IsLocked) continue; return false; }
                if (c.attachedRigidbody && c.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            }
            else if (CanOpen(c.GetComponentInParent<DoorController>(), c)) continue;
            if (hit.distance == 0 && from == body.position && Separating(c, delta)) continue;
            return false;
        }
        return true;
    }

    bool Separating(Collider2D other, Vector2 step)
    {
        var gap = shape.Distance(other);
        return gap.isValid && Vector2.Dot(gap.normal, step) < 0;
    }

    int Estimate(Vector2 point) => Mathf.FloorToInt(Vector2.Distance(point, goal) / Cell);

    // Bounded A* in local world coordinates, including furniture and dynamic door states.
    void Plan(Vector2 start)
    {
        path.Clear();
        plannedGoal = goal;
        nextPlan = Time.fixedTime + .25f;
        previous.Clear();
        cost.Clear();
        open.Clear();
        cost[Vector2Int.zero] = 0;
        open.Add((Estimate(start), Estimate(start), 0, 0));
        Vector2Int best = default;
        float closest = (goal - start).sqrMagnitude;
        // Big enough to route across a whole floor and through doors (a noise in the hall, the player in another room).
        int budget = searchBudget;
        while (open.Count > 0 && budget-- > 0)
        {
            var top = open.Min;
            open.Remove(top);
            var key = new Vector2Int(top.x, top.y);
            int g = cost[key];
            if (g + top.h != top.score) continue;
            Vector2 here = start + (Vector2)key * Cell;
            float distance = (here - goal).sqrMagnitude;
            if (distance < closest) { best = key; closest = distance; }
            if (distance <= arrival * arrival || (distance < 1f && Clear(here, goal)))
            {
                best = key;
                break;
            }
            foreach (var dir in Steps)
            {
                var next = key + dir;
                if (cost.TryGetValue(next, out int old) && old <= g + 1) continue;
                Vector2 point = start + (Vector2)next * Cell;
                if (!Clear(here, point)) continue;
                previous[next] = key;
                cost[next] = g + 1;
                int h = Estimate(point);
                open.Add((g + 1 + h, h, next.x, next.y));
            }
        }
        // Stored in reverse so consuming a corner never shifts the list.
        for (var k = best; k != Vector2Int.zero; k = previous[k])
            path.Add(start + (Vector2)k * Cell);
        if (path.Count == 0) { Blocked = true; retryAt = Time.fixedTime + .45f; }
    }

#if UNITY_EDITOR
    // Use a fresh motor for edit-mode probes so no live chase path is changed.
    internal bool CanReachForTest(Vector2 from, Vector2 to)
    {
        goal = to;
        arrival = .31f;
        if (Clear(from, to)) return true;
        Plan(from);
        return path.Count > 0 && (path[0] - goal).sqrMagnitude < 1f && Clear(path[0], goal);
    }
#endif

    public void Tick()
    {
        Direction = Vector2.zero;
        if (speed <= 0 || !shape.enabled || !body.simulated || Time.fixedTime < retryAt) return;
        RefreshStuck();
        Vector2 here = body.position;
        if ((here - goal).sqrMagnitude <= arrival * arrival) return;
        Blocked = false;
        Vector2 target = goal;
        if (Clear(here, goal)) path.Clear();
        else
        {
            while (path.Count > 0 && (here - path[path.Count - 1]).sqrMagnitude < .0001f)
                path.RemoveAt(path.Count - 1);
            if (path.Count == 0 || (Time.fixedTime >= nextPlan && (goal - plannedGoal).sqrMagnitude > .36f))
                Plan(here);
            if (path.Count == 0) return;
            while (path.Count > 1 && Clear(here, path[path.Count - 2])) path.RemoveAt(path.Count - 1);
            target = path[path.Count - 1];
        }
        Vector2 delta = target - here;
        float step = Mathf.Min(speed * Time.fixedDeltaTime, delta.magnitude);
        Vector2 dir = delta.normalized;
        // A stale path cannot authorize movement. Sweep the actual body again every physics step.
        shape.Cast(dir, filter, hits, step + Skin);
        foreach (var hit in hits)
        {
            Collider2D c = hit.collider;
            if (Ignore(c) || (hit.distance == 0 && Separating(c, dir))) continue;
            // Shape casts can report the upstairs player even with pairwise collision disabled.
            if (!string.IsNullOrEmpty(floor) && c.GetComponentInParent<L2FrontDoorRoute>() is L2FrontDoorRoute player &&
                !string.IsNullOrEmpty(player.CurrentFloor) && player.CurrentFloor != floor) continue;
            if (levelGrid != null && c.TryGetComponent<L4Door>(out var gate))
            {
                if (!gate.IsLocked && gate.TrySetOpen(true)) return;
                path.Clear();
                return;
            }
            var door = levelGrid == null ? c.GetComponentInParent<DoorController>() : null;
            if (CanOpen(door, c))
            {
                door.SetOpen(true);
                return;
            }
            step = Mathf.Min(step, Mathf.Max(0, hit.distance - Skin));
        }
        if (step < .00001f)
        {
            path.Clear();
            retryAt = Time.fixedTime + .1f;
            return;
        }
        Direction = dir;
        if (levelGrid != null) body.linearVelocity = dir * (step / Time.fixedDeltaTime);
        else body.MovePosition(here + dir * step);
    }
}
