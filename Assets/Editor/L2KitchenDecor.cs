using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Kitchen (1F/Kitchen) dressing. Art: user-supplied kitchen reference picture and kitchen furniture sheet (user states
// they are open source; author/licence not verified).
// Same pipeline as the garage props: one single-tile Tilemap per prop, bottom-centre pivot at the foot line.
//   Stand = Characters layer, depth from its foot (Y-sorted with the player)
//   Wall  = hung on the wall face, depth from its foot (always behind standing furniture)
//   On    = sits on another prop (mantel, table, sofa): parent's depth + bias
//   Floor = flat on the floor (rug): Default layer, above the floor tiles, below everything else
[InitializeOnLoad]
public static class L2KitchenDecor
{
    const string Art = "Assets/Art/L2/UserProvided/KitchenReference";
    const string Request = "Temp/L2KitchenDecor.v3.request";
    const string LogPath = "Logs/L2KitchenDecor.txt";
    const string RootName = "Kitchen Dressing";
    enum M { Stand, Wall, On, Floor }
    struct P
    {
        public string file, name; public float ppu, x, foot, cw, ch, parentFoot; public M mode; public int bias;
        public P(string f, string n, float ppu, float x, float foot, float cw, float ch, M mode, float parentFoot, int bias)
        { file = f; name = n; this.ppu = ppu; this.x = x; this.foot = foot; this.cw = cw; this.ch = ch; this.mode = mode; this.parentFoot = parentFoot; this.bias = bias; }
    }
    static readonly P[] Props =
    {
        new P("KR_Fridge","Fridge",88.4f,25.41f,7.0f,1.1f,0.45f,M.Stand,0f,0),
        new P("KR_KitchenCounter","SinkStoveCounter",88.5f,27.615f,7.0f,3.1f,0.45f,M.Stand,0f,0),
        new P("KR_CoffeeCounter","CoffeeCounter",88.6f,31.07f,7.0f,3.5f,0.45f,M.Stand,0f,0),
        new P("KR_CupShelf","CupShelf",94.0f,26.6f,8.8f,0f,0f,M.Wall,0f,0),
        new P("KS_PanRack","PanRack",115.0f,28.55f,8.8f,0f,0f,M.Wall,0f,0),
        new P("KS_RugRed","Rug",51.5f,30.0f,2.55f,0f,0f,M.Floor,0f,0),
        new P("KS_Island","Island",71.9f,30.0f,3.3f,2.2f,0.45f,M.Stand,0f,0),
        new P("KS_Plant","Plant_Corner",69.4f,25.35f,0.75f,0.5f,0.3f,M.Stand,0f,0),
        new P("KS_AppleBasket","AppleBasket",75.8f,31.15f,0.8f,0.8f,0.3f,M.Stand,0f,0),
        new P("KS_FlourSack","FlourSack",71.8f,32.25f,0.85f,0.7f,0.3f,M.Stand,0f,0),
        new P("KS_PlantLeafy","Plant_Door",68.8f,32.45f,5.35f,0.5f,0.3f,M.Stand,0f,0),
    };

    static L2KitchenDecor() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    [MenuItem("House Arrest/L2/Kitchen: Furnish")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var floor = GameObject.Find("1F").transform;
        var room = floor.Find("Kitchen");
        Material material = null;
        foreach (var m in room.GetComponentsInChildren<TilemapRenderer>(true)) { material = m.sharedMaterial; break; }
        var old = room.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Kitchen dressing");
        root.transform.SetParent(room, false);
        root.transform.position = floor.position;
        int Depth(float y) => Mathf.RoundToInt(-floor.TransformPoint(new Vector3(0, y, 0)).y * 100);
        var log = new System.Text.StringBuilder("PASS\n");

        foreach (var p in Props)
        {
            string path = (p.file.StartsWith("Assets/") ? p.file : Art + "/" + p.file) + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var st = new TextureImporterSettings(); imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect; st.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            st.spritePixelsPerUnit = p.ppu;
            imp.SetTextureSettings(st); imp.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            // one tile asset per (file, ppu) pair; ppu lives on the texture, so a file used twice shares its scale
            var tilePath = Path.GetDirectoryName(path).Replace("\\", "/") + "/Tile_" + Path.GetFileName(p.file) + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, tilePath); }
            tile.sprite = sprite; tile.colliderType = Tile.ColliderType.None; EditorUtility.SetDirty(tile);

            var g = new GameObject(p.name, typeof(Grid));
            g.transform.SetParent(root.transform, false);
            g.transform.position = floor.TransformPoint(new Vector3(p.x, p.foot, 0));
            var go = new GameObject("Tiles", typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(g.transform, false);
            var map = go.GetComponent<Tilemap>(); map.tileAnchor = Vector3.zero; map.SetTile(Vector3Int.zero, tile);
            var r = go.GetComponent<TilemapRenderer>();
            if (material != null) r.sharedMaterial = material;
            switch (p.mode)
            {
                case M.Floor: r.sortingLayerName = "Default"; r.sortingOrder = 0; break;
                case M.On: r.sortingLayerName = L2Floors.CharacterLayer; r.sortingOrder = Depth(p.parentFoot) + p.bias; break;
                default: r.sortingLayerName = L2Floors.CharacterLayer; r.sortingOrder = Depth(p.foot); break;
            }
            if (p.cw > 0)
            {
                var f = new GameObject("Solid Footprint", typeof(BoxCollider2D));
                f.transform.SetParent(g.transform, false);
                f.transform.position = floor.TransformPoint(new Vector3(p.x, p.foot + p.ch * 0.5f, 0));
                f.GetComponent<BoxCollider2D>().size = new Vector2(p.cw, p.ch);
            }
            var b = sprite.bounds.size;
            log.AppendLine($"{p.name}: {b.x:F2}x{b.y:F2} at ({p.x},{p.foot}) {p.mode} order {r.sortingOrder}");
        }
        Physics2D.SyncTransforms();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
