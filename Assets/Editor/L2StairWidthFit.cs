using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Fits the stairwell air walls and floor triggers to the stair art after its width was changed by hand.
// Each flight's art is a rotated tilemap; its upper and lower edges are measured from the live tilemap corners,
// the walls keep the same inset from the art as before (upper -0.42, lower +0.17 below the cell bound),
// and the GF doorway is opened as far up as the new flight reaches.
[InitializeOnLoad]
public static class L2StairWidthFit
{
    const string Request = "Temp/L2StairWidthFit.v2.request";
    const string LogPath = "Logs/L2StairWidthFit.txt";
    const float UpperInset = .42f, LowerInset = -.17f;
    static L2StairWidthFit() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    // Upper and lower art edge of a flight as y(x) lines in ZStairs-local space.
    static (System.Func<float, float> up, System.Func<float, float> low) Edges(Transform root, Transform flight)
    {
        var m = flight.GetComponentsInChildren<Tilemap>(true).First(t => t.name == "Stairs");
        m.CompressBounds(); var cb = m.cellBounds;
        Vector2 L(int x, int y) => root.InverseTransformPoint(m.CellToWorld(new Vector3Int(x, y, 0)));
        var e1 = (L(cb.xMin, cb.yMin), L(cb.xMin, cb.yMax)); var e2 = (L(cb.xMax, cb.yMin), L(cb.xMax, cb.yMax));
        System.Func<float, float> Line((Vector2 a, Vector2 b) e) => x => e.a.y + (x - e.a.x) * (e.b.y - e.a.y) / (e.b.x - e.a.x);
        var f1 = Line(e1); var f2 = Line(e2);
        return f1(-10) > f2(-10) ? (f1, f2) : (f2, f1);
    }

    [MenuItem("House Arrest/L2/Stairs: Fit Air Walls To Stair Width")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        var root = GameObject.Find("ZStairs").transform;
        var fa = root.Cast<Transform>().First(t => t.name.StartsWith("Flight_A"));
        var fb = root.Cast<Transform>().First(t => t.name.StartsWith("Flight_B"));
        var (aUp, aLow) = Edges(root, fa);
        var (bUp, bLow) = Edges(root, fb);
        float r(float v) => Mathf.Round(v * 100) / 100f;
        // flight A walls stay on the cell grid it was built on unless the art moved
        Vector2 A0 = new Vector2(-6, r(aUp(-6) - UpperInset + .42f)), A1 = new Vector2(-15, r(aUp(-15) - UpperInset + .42f));
        Vector2 A3 = new Vector2(-6, r(aLow(-6) + .0f)), A2 = new Vector2(-15, r(aLow(-15) + .0f));
        Vector2 B0 = new Vector2(-15, r(bUp(-15) - UpperInset)), B1 = new Vector2(-6, r(bUp(-6) - UpperInset));
        Vector2 B3 = new Vector2(-15, r(bLow(-15) + LowerInset)), B2 = new Vector2(-6, r(bLow(-6) + LowerInset));
        log.AppendLine($"art A up {aUp(-6):F2}/{aUp(-15):F2} low {aLow(-6):F2}/{aLow(-15):F2}; art B up {bUp(-15):F2}/{bUp(-6):F2} low {bLow(-15):F2}/{bLow(-6):F2}");
        log.AppendLine($"walls A {A0} {A1} | {A3} {A2}; B {B0} {B1} | {B3} {B2}");

        var walls = root.Find("Walls");
        var edges = walls.GetComponents<EdgeCollider2D>();
        var outer = edges.First(e => e.pointCount == 6); var inner = edges.First(e => e != outer);
        Undo.RecordObjects(edges, "Fit stair walls");
        outer.points = new[] { A0, A1, new Vector2(-18, A1.y), new Vector2(-18, B3.y), B3, B2 };
        inner.points = new[] { A3, A2, B0, B1 };
        log.AppendLine("outer " + string.Join(" ", outer.points) + "\ninner " + string.Join(" ", inner.points));

        void Poly(string n, params Vector2[] pts) { var pc = root.Find(n).GetComponent<PolygonCollider2D>(); Undo.RecordObject(pc, "Fit trigger"); pc.points = pts; }
        Poly("Trigger_1F", A0, A1, A2, A3);
        Poly("Trigger_GF", B0, B1, B2, B3);
        // keep a band on the platform between the two floor triggers (no switching there), as wide as before
        Poly("Trigger_1F_platform", new Vector2(-18, -12.6f), new Vector2(-15, -12.6f), new Vector2(-15, A1.y), new Vector2(-18, A1.y));
        Poly("Trigger_GF_platform", new Vector2(-18, B3.y), new Vector2(-15, B3.y), new Vector2(-15, -14), new Vector2(-18, -14));
        Poly("Trigger_GF_door", new Vector2(-6, B2.y), new Vector2(-5, B2.y), new Vector2(-5, B1.y), new Vector2(-6, B1.y));

        // hidden floor cells under the flights (path finding)
        var under = root.Find("Ground (under flights, hidden)").GetComponent<Tilemap>();
        TileBase tile = null; foreach (var cp in under.cellBounds.allPositionsWithin) if (under.HasTile(cp)) { tile = under.GetTile(cp); break; }
        Undo.RecordObject(under, "Fit under floor");
        under.ClearAllTiles(); int n = 0;
        for (int x = -16; x <= -6; x++) for (int y = -21; y <= -6; y++)
        {
            float cx = x + .5f, cy = y + .5f;
            bool inA = cx > -15 && cx < -6 && cy < A0.y + (cx + 6) * (A1.y - A0.y) / -9f && cy > A3.y + (cx + 6) * (A2.y - A3.y) / -9f;
            bool inB = cx > -15 && cx < -6 && cy < B0.y + (cx + 15) * (B1.y - B0.y) / 9f && cy > B3.y + (cx + 15) * (B2.y - B3.y) / 9f;
            if (inA || inB) { under.SetTile(new Vector3Int(x, y, 0), tile); n++; }
        }
        log.AppendLine($"hidden floor cells under flights: {n}");

        // GF doorway: open the air wall and the floor outline up to the new top of flight B
        var gf = GameObject.Find("GF").transform;
        var air = gf.Find("AirWall").GetComponent<Tilemap>();
        Undo.RecordObject(air, "Open GF doorway");
        for (int y = Mathf.FloorToInt(B2.y); y < Mathf.CeilToInt(B1.y); y++)
        {
            var w = root.TransformPoint(new Vector3(-5.5f, y + .5f, 0));
            var c = air.WorldToCell(w);
            if (air.HasTile(c)) { air.SetTile(c, null); log.AppendLine($"opened GF air wall cell {c}"); }
        }
        var gap = new Rect((Vector2)root.TransformPoint(new Vector3(-6.3f, B2.y + .02f, 0)), new Vector2(.6f, B1.y - B2.y - .04f));
        var cut = typeof(L2ZStairsBuilder).GetMethod("CutEdges", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        log.AppendLine((string)cut.Invoke(null, new object[] { gf, gap }));

        // check: a player-sized box fits all along the middle of flight B and through its doorway
        Physics2D.SyncTransforms();
        var probe = new Vector2(.5f, .35f); int clear = 0, total = 0;
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f; float x = Mathf.Lerp(-14.5f, -4.6f, t);
            float midY = (B0.y + (Mathf.Min(x, -6) + 15) * (B1.y - B0.y) / 9f + B3.y + (Mathf.Min(x, -6) + 15) * (B2.y - B3.y) / 9f) / 2f;
            var p = (Vector2)root.TransformPoint(new Vector3(x, midY, 0)); total++;
            bool hit = Physics2D.OverlapBoxAll(p, probe, 0).Any(h => !h.isTrigger && (h.transform.IsChildOf(root) || L2Floors.FloorOf(h.transform) == "GF") && h.GetComponentInParent<DoorController>() == null);
            if (!hit) clear++; else log.AppendLine($"blocked at local ({x:F2},{midY:F2}) by " + string.Join(",", Physics2D.OverlapBoxAll(p, probe, 0).Where(h => !h.isTrigger).Select(h => h.name)));
        }
        log.AppendLine($"flight B centre line clear {clear}/{total}");
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
