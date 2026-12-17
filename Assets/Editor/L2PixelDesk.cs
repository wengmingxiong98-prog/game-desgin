using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Dad's TV room: swap the high-resolution computer desk for the 16 px pixel version,
// keeping it where it was (same visual centre, about the same size).
public static class L2PixelDesk
{
    [MenuItem("House Arrest/L2/Use Pixel Computer Desk")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var tile = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/L2/UserProvided/ComputerDeskTile.asset");
        var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/L2/UserProvided/ComputerDesk_Pixel.png").OfType<Sprite>().FirstOrDefault();
        var map = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(m => m.name == "Computer Desk Tiles");
        if (tile == null || sprite == null || map == null) { Debug.LogError($"missing: tile {tile != null}, sprite {sprite != null}, tilemap {map != null}"); return; }
        var r = map.GetComponent<TilemapRenderer>();
        Vector3 oldCentre = r.bounds.center, oldSize = r.bounds.size;
        Undo.RecordObject(tile, "Pixel desk");
        tile.sprite = sprite;
        EditorUtility.SetDirty(tile);
        Undo.RecordObject(map.transform, "Pixel desk");
        var oldScale = map.transform.localScale;
        map.transform.localScale = Vector3.one;
        map.RefreshAllTiles();
        // Same pivot (bottom centre) and the original's size in the scene: put the cell where the
        // old, scaled cell centre was.
        var delta = Vector3.zero;
        if (Mathf.Abs(oldScale.x - 1) > .001f) { delta = Vector3.Scale(new Vector3(.5f, .5f, 0), oldScale - Vector3.one); map.transform.localPosition += delta; }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Pixel desk: old size {oldSize}, new size {r.bounds.size}, moved {delta}");
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/L2PixelDesk.txt")), $"old size {oldSize}, new size {r.bounds.size}, moved {delta}\n");
    }

    // The desk's collider was drawn while the tilemap was scaled 1.2555 x 1.2981; keep its old place and size.
    [MenuItem("House Arrest/L2/Restore Pixel Desk Collider")]
    public static void Collider()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var map = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(m => m.name == "Computer Desk Tiles");
        var box = map != null ? map.GetComponent<BoxCollider2D>() : null;
        if (box == null) { Debug.LogError("desk collider not found"); return; }
        Undo.RecordObject(box, "Desk collider");
        box.offset = new Vector2(-0.13f, 0.11f);
        box.size = new Vector2(1.82f, 0.415f);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Pixel desk collider restored");
    }
}
