using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Dad's TV room (1F): proper frame round the floor (cells x -14..-7, y -2..3 on the 1F Ground grid),
// with the team's floors-walls02 border tiles. The left and right border cells are shared with the
// neighbouring rooms' borders, so the frame goes on its own tilemap ("TV Room Frame") above Ground.
// Right side keeps the door opening (rows 0..1).
public static class L2TvRoomFrame
{
    const string Tiles = "Assets/Scenes/Sprites/Floor&WallTiles/floors-walls02_";

    [MenuItem("House Arrest/L2/Fix TV Room Frame")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        TileBase T(int i) => AssetDatabase.LoadAssetAtPath<TileBase>(Tiles + i + ".asset");
        var gf = GameObject.Find("1F").transform;
        var ground = gf.Find("Ground").GetComponent<Tilemap>();
        var room = gf.Find("DadTVRoom");
        var report = new StringBuilder();

        // Bottom edge of Ground: the corner pieces sat one tile inside; make them straight edge.
        Undo.RecordObject(ground, "TV room frame");
        foreach (var x in new[] { -14, -7 }) ground.SetTile(new Vector3Int(x, -3, 0), T(145));

        var old = room.Find("TV Room Frame");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var go = new GameObject("TV Room Frame");
        Undo.RegisterCreatedObjectUndo(go, "TV room frame");
        go.transform.SetParent(room, false);
        go.transform.position = ground.transform.position;   // same grid as Ground
        var map = go.AddComponent<Tilemap>();
        var r = go.AddComponent<TilemapRenderer>();
        var gr = ground.GetComponent<TilemapRenderer>();
        r.sortingLayerID = gr.sortingLayerID;
        r.sortingOrder = gr.sortingOrder + 1;
        r.sharedMaterial = gr.sharedMaterial;
        for (int y = -2; y <= 3; y++) map.SetTile(new Vector3Int(-15, y, 0), T(90));          // left edge
        foreach (var y in new[] { 3, 2, -1, -2 }) map.SetTile(new Vector3Int(-6, y, 0), T(53)); // right edge, door at 0..1
        map.SetTile(new Vector3Int(-15, -3, 0), T(144));                                     // bottom-left corner
        map.SetTile(new Vector3Int(-6, -3, 0), T(161));                                      // bottom-right corner
        report.AppendLine($"frame tiles {map.GetUsedTilesCount()} kinds; parent grid {(room.GetComponentInParent<Grid>() != null)}; order {r.sortingOrder}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2TvRoomFrame.txt")), report.ToString());
        Debug.Log(report);
    }
}
