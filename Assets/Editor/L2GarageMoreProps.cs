using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Adds more garage props cut from the user-supplied 胖头鱼 garage screenshots (same pipeline as L2ReferenceGarage.Piece):
// one single-tile Tilemap per prop on the Characters sorting layer, depth from its foot line, small solid footprint.
// Also lowers the black car a little now that the lift is gone, so the new top-wall bench fits above it.
[InitializeOnLoad]
public static class L2GarageMoreProps
{
    const string Request = "Temp/L2GarageMoreProps.request";
    static L2GarageMoreProps() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    const string Art = "Assets/Art/L2/UserProvided/GarageReference";
    const string LogPath = "Logs/L2GarageMoreProps.txt";

    // name, pixels per unit, centre x (floor-local), foot y (floor-local), collider width
    static readonly (string name, float ppu, float x, float foot, float width)[] Props =
    {
        ("Tool_Bench",        75f, 33.00f, -12.95f, 3.6f),
        ("Potted_Plant",      75f, 30.50f, -12.45f, 0.6f),
        ("Fire_Extinguisher", 75f, 38.55f, -11.75f, 0.3f),
        ("Standing_Fan",      75f, 42.40f, -12.60f, 0.6f),
        ("Tyre_Cart",         80f, 31.30f, -18.85f, 1.7f),
        ("Tyre_Inflator",     80f, 36.20f, -18.85f, 0.9f),
        ("Cardboard_Boxes",   75f, 39.40f, -18.85f, 1.1f),
        ("Wooden_Crates",     75f, 41.60f, -18.85f, 2.7f),
        ("Engine_Hoist",      75f, 26.25f, -18.85f, 2.0f),
    };
    const float CarY = -16.0f; // floor-local; car sprite's wheels sit ~0.56 above the pivot

    [MenuItem("House Arrest/L2/Garage: Add More Screenshot Props")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var floor = GameObject.Find("1F").transform;
        var root = floor.Find("Garage/Screenshot Garage Dressing");
        if (root == null) { Debug.LogError("Garage dressing not found"); return; }
        var wall = floor.Find("Garage").GetComponentsInChildren<Tilemap>(true);
        Material material = null;
        foreach (var m in wall) if (m.name == "Wall") material = m.GetComponent<TilemapRenderer>().sharedMaterial;
        int Depth(float y) => Mathf.RoundToInt(-floor.TransformPoint(new Vector3(0, y, 0)).y * 100);
        var log = new System.Text.StringBuilder();

        foreach (var p in Props)
        {
            var old = root.Find(p.name);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            string path = Art + "/" + p.name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = p.ppu; imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true; imp.textureCompression = TextureImporterCompression.Uncompressed;
            var st = new TextureImporterSettings(); imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect; st.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            imp.SetTextureSettings(st); imp.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var tilePath = Art + "/Tile_" + p.name + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, tilePath); }
            tile.sprite = sprite; tile.colliderType = Tile.ColliderType.None; EditorUtility.SetDirty(tile);

            var g = new GameObject(p.name, typeof(Grid));
            Undo.RegisterCreatedObjectUndo(g, "Garage prop");
            g.transform.SetParent(root, false);
            g.transform.position = floor.TransformPoint(new Vector3(p.x, p.foot, 0));
            var go = new GameObject("Tiles", typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(g.transform, false);
            var map = go.GetComponent<Tilemap>(); map.tileAnchor = Vector3.zero; map.SetTile(Vector3Int.zero, tile);
            var r = go.GetComponent<TilemapRenderer>();
            if (material != null) r.sharedMaterial = material;
            r.sortingLayerName = L2Floors.CharacterLayer; r.sortingOrder = Depth(p.foot);
            var f = new GameObject("Solid Footprint", typeof(BoxCollider2D));
            f.transform.SetParent(g.transform, false);
            f.transform.position = floor.TransformPoint(new Vector3(p.x, p.foot + 0.17f, 0));
            f.GetComponent<BoxCollider2D>().size = new Vector2(p.width, 0.35f);
            var b = sprite.bounds.size;
            log.AppendLine($"{p.name}: {sprite.texture.width}x{sprite.texture.height}px ppu {p.ppu} -> {b.x:F2}x{b.y:F2} units at ({p.x},{p.foot})");
        }

        var car = root.Find("BlackCar_On_Lift");
        if (car != null)
        {
            Undo.RecordObject(car, "Lower car");
            var lp = car.position; var local = floor.InverseTransformPoint(lp); local.y = CarY;
            car.position = floor.TransformPoint(local);
            PrefabUtility.RecordPrefabInstancePropertyModifications(car);
            foreach (var sr in car.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Undo.RecordObject(sr, "Car depth");
                sr.sortingLayerName = L2Floors.CharacterLayer; sr.sortingOrder = Depth(CarY + 0.56f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
            log.AppendLine($"car lowered to floor-local y {CarY}");
        }
        else log.AppendLine("car not found");

        Physics2D.SyncTransforms();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, "PASS\n" + log);
        Debug.Log("[Garage] " + log);
    }
}
