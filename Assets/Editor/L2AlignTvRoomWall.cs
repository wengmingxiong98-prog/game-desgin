using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Dad's TV room: the top wall is 8 tiles wide, the floor under it (with its side strips) 10.
// Widen the wall one tile on each side: edge pieces move out, the old edge cells get a middle piece.
public static class L2AlignTvRoomWall
{
    [MenuItem("House Arrest/L2/Align TV Room Wall Width To Floor")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var wall = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(m => m.name == "Wall" && m.transform.parent != null && m.transform.parent.parent != null && m.transform.parent.parent.name == "DadTVRoom");
        if (wall == null) { Debug.LogError("DadTVRoom wall not found"); return; }
        wall.CompressBounds();
        var b = wall.cellBounds;
        int minX = b.xMin, maxX = b.xMax - 1;
        var report = new StringBuilder($"before: x {minX}..{maxX}, y {b.yMin}..{b.yMax - 1}\n");
        Undo.RecordObject(wall, "Align TV room wall");
        for (int y = b.yMin; y < b.yMax; y++)
        {
            Copy(wall, new Vector3Int(minX, y, 0), new Vector3Int(minX - 1, y, 0));
            Copy(wall, new Vector3Int(maxX, y, 0), new Vector3Int(maxX + 1, y, 0));
            Copy(wall, new Vector3Int(minX + 1, y, 0), new Vector3Int(minX, y, 0));
            Copy(wall, new Vector3Int(maxX - 1, y, 0), new Vector3Int(maxX, y, 0));
        }
        wall.CompressBounds();
        var a = wall.cellBounds;
        report.AppendLine($"after: x {a.xMin}..{a.xMax - 1}, y {a.yMin}..{a.yMax - 1}");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2TvRoomWall.txt")), report.ToString());
        Debug.Log(report);
    }

    static void Copy(Tilemap map, Vector3Int from, Vector3Int to)
    {
        map.SetTile(to, map.GetTile(from));
        map.SetTransformMatrix(to, map.GetTransformMatrix(from));
        map.SetColor(to, map.GetColor(from));
    }
}
