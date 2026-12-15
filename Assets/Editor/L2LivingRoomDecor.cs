using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Living room (1F/MeetingRoom) dressing. Art: user-supplied living-room furniture sheet (user states it is open source;
// author/licence not verified) + OpenGameArt pool table (Lil Pie, CC-BY 3.0) and grand piano (FroFox, CC-BY 4.0).
// Same pipeline as the garage props: one single-tile Tilemap per prop, bottom-centre pivot at the foot line.
//   Stand = Characters layer, depth from its foot (Y-sorted with the player)
//   Wall  = hung on the wall face, depth from its foot (always behind standing furniture)
//   On    = sits on another prop (mantel, table, sofa): parent's depth + bias
//   Floor = flat on the floor (rug): Default layer, above the floor tiles, below everything else
[InitializeOnLoad]
public static class L2LivingRoomDecor
{
    const string Art = "Assets/Art/L2/UserProvided/LivingRoomReference";
    const string Request = "Temp/L2LivingRoomDecor.v5.request";
    const string LogPath = "Logs/L2LivingRoomDecor.txt";
    const string RootName = "Living Room Dressing";
    enum M { Stand, Wall, On, Floor }
    struct P
    {
        public string file, name; public float ppu, x, foot, cw, ch, parentFoot; public M mode; public int bias;
        public P(string f, string n, float ppu, float x, float foot, float cw, float ch, M mode, float parentFoot, int bias)
        { file = f; name = n; this.ppu = ppu; this.x = x; this.foot = foot; this.cw = cw; this.ch = ch; this.mode = mode; this.parentFoot = parentFoot; this.bias = bias; }
    }
    static readonly P[] Props =
    {
        new P("LR_Window","Window",95.3f,36.7f,17.15f,0f,0f,M.Wall,0f,0),
        new P("LR_FamilyPhoto","FamilyPhoto",114.0f,38.9f,18.2f,0f,0f,M.Wall,0f,0),
        new P("LR_BigPlant","BigPlant",67.8f,38.4f,16.0f,1.0f,0.4f,M.Stand,0f,0),
        new P("LR_Sconce","Sconce_L",110.0f,44.6f,17.9f,0f,0f,M.Wall,0f,0),
        new P("LR_Fireplace","Fireplace",74.5f,46.9f,16.95f,2.6f,0.4f,M.Stand,0f,0),
        new P("LR_MantelClock","MantelClock",150.0f,46.4f,18.85f,0f,0f,M.On,16.95f,1),
        new P("LR_FlowerVase","FlowerVase",172.3f,47.7f,18.85f,0f,0f,M.On,16.95f,1),
        new P("LR_Sconce","Sconce_R",110.0f,49.2f,17.9f,0f,0f,M.Wall,0f,0),
        new P("LR_TVStand","TVStand",76.7f,51.9f,16.95f,2.8f,0.4f,M.Stand,0f,0),
        new P("LR_TV","TV",95.4f,51.9f,18.2f,0f,0f,M.On,16.95f,1),
        new P("LR_Bookshelf","Bookshelf",71.7f,54.2f,16.95f,1.3f,0.4f,M.Stand,0f,0),
        new P("LR_Rug","Rug",30.5f,48.0f,8.9f,0f,0f,M.Floor,0f,0),
        new P("LR_Sofa","Sofa",58.5f,48.0f,12.4f,4.2f,0.5f,M.Stand,0f,0),
        new P("LR_PillowYellow","Pillow_Yellow",138.5f,46.6f,13.3f,0f,0f,M.On,12.4f,1),
        new P("LR_PillowBlue","Pillow_Blue",131.8f,49.4f,13.3f,0f,0f,M.On,12.4f,1),
        new P("LR_Throw","Throw",136.2f,45.95f,12.7f,0f,0f,M.On,12.4f,2),
        new P("LR_CoffeeTable","CoffeeTable",62.2f,48.0f,9.7f,2.9f,0.45f,M.Stand,0f,0),
        new P("LR_Teapot","Teapot",179.5f,47.2f,10.75f,0f,0f,M.On,9.7f,1),
        new P("LR_TeaCup","TeaCup",202.5f,48.1f,10.8f,0f,0f,M.On,9.7f,1),
        new P("LR_FruitBowl","FruitBowl",180.5f,48.95f,10.75f,0f,0f,M.On,9.7f,1),
        new P("LR_SideTable","SideTable",70.8f,43.4f,12.9f,1.0f,0.4f,M.Stand,0f,0),
        new P("LR_Lamp","Lamp",115.4f,43.4f,14.25f,0f,0f,M.On,12.9f,1),
        new P("LR_Armchair","Armchair",62.0f,43.3f,10.4f,1.8f,0.5f,M.Stand,0f,0),
        new P("LR_Footstool","Footstool",61.5f,52.3f,8.5f,1.4f,0.4f,M.Stand,0f,0),
        new P("LR_Slippers","Slippers",143.2f,43.3f,8.6f,0f,0f,M.Stand,0f,0),
        new P("LR_Basket","ToyBasket",70.8f,53.6f,11.3f,1.6f,0.4f,M.Stand,0f,0),
        new P("LR_Teddy","Teddy",111.3f,53.6f,11.8f,0f,0f,M.On,11.3f,1),
        new P("LR_BlockRed","Block_Red",156.0f,52.4f,10.6f,0f,0f,M.Stand,0f,0),
        new P("LR_BlockBlue","Block_Blue",156.0f,53.0f,10.2f,0f,0f,M.Stand,0f,0),
        new P("LR_ToyHouse","ToyHouse",134.2f,54.2f,9.6f,0f,0f,M.Stand,0f,0),
        new P("LR_SmallPlant","SmallPlant",83.8f,54.3f,14.6f,0.7f,0.4f,M.Stand,0f,0),
        new P("LR_BigPlant","BigPlant_2",67.8f,54.0f,4.6f,1.0f,0.4f,M.Stand,0f,0),
        new P("Assets/Art/L2/ThirdParty/OGA/PoolTable_LilPie","PoolTable",16.0f,38.2f,-0.6f,3.6f,3.6f,M.Stand,0f,0),
        new P("Assets/Art/L2/ThirdParty/OGA/Piano_FroFox","GrandPiano",32.0f,51.3f,-0.5f,2.6f,1.1f,M.Stand,0f,0),
    };

    static L2LivingRoomDecor() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    [MenuItem("House Arrest/L2/Living Room: Furnish")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var floor = GameObject.Find("1F").transform;
        var room = floor.Find("MeetingRoom");
        Material material = null;
        foreach (var m in room.GetComponentsInChildren<TilemapRenderer>(true)) { material = m.sharedMaterial; break; }
        var old = room.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Living room dressing");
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
