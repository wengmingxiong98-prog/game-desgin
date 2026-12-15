using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Calligraphy scrolls (study + main bedroom walls), scholar tools on the study writing desk, and the backyard garden.
// Art: ScholarReference (user-supplied Chinese furniture sheet) and GardenReference (user-supplied garden picture,
// cut out and pixelated). The user states both are open source; author/licence not verified.
// Same prop pipeline as the living room: one single-tile Tilemap per prop, bottom-centre pivot at the foot line.
[InitializeOnLoad]
public static class L2ScholarAndGarden
{
    const string Request = "Temp/L2ScholarAndGarden.v2.request";
    const string LogPath = "Logs/L2ScholarAndGarden.txt";
    const string SC = "Assets/Art/L2/UserProvided/ScholarReference/", GD = "Assets/Art/L2/UserProvided/GardenReference/";
    enum M { Stand, Wall, OnRef, Floor }
    struct P
    {
        public string file, name; public float ppu, x, foot, cw, ch; public M mode; public bool flip;
        public P(string f, string n, float ppu, float x, float foot, float cw, float ch, M mode, bool flip = false)
        { file = f; name = n; this.ppu = ppu; this.x = x; this.foot = foot; this.cw = cw; this.ch = ch; this.mode = mode; this.flip = flip; }
    }
    static readonly P[] Study =
    {
        new P(SC+"SC_Scroll_A","Scroll_LeftOfPrint",115f,5.25f,7.55f,0,0,M.Wall),
        new P(SC+"SC_Scroll_B","Scroll_RightOfWindow",115f,12.3f,7.55f,0,0,M.Wall),
        new P(SC+"SC_BrushHolder","Desk_BrushHolder",170f,9.9f,1.46f,0,0,M.OnRef),
        new P(SC+"SC_Inkstone","Desk_Inkstone",200f,11.22f,1.46f,0,0,M.OnRef),
        new P(SC+"SC_ScrollBasket","ScrollBasket_ByDesk",190f,12.55f,0.6f,0.4f,0.25f,M.Stand),
    };
    static readonly P[] Bedroom =
    {
        new P(SC+"SC_Scroll_A","Scroll_Couplet_L",115f,-14.95f,17.0f,0,0,M.Wall),
        new P(SC+"SC_Scroll_B","Scroll_Couplet_R",115f,-13.95f,17.0f,0,0,M.Wall),
    };
    static readonly P[] Garden =
    {
        new P(GD+"GD_PineA","Pine_1",20f,58.6f,2.3f,0.5f,0.3f,M.Stand),
        new P(GD+"GD_PineA","Pine_2",20f,62.9f,0.6f,0.5f,0.3f,M.Stand,true),
        new P(GD+"GD_PineA","Pine_3",20f,58.3f,-10.3f,0.5f,0.3f,M.Stand,true),
        new P(GD+"GD_PineA","Pine_4",20f,62.9f,-11.4f,0.5f,0.3f,M.Stand),
        new P(GD+"GD_PineA","Pine_5",20f,47.7f,-13.8f,0.5f,0.3f,M.Stand),
        new P(GD+"GD_PineA","Pine_6",20f,51.5f,-13.5f,0.5f,0.3f,M.Stand,true),
        new P(GD+"GD_Fountain","Fountain",20f,55.5f,-15.6f,2.0f,0.9f,M.Stand),
        new P(GD+"GD_Umbrella","UmbrellaTable",20f,60.6f,-15.4f,1.0f,0.4f,M.Stand),
        new P(GD+"GD_FlowersRed","Flowers_Red_1",20f,58.2f,-0.8f,0,0,M.Stand),
        new P(GD+"GD_FlowersYellow","Flowers_Yellow_1",20f,61.6f,-9.0f,0,0,M.Stand),
        new P(GD+"GD_FlowersBlue","Flowers_Blue_1",20f,63.2f,-1.6f,0,0,M.Stand),
        new P(GD+"GD_FlowersRed","Flowers_Red_2",20f,49.2f,-17.1f,0,0,M.Stand,true),
        new P(GD+"GD_FlowersYellow","Flowers_Yellow_2",20f,52.6f,-17.2f,0,0,M.Stand),
        new P(GD+"GD_FlowersBlue","Flowers_Blue_2",20f,58.9f,-17.2f,0,0,M.Stand,true),
        new P(GD+"GD_FlowersRed","Flowers_Red_3",20f,62.7f,-17.0f,0,0,M.Stand),
    };

    static L2ScholarAndGarden() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    [MenuItem("House Arrest/L2/Scrolls, Study Desk and Garden: Furnish")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        var noteR = GameObject.Find("GF").transform.Find("StudyRoom/Study Dressing/Open notebook").GetComponentInChildren<Renderer>();
        log.AppendLine($"desk ref: {noteR.sortingLayerName} {noteR.sortingOrder}");
        Furnish("GF", "StudyRoom", "Scholar Dressing", Study, noteR, log);
        Furnish("GF", "MainBedRoom", "Scholar Dressing", Bedroom, null, log);
        Furnish("1F", "yard", "Garden Dressing", Garden, null, log);
        Physics2D.SyncTransforms();
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }

    static void Furnish(string floorName, string roomName, string rootName, P[] props, Renderer refR, System.Text.StringBuilder log)
    {
        var floor = GameObject.Find(floorName).transform;
        var room = floor.Find(roomName);
        Material material = null;
        foreach (var m in room.GetComponentsInChildren<TilemapRenderer>(true)) { material = m.sharedMaterial; break; }
        var old = room.Find(rootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject(rootName);
        Undo.RegisterCreatedObjectUndo(root, rootName);
        root.transform.SetParent(room, false);
        root.transform.position = floor.position;
        int Depth(float y) => Mathf.RoundToInt(-floor.TransformPoint(new Vector3(0, y, 0)).y * 100);
        foreach (var p in props)
        {
            string path = p.file + ".png";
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
            var tilePath = Path.GetDirectoryName(path).Replace("\\", "/") + "/Tile_" + Path.GetFileName(p.file) + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, tilePath); }
            tile.sprite = sprite; tile.colliderType = Tile.ColliderType.None; EditorUtility.SetDirty(tile);

            var g = new GameObject(p.name, typeof(Grid));
            g.transform.SetParent(root.transform, false);
            g.transform.position = floor.TransformPoint(new Vector3(p.x, p.foot, 0));
            if (p.flip) g.transform.localScale = new Vector3(-1, 1, 1);
            var go = new GameObject("Tiles", typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(g.transform, false);
            var map = go.GetComponent<Tilemap>(); map.tileAnchor = Vector3.zero; map.SetTile(Vector3Int.zero, tile);
            var r = go.GetComponent<TilemapRenderer>();
            if (material != null) r.sharedMaterial = material;
            switch (p.mode)
            {
                case M.Floor: r.sortingLayerName = "Default"; r.sortingOrder = 0; break;
                case M.OnRef: r.sortingLayerName = refR.sortingLayerName; r.sortingOrder = refR.sortingOrder + 1; break;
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
            log.AppendLine($"{floorName}/{roomName}/{p.name}: {b.x:F2}x{b.y:F2} at ({p.x},{p.foot}) {p.mode} {r.sortingLayerName}:{r.sortingOrder}");
        }
    }
}
