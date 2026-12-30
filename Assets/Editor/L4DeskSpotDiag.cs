using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class L4DeskSpotDiag
{
    [MenuItem("L4 Tools/Diag: Common Area Right Wall", false, 47)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var bench = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Point>(true)).First(p => p.name == "Workbench");
        var room = bench.transform.parent.parent;
        var map = GameObject.Find("Map").transform;
        var furn = room.Find("Furniture-Dynamic").GetComponent<Tilemap>();
        var walls = map.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == "Wall").ToArray();
        var layers = room.GetComponentsInChildren<Tilemap>(true).Where(t => t.name != "Wall").ToArray();
        var doors = Object.FindObjectsByType<L4Door>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var rw = room.Find("Wall").GetComponent<Tilemap>(); rw.CompressBounds();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("room wall bounds " + rw.cellBounds + "  bench cell " + furn.WorldToCell(bench.transform.position));
        for (int y = -22; y >= -38; y--)
        {
            sb.Append(y.ToString().PadLeft(4) + " ");
            for (int x = -9; x <= 10; x++)
            {
                var c = new Vector3Int(x, y, 0); var w = furn.GetCellCenterWorld(c);
                char ch = '.';
                if (walls.Any(t => t.HasTile(t.WorldToCell(w)))) ch = '#';
                else if (doors.Any(d => ((Vector2)d.transform.position - (Vector2)w).sqrMagnitude < 1.0f)) ch = 'D';
                else if (layers.Any(t => (t.name.StartsWith("Furniture") || t.name == "Decorations-High") && t.HasTile(c))) ch = 'f';
                else if (room.Find("Furniture-Dynamic").Cast<Transform>().Any(t => ((Vector2)t.position - (Vector2)w).sqrMagnitude < 0.6f)) ch = 'p';
                sb.Append(ch);
            }
            sb.AppendLine();
        }
        System.IO.File.WriteAllText("Logs/L4CommonAreaGrid.txt", sb.ToString());
        Debug.Log("[L4] grid written to Logs/L4CommonAreaGrid.txt");
    }

    [MenuItem("L4 Tools/Diag: Common Area Table Cells", false, 49)]
    static void Table()
    {
        var scene = SceneManager.GetActiveScene();
        var bench = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Point>(true)).First(p => p.name == "Workbench");
        var room = bench.transform.parent.parent;
        var sb = new System.Text.StringBuilder();
        foreach (var t in room.GetComponentsInChildren<Tilemap>(true))
            for (int y = -31; y >= -35; y--)
                for (int x = 1; x <= 7; x++)
                {
                    var c = new Vector3Int(x, y, 0);
                    if (t.HasTile(c)) sb.AppendLine(t.name + " " + c + " " + t.GetTile(c).name);
                }
        System.IO.File.WriteAllText("Logs/L4CommonAreaTable.txt", sb.ToString());
        Debug.Log("[L4] table cells written to Logs/L4CommonAreaTable.txt");
    }

    [MenuItem("L4 Tools/Diag: Dorm Furniture", false, 51)]
    static void Dorms()
    {
        var map = GameObject.Find("Map").transform;
        var sb = new System.Text.StringBuilder();
        foreach (var roomName in new[] { "Boys’ Dorm", "Girls’ Dorm", "Boys' Dorm", "Girls' Dorm" })
        {
            var room = map.Find(roomName); if (!room) continue;
            sb.AppendLine("== " + roomName);
            foreach (var t in room.GetComponentsInChildren<Tilemap>(true))
            {
                if (t.name == "Wall") continue;
                t.CompressBounds();
                foreach (var c in t.cellBounds.allPositionsWithin)
                    if (t.HasTile(c)) sb.AppendLine("  " + t.name + " " + c + " " + t.GetTile(c).name);
            }
            foreach (var p in room.GetComponentsInChildren<L4Point>(true))
                sb.AppendLine("  POINT " + p.name + " kind " + p.kind + " at " + (Vector2)p.transform.position + " local " + (Vector2)p.transform.localPosition);
        }
        foreach (var pl in Object.FindObjectsByType<PlayerBackpack>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("PLAYER " + pl.name + " at " + (Vector2)pl.transform.position);
        System.IO.File.WriteAllText("Logs/L4DormFurniture.txt", sb.ToString());
        Debug.Log("[L4] dorm furniture written to Logs/L4DormFurniture.txt");
    }
}
