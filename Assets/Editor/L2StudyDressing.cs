using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2StudyDressing
{
    const string ScenePath = "Assets/Scenes/L2_House.unity";
    const string Request = "Temp/L2StudyDressing.request";
    const string ArtFolder = "Assets/Art/L2/UpstairsTiles";
    const string RootName = "Study Dressing";

    static L2StudyDressing() => EditorApplication.update += ApplyRequest;

    static void ApplyRequest()
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorSceneManager.GetActiveScene().path != ScenePath) return;
        File.Delete(Request);
        try { Dress(); }
        catch (Exception exception) { Debug.LogException(exception); }
    }

    [MenuItem("House Arrest/L2/Decorate Study")]
    public static void Dress()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlaying)
            throw new InvalidOperationException("Open L2_House in edit mode.");

        var floor = scene.GetRootGameObjects().Single(g => g.name == "GF").transform;
        var room = floor.Find("StudyRoom");
        var wall = room.GetComponentsInChildren<TilemapRenderer>().Single(r => r.name == "Wall");
        var points = UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var window = points.Single(p => p.Kind == L2RoutePoint.Action.StudyWindow);
        var screwdriver = points.Single(p => p.Kind == L2RoutePoint.Action.Screwdriver);
        var bars = window.StateVisual.transform;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Dress Level 2 study");
        try
        {
            var old = room.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var root = new GameObject(RootName, typeof(Grid));
            Undo.RegisterCreatedObjectUndo(root, "Add study decoration");
            root.transform.SetParent(room, false);
            root.transform.position = floor.position;

            void Piece(string name, string sheet, int col, int row, int width, int height,
                float x, float y, int order, float scale = 1)
            {
                var path = $"Assets/Scenes/Sprites/{sheet}.png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                var item = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
                item.transform.SetParent(root.transform, false);
                item.transform.localPosition = new Vector3(x, y);
                item.transform.localScale = Vector3.one * scale;
                var tilemap = item.GetComponent<Tilemap>();
                var renderer = item.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial = wall.sharedMaterial;
                renderer.sortingOrder = order;
                for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    int sx = (col + i) * 16;
                    int sy = texture.height - (row + height - j) * 16;
                    var sprite = sprites.FirstOrDefault(s => s.rect.x == sx && s.rect.y == sy &&
                        s.rect.width == 16 && s.rect.height == 16);
                    if (sprite == null) continue;
                    string tilePath = $"{ArtFolder}/{sprite.name}.asset";
                    var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                    if (tile == null)
                    {
                        tile = ScriptableObject.CreateInstance<Tile>();
                        tile.sprite = sprite;
                        tile.colliderType = Tile.ColliderType.None;
                        AssetDatabase.CreateAsset(tile, tilePath);
                    }
                    if (tile.sprite != sprite) throw new InvalidOperationException($"Tile name conflict: {tilePath}");
                    tilemap.SetTile(new Vector3Int(i, j, 0), tile);
                }
                if (tilemap.GetUsedTilesCount() == 0) throw new InvalidOperationException($"No sprites for {name}");
                tilemap.CompressBounds();
            }

            Piece("Olive reading rug", "furniture03", 3, 9, 3, 2, 6.35f, 1.9f, 1, 1.1f);
            Piece("Bookcase", "furniture03", 8, 8, 3, 2, 3.2f, 5.22f, 2);
            Piece("Clock above bookcase", "small-items02", 0, 0, 1, 1, 4.05f, 7.75f, 4, .85f);
            Piece("Framed print", "small-items02", 5, 0, 1, 1, 6.4f, 7.7f, 4, .95f);
            Piece("Reading chair", "Furniture", 4, 4, 1, 2, 3.35f, .4f, 2, .88f);
            Piece("Floor lamp", "Furniture", 15, 0, 1, 2, 4.45f, .5f, 3, .9f);
            Piece("Globe", "furniture03", 6, 11, 1, 2, 5.45f, .45f, 3, .82f);
            Piece("Plant by the window", "Furniture", 3, 4, 1, 2, 12f, 4.85f, 3, .87f);
            Piece("Writing desk", "Furniture", 8, 3, 3, 2, 9.5f, .5f, 2);
            Piece("Desk chair", "Furniture", 6, 4, 1, 2, 10.7f, 2.45f, 2, .67f);
            Piece("Open notebook", "small-items02", 0, 3, 1, 1, 10.6f, 1.46f, 4, .67f);
            Piece("Desk lamp", "Furniture", 8, 5, 1, 1, 11.78f, 1.45f, 4, .7f);

            AddFootprint("Bookcase base", new Vector2(4.7f, 5.42f), new Vector2(2.75f, .28f));
            AddFootprint("Writing desk base", new Vector2(11f, .74f), new Vector2(2.78f, .28f));

            void AddFootprint(string name, Vector2 centre, Vector2 size)
            {
                var obj = new GameObject(name, typeof(BoxCollider2D));
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = centre;
                obj.GetComponent<BoxCollider2D>().size = size;
            }

            float windowX = floor.InverseTransformPoint(window.transform.position).x;
            Piece("Glazed window and curtains", "Furniture", 4, 2, 4, 2, windowX - 2, 6.15f, 5);

            // The escape script hides this existing prefab child. Keep the window tiles independent.
            var verticalBars = bars.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.name.StartsWith("Bar", StringComparison.Ordinal))
                .OrderBy(r => r.transform.localPosition.x).ToArray();
            if (verticalBars.Length != 4) throw new InvalidOperationException("Expected four removable bars.");
            var metal = verticalBars[0].sprite;
            var rail = bars.Find("Detailed cross rails");
            if (rail != null) Undo.DestroyObjectImmediate(rail.gameObject);
            string trimPath = $"{ArtFolder}/StudyWindowTrim.asset";
            var trimTile = AssetDatabase.LoadAssetAtPath<Tile>(trimPath);
            if (trimTile == null)
            {
                trimTile = ScriptableObject.CreateInstance<Tile>();
                trimTile.sprite = metal;
                trimTile.flags = TileFlags.None;
                trimTile.colliderType = Tile.ColliderType.None;
                AssetDatabase.CreateAsset(trimTile, trimPath);
            }
            SillLayer("Window sill shadow", 6.14f, 3.06f, .17f, 6, new Color32(94, 60, 46, 255));
            SillLayer("Window sill top", 6.23f, 3.15f, .09f, 7, new Color32(164, 112, 70, 255));

            void SillLayer(string name, float y, float width, float height, int order, Color color)
            {
                var obj = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = new Vector3(windowX - .5f, y - .5f);
                var tilemap = obj.GetComponent<Tilemap>();
                tilemap.SetTile(Vector3Int.zero, trimTile);
                tilemap.SetTransformMatrix(Vector3Int.zero, Matrix4x4.Scale(
                    new Vector3(width / metal.bounds.size.x, height / metal.bounds.size.y, 1)));
                tilemap.SetColor(Vector3Int.zero, color);
                var renderer = obj.GetComponent<TilemapRenderer>();
                renderer.sharedMaterial = wall.sharedMaterial;
                renderer.sortingOrder = order;
            }

            var rails = new GameObject("Detailed cross rails");
            Undo.RegisterCreatedObjectUndo(rails, "Add window bars");
            rails.transform.SetParent(bars, false);
            Undo.RecordObject(bars, "Align the grille to the sash");
            bars.position = floor.TransformPoint(new Vector3(windowX, 7.14f));
            PrefabUtility.RecordPrefabInstancePropertyModifications(bars);
            for (int i = 0; i < verticalBars.Length; i++)
            {
                var bar = verticalBars[i];
                Undo.RecordObjects(new UnityEngine.Object[] { bar, bar.transform }, "Detail window bars");
                bar.transform.localPosition = new Vector3((i - 1.5f) * .46f, 0);
                bar.transform.localScale = new Vector3(.085f, 1.63f, 1);
                bar.color = new Color32(92, 114, 125, 255);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bar.transform);
                AddMetal("Fastener top " + i, (i - 1.5f) * .46f, .74f, .16f, .13f, 32, new Color32(64, 82, 92, 255));
                AddMetal("Fastener bottom " + i, (i - 1.5f) * .46f, -.74f, .16f, .13f, 32, new Color32(64, 82, 92, 255));
            }
            AddMetal("Lower iron rail", 0, -.47f, 1.63f, .12f, 31, new Color32(74, 92, 102, 255));
            AddMetal("Upper iron rail", 0, .49f, 1.63f, .12f, 31, new Color32(74, 92, 102, 255));

            void AddMetal(string name, float x, float y, float w, float h, int order, Color tint)
            {
                var obj = new GameObject(name, typeof(SpriteRenderer));
                obj.transform.SetParent(rails.transform, false);
                obj.transform.localPosition = new Vector3(x, y);
                obj.transform.localScale = new Vector3(w / metal.bounds.size.x, h / metal.bounds.size.y, 1);
                var sr = obj.GetComponent<SpriteRenderer>();
                sr.sprite = metal;
                sr.color = tint;
                sr.sharedMaterial = verticalBars[0].sharedMaterial;
                sr.sortingOrder = order;
            }

            Undo.RecordObject(screwdriver.transform, "Place screwdriver on the writing desk");
            screwdriver.transform.position = floor.TransformPoint(new Vector3(9.94f, 1.75f));
            PrefabUtility.RecordPrefabInstancePropertyModifications(screwdriver.transform);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Study scene could not be saved.");
            Undo.CollapseUndoOperations(undoGroup);
            File.WriteAllText("Logs/L2StudyDressing.txt", $"PASS: {root.GetComponentsInChildren<Tilemap>().Length} Tilemaps, existing window trigger at {window.transform.position}, screwdriver at {screwdriver.transform.position}");
            Selection.activeGameObject = root;
            if (!Application.isBatchMode)
                SceneView.lastActiveSceneView?.Frame(new Bounds(floor.TransformPoint(new Vector3(8, 4.7f)), new Vector3(13, 10, 1)), false);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            throw;
        }
    }

    public static void DressFromDisk()
    {
        EditorSceneManager.OpenScene(ScenePath);
        Dress();
    }
}
