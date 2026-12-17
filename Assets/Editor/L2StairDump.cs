using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2StairDump
{
    const string Request = "Temp/L2StairDump.request";
    static L2StairDump() { EditorApplication.update += () => {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlaying) return;
        File.Delete(Request);
        var sb = new System.Text.StringBuilder();
        var root = GameObject.Find("ZStairs").transform; var o = (Vector2)root.position;
        sb.AppendLine("root " + root.position);
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            string P(Vector2 w) => $"({w.x - o.x:F2},{w.y - o.y:F2})";
            sb.Append($"{t.name} active={t.gameObject.activeSelf} local={t.localPosition} scale={t.localScale} rot={t.localEulerAngles.z:F1}");
            foreach (var r in t.GetComponents<Renderer>()) sb.Append($" R[{r.GetType().Name} {P(r.bounds.min)}-{P(r.bounds.max)} en={r.enabled}]");
            foreach (var m in t.GetComponents<Tilemap>()) { m.CompressBounds(); var cb = m.cellBounds; sb.Append($" TM[{cb}] corners " + string.Join(" ", new[]{ new Vector3Int(cb.xMin,cb.yMin,0), new Vector3Int(cb.xMax,cb.yMin,0), new Vector3Int(cb.xMax,cb.yMax,0), new Vector3Int(cb.xMin,cb.yMax,0)}.Select(c => P(m.CellToWorld(c))))); var tile = m.GetTile(new Vector3Int(cb.xMin, cb.yMin, 0)); sb.Append(" tile0=" + (tile ? tile.name : "null") + " cellSize=" + m.layoutGrid.cellSize); }
            foreach (var e in t.GetComponents<EdgeCollider2D>()) sb.Append(" EDGE[" + string.Join(" ", e.points.Select(p => P(t.TransformPoint(p)))) + "]");
            foreach (var pc in t.GetComponents<PolygonCollider2D>()) sb.Append($" POLY trig={pc.isTrigger}[" + string.Join(" ", pc.points.Select(p => P(t.TransformPoint(p)))) + "]");
            foreach (var b in t.GetComponents<BoxCollider2D>()) sb.Append($" BOX trig={b.isTrigger} {P(b.bounds.min)}-{P(b.bounds.max)}");
            sb.AppendLine();
        }
        File.WriteAllText("Logs/L2StairDump.txt", sb.ToString());
    }; }
}
