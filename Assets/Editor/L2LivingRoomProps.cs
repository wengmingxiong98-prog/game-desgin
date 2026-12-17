using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Dad's living room: turns the sofa tiles back on and draws a TV from the team's tileset
// (Scenes/Sprites/Interiors_free_16x16.png, the same sheet the map uses; no new art).
public static class L2LivingRoomProps
{
    const string Sheet = "Assets/Scenes/Sprites/Interiors_free_16x16.png";
    // Flat TV, 2x2 tiles: top-left, top-right, bottom-left, bottom-right.
    static readonly string[] TvTiles = { "Interiors_free_16x16_175", "Interiors_free_16x16_176", "Interiors_free_16x16_190", "Interiors_free_16x16_191" };

    [MenuItem("House Arrest/L2/Show Dad's Sofa + TV")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var report = new StringBuilder();
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform Find(string prefix) => all.FirstOrDefault(t => t.name == prefix) ?? all.FirstOrDefault(t => t.name.StartsWith(prefix));
        var dadSpawn = Find("DadSpawn");
        var tv = all.FirstOrDefault(t => t.name == "TV");

        foreach (var name in new[] { "Sofa_Dad", "Sofa_Top Tiles" })
        {
            var tiles = all.FirstOrDefault(t => t.name.StartsWith(name) && t.name.EndsWith("Tiles"));
            if (tiles == null) { report.AppendLine(name + " tiles: not found"); continue; }
            Undo.RecordObject(tiles.gameObject, "Living room");
            tiles.gameObject.SetActive(true);
            var map = tiles.GetComponent<Tilemap>();
            map.CompressBounds();
            var r = tiles.GetComponent<TilemapRenderer>();
            report.AppendLine($"{tiles.name}: shown, bounds {r.bounds.min:F2}..{r.bounds.max:F2}, order {r.sortingOrder}");
        }
        if (dadSpawn != null) report.AppendLine($"DadSpawn at {(Vector2)dadSpawn.position}");

        if (tv != null)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
            // The placeholder furniture group is switched off, so the art lives on the floor root.
            foreach (var oldArt in all.Where(t => t != null && t.name == "TV Art").ToList()) Undo.DestroyObjectImmediate(oldArt.gameObject);
            var art = new GameObject("TV Art");
            Undo.RegisterCreatedObjectUndo(art, "Living room");
            art.transform.SetParent(tv.root, false);
            var box = tv.GetComponent<BoxCollider2D>();
            Vector2 bottom = box != null ? (Vector2)tv.TransformPoint(box.offset - new Vector2(0, box.size.y / 2)) : (Vector2)tv.position;
            var stub = tv.GetComponent<SpriteRenderer>();
            for (int i = 0; i < 4; i++)
            {
                if (!sprites.TryGetValue(TvTiles[i], out var sprite)) { report.AppendLine("missing sprite " + TvTiles[i]); continue; }
                var go = new GameObject(TvTiles[i]);
                go.transform.SetParent(art.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 20;   // above the floor layers (Default orders -2..15), below characters
                // 1 unit per tile; the TV stands on the bottom edge of its collider.
                Vector2 cell = new Vector2(i % 2 == 0 ? -.5f : .5f, i < 2 ? 1.5f : .5f);
                go.transform.position = bottom + cell - (Vector2)(sprite.bounds.center);
                go.transform.localScale = Vector3.one;
            }
            report.AppendLine($"TV art at {bottom} (sheet {Sheet})");
        }
        else report.AppendLine("TV mark not found");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2LivingRoom.txt")), report.ToString());
        Debug.Log(report);
    }
}
