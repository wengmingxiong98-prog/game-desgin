using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Stacked floors + Z-shaped stairwell going DOWN from 1F (spawn floor) to GF.
//  * GF is moved so it overlaps 1F, a bit lower; L2Floors shows only the floor the player is on.
//  * Cells/units relative to 1F (x right, y up), slope 1:3 (about 18 degrees):
//      flight A (1F)  from the 1F doorway (x -6, y -10..-7) down-left to x -15 (y -13..-10)
//      platform       x -18..-15, y -17..-10 (turn point, plain floor)
//      flight B (GF)  from the platform (x -15, y -17..-14) down-right to the GF doorway (x -6, y -20..-17)
//    Flights use the angled stair art (a copy of "Angled Stair Grid"), mirrored for flight B.
//    Trigger_1F = flight A + upper platform, Trigger_GF = flight B + lower platform; crossing the
//    middle of the platform switches the floor and the stairs turn back (Z).
//  * The old StairCorridor stays switched off, not deleted.
public static class L2ZStairsBuilder
{
    const float RunLen = 9f, Drop = 3f, Width = 3f;        // flight length 9 (1.5x the first version)
    const float DoorX = -6f, PlatX0 = -18f, PlatX1 = -15f;
    const float ATop = -7f;                              // top of the 1F doorway
    static float ABotEnd => ATop - Drop;                 // top edge of flight A at the platform (-10)
    static float BTopEnd => ABotEnd - Width - 1f;        // top edge of flight B at the platform (-14)
    static float BDoorTop => BTopEnd - Drop;             // top of the GF doorway (-17)
    static float PlatTop => ABotEnd;                      // -10
    static float PlatBot => BTopEnd - Width;             // -17
    static float Mid => ABotEnd - Width;                 // -13: below = neutral band down to -14
    static Vector2Int Offset1F => new Vector2Int(-30, Mathf.RoundToInt(BDoorTop) - (-6 + 1));   // GF row -6 top -> -17

    [MenuItem("House Arrest/L2/Build Stacked Floors + Z Stairs")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "L2_House") { Debug.LogError("Open L2_House first."); return; }
        if (EditorApplication.isPlaying) { Debug.LogError("Stop Play mode first."); return; }
        var report = new StringBuilder();
        var gf = GameObject.Find("1F").transform;
        var f1 = GameObject.Find("GF").transform;
        var gfAir = gf.Find("AirWall").GetComponent<Tilemap>();
        var f1Air = f1.Find("AirWall").GetComponent<Tilemap>();
        var gfGround = gf.Find("Ground").GetComponent<Tilemap>();
        TileBase solid = FirstTile(gfAir);

        // ---- 1. overlap GF with 1F, a little lower ----
        Vector3 target = gf.position + new Vector3(Offset1F.x, Offset1F.y, 0);
        Vector3 delta = target - f1.position;
        if (delta.sqrMagnitude > 1e-6f)
        {
            Undo.RecordObject(f1, "Stack floors"); f1.position = target;
            foreach (var t in OneFloorExtras())
            {
                Undo.RecordObject(t, "Stack floors"); t.position += delta;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                report.AppendLine($"moved {t.name} with GF");
            }
        }
        report.AppendLine($"GF root at {f1.position} (1F {gf.position}), delta {delta}");

        // ---- 2. nook walls: only the flight doorways stay open (1F rows -10..-8, GF rows -8..-6) ----
        Undo.RecordObject(gfAir, "Z stairs"); Undo.RecordObject(f1Air, "Z stairs");
        foreach (var c in new[] { (-6, -11), (-6, -7), (-6, -6), (-6, -5), (-6, -4), (-5, -11), (-4, -11), (-3, -11), (-2, -11), (-1, -11), (0, -11), (1, -11) })
            gfAir.SetTile(new Vector3Int(c.Item1, c.Item2, 0), solid);
        for (int y = -10; y <= -8; y++) gfAir.SetTile(new Vector3Int(-6, y, 0), null);
        foreach (var c in new[] { (24, -3), (24, -4), (24, -5), (24, -9), (24, -10), (24, -11), (25, -10), (26, -10) })
            f1Air.SetTile(new Vector3Int(c.Item1, c.Item2, 0), solid);
        for (int y = -8; y <= -6; y++) f1Air.SetTile(new Vector3Int(24, y, 0), null);
        Refresh(gfAir); Refresh(f1Air);
        var gp = (Vector2)gf.position;
        report.AppendLine(CutEdges(gf, new Rect(gp + new Vector2(DoorX - .3f, ATop - Width + .02f), new Vector2(.6f, Width - .04f))));
        report.AppendLine(CutEdges(f1, new Rect(gp + new Vector2(DoorX - .3f, BDoorTop - Width + .02f), new Vector2(.6f, Width - .04f))));

        // ---- 3. stairwell (shared by both floors) ----
        var old = GameObject.Find("ZStairs");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject("ZStairs");
        Undo.RegisterCreatedObjectUndo(root, "Z stairs");
        root.transform.position = gf.position;
        root.AddComponent<Grid>().cellSize = Vector3.one;

        // Corner points of the walkable shapes.
        var flightA = new[] { new Vector2(DoorX, ATop), new Vector2(PlatX1, ABotEnd), new Vector2(PlatX1, ABotEnd - Width), new Vector2(DoorX, ATop - Width) };
        var flightB = new[] { new Vector2(PlatX1, BTopEnd), new Vector2(DoorX, BDoorTop), new Vector2(DoorX, BDoorTop - Width), new Vector2(PlatX1, BTopEnd - Width) };
        var platform = new Rect(PlatX0, PlatBot, PlatX1 - PlatX0, PlatTop - PlatBot);

        // Platform: plain floor (as before).
        var groundRenderer = gfGround.GetComponent<TilemapRenderer>();
        var floorMap = NewMap(root.transform, "Ground", groundRenderer, 0);
        TileBase floorTile = MostCommon(gfGround);
        for (int x = (int)PlatX0; x < (int)PlatX1; x++) for (int y = (int)PlatBot; y < (int)PlatTop; y++) floorMap.SetTile(new Vector3Int(x, y, 0), floorTile);
        // Under the flights: hidden floor cells so the path finders know they are walkable.
        var under = NewMap(root.transform, "Ground (under flights, hidden)", groundRenderer, 0);
        under.GetComponent<TilemapRenderer>().enabled = false;
        int underCount = 0;
        for (int x = (int)PlatX1 - 1; x <= (int)DoorX; x++)
            for (int y = (int)BDoorTop - 4; y <= (int)ATop + 1; y++)
            {
                var c = new Vector2(x + .5f, y + .5f);
                if (Inside(flightA, c) || Inside(flightB, c)) { under.SetTile(new Vector3Int(x, y, 0), floorTile); underCount++; }
            }

        // Flight art: the angled stair art, fitted to each flight.
        var art = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Angled Stair Grid" && t.root.name == "StairCorridor");
        if (art != null)
        {
            FitArt(art.gameObject, root.transform, "Flight_A (1F)", flightA, mirror: false, report);
            FitArt(art.gameObject, root.transform, "Flight_B (GF)", flightB, mirror: true, report);
        }
        else report.AppendLine("Angled Stair Grid not found: flights have no art!");

        // Side walls: smooth edge colliders along the slopes and around the platform.
        var walls = new GameObject("Walls");
        walls.transform.SetParent(root.transform, false);
        walls.AddComponent<EdgeCollider2D>().points = new[] { flightA[0], flightA[1], new Vector2(PlatX0, PlatTop), new Vector2(PlatX0, PlatBot), flightB[3], flightB[2] };
        walls.AddComponent<EdgeCollider2D>().points = new[] { flightA[3], flightA[2], flightB[0], flightB[1] };

        // Floor triggers: centre of the player decides.
        PolyTrigger(root.transform, "Trigger_1F", "1F", flightA);
        PolyTrigger(root.transform, "Trigger_1F_platform", "1F", RectPts(PlatX0, Mid, PlatX1, PlatTop));
        PolyTrigger(root.transform, "Trigger_GF", "GF", flightB);
        PolyTrigger(root.transform, "Trigger_GF_platform", "GF", RectPts(PlatX0, PlatBot, PlatX1, Mid - 1));
        PolyTrigger(root.transform, "Trigger_1F_door", "1F", RectPts(DoorX, ATop - Width, DoorX + 1, ATop));
        PolyTrigger(root.transform, "Trigger_GF_door", "GF", RectPts(DoorX, BDoorTop - Width, DoorX + 1, BDoorTop));

        // Landing marks on the platform (autoplay bot and the route check).
        float cx = (PlatX0 + PlatX1) / 2f;
        foreach (var (n, y) in new[] { ("Landing_1F", PlatTop - 1.5f), ("Landing_Mid", Mid - .5f), ("Landing_GF", PlatBot + 1.5f) })
        {
            var mark = new GameObject(n);
            mark.transform.SetParent(root.transform, false);
            mark.transform.localPosition = new Vector3(cx, y, 0);
        }
        report.AppendLine($"flights {RunLen}x{Drop} (width {Width}), platform {platform}, hidden floor cells under flights {underCount}");

        // ---- 4. floor manager, old stairs and blockers off ----
        var mgr = Object.FindFirstObjectByType<L2Floors>();
        if (mgr == null) { var m = new GameObject("L2Floors"); Undo.RegisterCreatedObjectUndo(m, "Z stairs"); mgr = m.AddComponent<L2Floors>(); }
        mgr.startFloor = "1F";
        var corridor = GameObject.Find("StairCorridor");
        if (corridor != null) { Undo.RecordObject(corridor, "Z stairs"); corridor.SetActive(false); report.AppendLine("StairCorridor (angled ramp) switched off"); }
        foreach (var t in gf.GetComponentsInChildren<Transform>(true).Concat(f1.GetComponentsInChildren<Transform>(true)))
            if (t.name.StartsWith("Closed Old Stair") && t.gameObject.activeSelf)
            { Undo.RecordObject(t.gameObject, "Z stairs"); t.gameObject.SetActive(false); report.AppendLine("switched off blocker " + t.root.name + "/" + t.name); }
        foreach (var p in Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.Kind == L2RoutePoint.Action.Stairs && p.gameObject.activeSelf)
            { Undo.RecordObject(p.gameObject, "Z stairs"); p.gameObject.SetActive(false); report.AppendLine("teleport stairs point off: " + p.name); }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2ZStairs.txt")), report.ToString());
        Debug.Log("Z stairs built.\n" + report);
    }

    static Vector2[] RectPts(float x0, float y0, float x1, float y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

    static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        return inside;
    }

    static void PolyTrigger(Transform parent, string name, string floor, Vector2[] pts)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var poly = go.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        poly.points = pts;
        go.AddComponent<L2FloorTrigger>().floor = floor;
    }

    // Copies the angled stair art and stretches it over a flight (a parallelogram with vertical ends).
    static void FitArt(GameObject source, Transform root, string name, Vector2[] q, bool mirror, StringBuilder report)
    {
        // q: top-left, top-right, bottom-right, bottom-left (flight A) or the mirrored order (flight B).
        Vector2 lowEnd = (q[1] + q[2]) / 2f, highEnd = (q[0] + q[3]) / 2f;   // A: q[1..2] is the platform end
        var axis = lowEnd - highEnd;
        float length = axis.magnitude;
        float angle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
        float perpWidth = Width * Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));

        var wrap = new GameObject(name).transform;
        wrap.SetParent(root, false);
        wrap.localPosition = (lowEnd + highEnd) / 2f;
        // Flight A runs from the door (right) to the platform (left): use the art as it was for A,
        // and its mirror image for B.
        float slope = Mathf.Atan2(Mathf.Abs(axis.y), Mathf.Abs(axis.x)) * Mathf.Rad2Deg;   // ~18.4
        wrap.localRotation = Quaternion.Euler(0, 0, mirror ? -slope : slope);
        wrap.localScale = new Vector3(mirror ? -1 : 1, 1, 1);
        // Each flight's art belongs to its floor: on GF the 1F flight is hidden and vice versa
        // (the platform, walls and triggers stay shared).
        wrap.gameObject.AddComponent<L2FloorMember>().floor = mirror ? "GF" : "1F";

        // align (scale along/across the flight) -> copy (rotated so the art's long axis is along x)
        var align = new GameObject("Fit").transform;
        align.SetParent(wrap, false);
        var copy = Object.Instantiate(source, align);
        copy.name = "Stair Art";
        copy.SetActive(true);
        copy.transform.localPosition = Vector3.zero; copy.transform.localRotation = Quaternion.identity; copy.transform.localScale = Vector3.one;
        var maps = copy.GetComponentsInChildren<Tilemap>(true);
        List<Vector2> Corners()
        {
            var list = new List<Vector2>();
            foreach (var m in maps)
            {
                var cs = m.layoutGrid != null ? m.layoutGrid.cellSize : Vector3.one;
                foreach (var c in m.cellBounds.allPositionsWithin)
                {
                    if (!m.HasTile(c)) continue;
                    var o = m.CellToLocal(c);
                    foreach (var d in new[] { Vector3.zero, new Vector3(cs.x, 0), new Vector3(0, cs.y), new Vector3(cs.x, cs.y) })
                        list.Add(align.InverseTransformPoint(m.transform.TransformPoint(o + d)));
                }
            }
            return list;
        }
        // Main direction of the art (principal axis of its tiles).
        var pts = Corners();
        var mean = new Vector2(pts.Average(p => p.x), pts.Average(p => p.y));
        float cxx = pts.Average(p => (p.x - mean.x) * (p.x - mean.x)), cyy = pts.Average(p => (p.y - mean.y) * (p.y - mean.y)), cxy = pts.Average(p => (p.x - mean.x) * (p.y - mean.y));
        float phi = .5f * Mathf.Atan2(2 * cxy, cxx - cyy) * Mathf.Rad2Deg;
        copy.transform.localRotation = Quaternion.Euler(0, 0, -phi);
        pts = Corners();
        float minX = pts.Min(p => p.x), maxX = pts.Max(p => p.x), minY = pts.Min(p => p.y), maxY = pts.Max(p => p.y);
        float w = maxX - minX, h = maxY - minY;
        copy.transform.localPosition = new Vector3(-(minX + maxX) / 2f, -(minY + maxY) / 2f, 0);
        align.localScale = new Vector3(length / w, perpWidth / h, 1);
        // Art stays visual only.
        foreach (var col in copy.GetComponentsInChildren<Collider2D>(true)) col.enabled = false;
        report.AppendLine($"{name}: art axis {phi:0.0} deg, {w:0.00}x{h:0.00} -> {length:0.00} long, {perpWidth:0.00} wide, angle {wrap.localEulerAngles.z:0.0}");
    }

    [MenuItem("House Arrest/L2/Diagnostics: Z Stairs Cells")]
    public static void Diagnose()
    {
        var sb = new StringBuilder();
        var gf = GameObject.Find("1F").transform;
        Physics2D.SyncTransforms();
        foreach (var c in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) c.GenerateGeometry();
        var grounds = Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Ground")).ToArray();
        var probe = new Vector2(.6f, 1.2f);
        var player = GameObject.Find("L2_Player_Alex");
        var pc = player != null ? player.GetComponent<Collider2D>() : null;
        if (pc != null) { probe = (Vector2)pc.bounds.size * .95f; sb.AppendLine("probe " + probe); }
        foreach (var floor in new[] { "1F", "GF" })
        {
            sb.AppendLine("== " + floor);
            var rows = floor == "1F" ? new[] { -9f, -8.5f } : new[] { -5f, -4.5f };
            foreach (var ry in rows)
            for (float x = -15f; x <= 2f; x += 1f)
            {
                var w = (Vector2)gf.position + new Vector2(x + .5f, ry);
                bool ground = grounds.Any(m => L2Floors.CountsOn(m, floor) && m.HasTile(m.WorldToCell(w)));
                var hits = Physics2D.OverlapBoxAll(w, probe, 0).Where(h => !h.isTrigger && h != pc && L2Floors.CountsOn(h, floor))
                    .Select(h => h.transform.root.name + "/" + h.name).Distinct();
                sb.AppendLine($"cell x {x} y {ry}: ground {ground} blocked by [{string.Join(", ", hits)}]");
            }
        }
        sb.AppendLine("== 1F door column, small probe");
        var small = probe * .7f;
        for (float y = -11f; y <= -3f; y += .5f)
            for (float x = -1f; x <= 3f; x += .5f)
            {
                var w = (Vector2)gf.position + new Vector2(x, y);
                var hits = Physics2D.OverlapBoxAll(w, small, 0).Where(h => !h.isTrigger && h != pc && L2Floors.CountsOn(h, "1F"))
                    .Select(h => h.name).Distinct();
                sb.AppendLine($"({x},{y}) [{string.Join(", ", hits)}]");
            }
        // BFS like the route builder (1F context) from the player; report reached cells near the stairwell.
        {
            const float cs = .25f;
            var start = new Vector2Int(Mathf.RoundToInt(player.transform.position.x / cs), Mathf.RoundToInt(player.transform.position.y / cs));
            bool Walk(Vector2 w)
            {
                if (!grounds.Any(m => L2Floors.CountsOn(m, "1F") && m.HasTile(m.WorldToCell(w)))) return false;
                foreach (var h in Physics2D.OverlapBoxAll(w, small, 0))
                {
                    if (h.isTrigger || h == pc || !L2Floors.CountsOn(h, "1F")) continue;
                    var dc = h.GetComponentInParent<DoorController>();
                    if (dc != null && !dc.isLocked) continue;
                    return false;
                }
                return true;
            }
            var seen = new HashSet<Vector2Int> { start }; var q = new Queue<Vector2Int>(); q.Enqueue(start);
            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (q.Count > 0 && seen.Count < 200000)
            {
                var k = q.Dequeue();
                foreach (var d in dirs) { var n = k + d; if (seen.Contains(n) || !Walk(new Vector2(n.x * cs, n.y * cs))) continue; seen.Add(n); q.Enqueue(n); }
            }
            sb.AppendLine($"BFS reached {seen.Count} cells from {player.transform.position - gf.position}");
            var rel = seen.Select(k => new Vector2(k.x * cs, k.y * cs) - (Vector2)gf.position).Where(v => v.x < 3 && v.y < -2).ToList();
            sb.AppendLine("reached near nook: minX " + (rel.Count > 0 ? rel.Min(v => v.x) : 99) + " count " + rel.Count);
            foreach (var g in rel.GroupBy(v => Mathf.Round(v.y * 2) / 2).OrderBy(g => g.Key)) sb.AppendLine($" y {g.Key}: x {g.Min(v => v.x)}..{g.Max(v => v.x)}");
        }
        foreach (var rx in new[] { -5.73f, -5.98f, -6.23f, -6.48f, -7f, -8f })
        {
            var w = (Vector2)gf.position + new Vector2(rx, -9f);
            var hits = Physics2D.OverlapBoxAll(w, small, 0).Where(h => !h.isTrigger && h != pc).Select(h => $"{h.transform.root.name}/{h.name}({h.GetType().Name}, counts 1F {L2Floors.CountsOn(h, "1F")})");
            bool g = grounds.Any(m => L2Floors.CountsOn(m, "1F") && m.HasTile(m.WorldToCell(w)));
            sb.AppendLine($"probe x {rx}: ground {g} [{string.Join(", ", hits)}] grounds: {string.Join(",", grounds.Where(m => m.HasTile(m.WorldToCell(w))).Select(m => m.transform.root.name + "/" + m.name))}");
        }
        var door = GameObject.Find("Door_PlayerRoom");
        if (door != null) { var d = door.GetComponent<DoorController>(); sb.AppendLine($"Door_PlayerRoom at {door.transform.position - gf.position} locked {d?.isLocked} open {d?.isOpen}"); }
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2ZStairsDiag.txt")), sb.ToString());
    }

    static string CutEdges(Transform floor, Rect gap)
    {
        int cut = 0;
        foreach (var go in floor.GetComponentsInChildren<EdgeCollider2D>(true).Select(e => e.gameObject).Distinct().ToList())
        {
            var edges = go.GetComponents<EdgeCollider2D>();
            var lines = new List<List<Vector2>>();
            bool changed = false;
            foreach (var e in edges)
            {
                var pts = e.points.Select(p => (Vector2)go.transform.TransformPoint(p + e.offset)).ToList();
                var cur = new List<Vector2>();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    if (!Clip(a, b, gap, out float t0, out float t1)) { if (cur.Count == 0) cur.Add(a); cur.Add(b); continue; }
                    changed = true;
                    if (t0 > 0) { if (cur.Count == 0) cur.Add(a); cur.Add(Vector2.Lerp(a, b, t0)); }
                    if (cur.Count >= 2) lines.Add(cur);
                    cur = new List<Vector2>();
                    if (t1 < 1) cur.Add(Vector2.Lerp(a, b, t1));
                }
                if (cur.Count == 1 && pts.Count > 0 && cur[0] != pts[pts.Count - 1]) cur.Add(pts[pts.Count - 1]);
                if (cur.Count >= 2) lines.Add(cur);
            }
            if (!changed) continue;
            cut++;
            Undo.RecordObject(go, "Cut edge");
            for (int i = 0; i < Mathf.Max(lines.Count, edges.Length); i++)
            {
                var e = i < edges.Length ? edges[i] : Undo.AddComponent<EdgeCollider2D>(go);
                Undo.RecordObject(e, "Cut edge");
                if (i < lines.Count) { e.offset = Vector2.zero; e.points = lines[i].Select(p => (Vector2)go.transform.InverseTransformPoint(p)).ToArray(); e.enabled = true; }
                else e.enabled = false;
            }
        }
        return $"{floor.name}: cut outline edges in {cut} object(s) at {gap}";
    }

    // Liang-Barsky: part [t0,t1] of segment a-b inside rect r.
    static bool Clip(Vector2 a, Vector2 b, Rect r, out float t0, out float t1)
    {
        t0 = 0; t1 = 1;
        var d = b - a;
        float[] p = { -d.x, d.x, -d.y, d.y };
        float[] q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Abs(p[i]) < 1e-6f) { if (q[i] < 0) return false; continue; }
            float t = q[i] / p[i];
            if (p[i] < 0) t0 = Mathf.Max(t0, t); else t1 = Mathf.Min(t1, t);
            if (t0 > t1) return false;
        }
        return t1 - t0 > 1e-4f;
    }

    // Root objects that stand on GF but are not children of it.
    static IEnumerable<Transform> OneFloorExtras()
    {
        var mom = GameObject.Find("L2_Mom");
        if (mom != null) yield return mom.transform;
        var route = GameObject.Find("FrontDoorRoute");
        if (route != null)
            foreach (var p in route.GetComponentsInChildren<L2RoutePoint>(true))
                if (p.Kind == L2RoutePoint.Action.FrontDoor || p.Kind == L2RoutePoint.Action.Exit) yield return p.transform;
    }

    static Tilemap NewMap(Transform parent, string name, TilemapRenderer like, int orderOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var map = go.AddComponent<Tilemap>();
        if (like != null)
        {
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingLayerID = like.sortingLayerID;
            r.sortingOrder = like.sortingOrder + orderOffset;
            r.sharedMaterial = like.sharedMaterial;
        }
        return map;
    }

    static void Trigger(Transform parent, string name, string floor, RectInt cells)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.offset = new Vector2(cells.x + cells.width / 2f, cells.y + cells.height / 2f);
        box.size = new Vector2(cells.width, cells.height);
        go.AddComponent<L2FloorTrigger>().floor = floor;
    }

    static TileBase FirstTile(Tilemap m)
    {
        foreach (var c in m.cellBounds.allPositionsWithin) { var t = m.GetTile(c); if (t != null) return t; }
        return null;
    }

    static TileBase MostCommon(Tilemap m)
    {
        var count = new Dictionary<TileBase, int>();
        foreach (var c in m.cellBounds.allPositionsWithin) { var t = m.GetTile(c); if (t != null) count[t] = count.TryGetValue(t, out var n) ? n + 1 : 1; }
        return count.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault();
    }

    // The team's stair art from the 1F stair tilemap.
    static TileBase StepTile(Transform gf)
    {
        var stairs = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(m => m.name.StartsWith("Staircase") || m.name == "Stairs")
            .OrderByDescending(m => m.GetUsedTilesCount()).FirstOrDefault();
        return stairs != null && stairs.GetUsedTilesCount() > 0 ? MostCommon(stairs) : null;
    }

    static void Refresh(Tilemap m)
    {
        var r = m.GetComponent<WallCollisionRefresh>();
        if (r != null) r.Rebuild();
    }
}
