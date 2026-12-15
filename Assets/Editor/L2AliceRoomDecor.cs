using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Alice room (GF/AliceRoom) pink makeover. Art: furniture cropped from a user-supplied pink bedroom picture (user states
// it is open source; author/licence not verified). No characters/plush toys from that picture are used.
// Same pipeline as the garage props: one single-tile Tilemap per prop, bottom-centre pivot at the foot line.
//   Stand = Characters layer, depth from its foot (Y-sorted with the player)
//   Wall  = hung on the wall face, depth from its foot (always behind standing furniture)
//   On    = sits on another prop (mantel, table, sofa): parent's depth + bias
//   Floor = flat on the floor (rug): Default layer, above the floor tiles, below everything else
[InitializeOnLoad]
public static class L2AliceRoomDecor
{
    const string Art = "Assets/Art/L2/UserProvided/AliceRoomReference";
    const string Request = "Temp/L2AliceRoomDecor.request";
    const string LogPath = "Logs/L2AliceRoomDecor.txt";
    const string RootName = "Pink Room Dressing";
    enum M { Stand, Wall, On, Floor }
    struct P
    {
        public string file, name; public float ppu, x, foot, cw, ch, parentFoot; public M mode; public int bias;
        public P(string f, string n, float ppu, float x, float foot, float cw, float ch, M mode, float parentFoot, int bias)
        { file = f; name = n; this.ppu = ppu; this.x = x; this.foot = foot; this.cw = cw; this.ch = ch; this.mode = mode; this.parentFoot = parentFoot; this.bias = bias; }
    }
    static readonly P[] Props =
    {
        new P("AP_CanopyBed","CanopyBed",54.0f,7.2f,13.4f,2.6f,2.0f,M.Stand,0f,0),
        new P("AP_TripleFrames","TripleFrames",54.0f,7.2f,18.75f,0f,0f,M.Wall,0f,0),
        new P("AP_Nightstand","Nightstand",54.0f,9.15f,15.3f,0.8f,0.3f,M.Stand,0f,0),
        new P("AP_Window","Window",54.0f,9.15f,17.25f,0f,0f,M.Wall,0f,0),
        new P("AP_Vanity","Vanity",54.0f,10.75f,16.45f,1.4f,0.35f,M.Stand,0f,0),
        new P("AP_OvalFrame","OvalFrame",54.0f,12.3f,17.6f,0f,0f,M.Wall,0f,0),
        new P("AP_ButterflyFrame","ButterflyFrame",54.0f,4.0f,17.9f,0f,0f,M.Wall,0f,0),
        new P("AP_Loveseat","Loveseat",54.0f,7.2f,12.15f,2.0f,0.35f,M.Stand,0f,0),
        new P("AP_PinkJar","PinkJar",54.0f,8.75f,12.2f,0f,0f,M.Stand,0f,0),
        new P("AP_CherryChair","CherryChair",54.0f,11.85f,12.0f,1.5f,0.5f,M.Stand,0f,0),
        new P("AP_Bookshelves","Bookshelves",54.0f,4.75f,9.3f,2.7f,0.5f,M.Stand,0f,0),
        new P("AP_TreeTable","CherryTreeTable",54.0f,8.1f,9.3f,1.8f,0.5f,M.Stand,0f,0),
        new P("AP_LowShelf","LowBookShelf",54.0f,11.45f,10.3f,2.6f,0.3f,M.Stand,0f,0),
        new P("AP_Sofa","StrawberrySofa",54.0f,11.45f,9.3f,2.2f,0.5f,M.Stand,0f,0),
    };

    static L2AliceRoomDecor() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    const string RevertRequest = "Temp/L2AliceRoomDecor.revert.request";
    [InitializeOnLoadMethod] static void HookRevert() { EditorApplication.update += PollRevert; }
    static void PollRevert()
    {
        if (!File.Exists(RevertRequest) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(RevertRequest);
        Revert();
    }

    // Back to the original (Codex) furniture: remove the pink dressing + tint layers, re-enable the plain furniture.
    [MenuItem("House Arrest/L2/Alice Room: Restore Original Furniture")]
    public static void Revert()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var room = GameObject.Find("GF").transform.Find("AliceRoom");
        var pink = room.Find(RootName);
        if (pink != null) Undo.DestroyObjectImmediate(pink.gameObject);
        int n = 0;
        var oldDressing = room.Find("Room Dressing");
        if (oldDressing != null)
            foreach (Transform t in oldDressing)
                if (!t.gameObject.activeSelf) { Undo.RecordObject(t.gameObject, "Restore plain furniture"); t.gameObject.SetActive(true); n++; }
        Physics2D.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, $"REVERTED pink dressing removed: {pink != null}; original items re-enabled: {n}\n");
    }

    [MenuItem("House Arrest/L2/Alice Room: Make It Pink")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var floor = GameObject.Find("GF").transform;
        var room = floor.Find("AliceRoom");
        Material material = null;
        foreach (var m in room.GetComponentsInChildren<TilemapRenderer>(true)) { material = m.sharedMaterial; break; }
        var old = room.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Pink room dressing");
        root.transform.SetParent(room, false);
        root.transform.position = floor.position;
        var oldDressing = room.Find("Room Dressing");
        if (oldDressing != null)
            foreach (Transform t in oldDressing)
                if (!t.name.Contains("Wardrobe") && t.gameObject.activeSelf) { Undo.RecordObject(t.gameObject, "Hide plain furniture"); t.gameObject.SetActive(false); }
        var white = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/L2/Placeholders/placeholder_white.png");
        void Tint(string n, float x0, float y0, float x1, float y1, Color c, int order)
        {
            var g = new GameObject(n, typeof(SpriteRenderer));
            g.transform.SetParent(root.transform, false);
            var sr = g.GetComponent<SpriteRenderer>(); sr.sprite = white; sr.color = c; sr.sortingLayerName = "Default"; sr.sortingOrder = order;
            if (material != null) sr.sharedMaterial = material;
            var size = white.bounds.size;
            g.transform.position = floor.TransformPoint(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0));
            g.transform.localScale = new Vector3((x1 - x0) / size.x, (y1 - y0) / size.y, 1);
        }
        Tint("Pink Floor Tint", 2.7f, 9.2f, 13.0f, 16.45f, new Color(1f, 0.62f, 0.78f, 0.55f), 0);
        Tint("Pink Wall Tint", 2.7f, 16.45f, 13.0f, 19.45f, new Color(1f, 0.72f, 0.84f, 0.6f), 1);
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
                case M.Floor: r.sortingLayerName = "Default"; r.sortingOrder = 2; break;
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
