using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Builds the study-window and backyard route points in L2_House (no characters).
// Re-running is safe: everything it makes lives under "L2ExtraRoutes" and is rebuilt.
public static class L2RouteBuilder
{
    const string PrefabFolder = "Assets/Prefabs/L2Routes";
    const string PlaceholderPath = "Assets/Art/L2/Placeholders/placeholder_white.png";
    // Kenney CC0 item art, see Assets/Art/L2/ThirdParty/Kenney/CREDITS.md
    const string KenneyFolder = "Assets/Art/L2/ThirdParty/Kenney/";
    static SpriteRenderer iconStyle;
    static readonly StringBuilder Report = new StringBuilder();
    static Collider2D playerCollider;
    static Vector2 probeSize;

    [MenuItem("House Arrest/L2/Build Window, Yard and Patrol Routes")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "L2_House") { Debug.LogError("Open L2_House first."); return; }
        Report.Clear();
        grounds = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Ground")).ToArray();
        Physics2D.SyncTransforms();
        foreach (var c in UnityEngine.Object.FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) c.GenerateGeometry();

        var player = GameObject.Find("L2_Player_Alex");
        playerCollider = player.GetComponent<Collider2D>();
        probeSize = new Vector2(playerCollider.bounds.size.x * .9f, Mathf.Min(1.5f, playerCollider.bounds.size.y * .85f));
        // The player's body sprite ("visual"), not its shadow.
        var playerVisual = player.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.enabled && r.name != "Shadow")
            .OrderByDescending(r => r.name == "visual").ThenByDescending(r => r.sortingOrder).FirstOrDefault();
        var sprite = AssetDatabase.LoadAllAssetsAtPath(PlaceholderPath).OfType<Sprite>().First();
        iconStyle = playerVisual;
        Sprite Kenney(string file) => AssetDatabase.LoadAllAssetsAtPath(KenneyFolder + file).OfType<Sprite>().First();
        var keySprite = Kenney("kenney_1bit_key_yellow.png");
        var snackSprite = Kenney("kenney_food_biscuit.png");
        var screwdriverSprite = Kenney("kenney_generic_screwdriver.png");
        AddIcon("Assets/Prefabs/L2FrontRoute/Screwdriver.prefab", screwdriverSprite);
        var gf = GameObject.Find("1F").transform;
        var f1 = GameObject.Find("GF").transform;

        DoorController Door(string prefix) => UnityEngine.Object.FindObjectsByType<DoorController>(FindObjectsSortMode.None).First(d => d.name.StartsWith(prefix));

        Directory.CreateDirectory(PrefabFolder);
        var gatePosition = UnityEngine.Object.FindFirstObjectByType<L2WoodenGate>(FindObjectsInactive.Include)?.transform.position ?? new Vector3(-7.52f, 4.01f, 0);
        var old = GameObject.Find("L2ExtraRoutes");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject("L2ExtraRoutes");
        var marks = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t != null && t.root.name != "L2ExtraRoutes").ToArray();
        Transform Mark(string prefix) => marks.First(t => t.name.StartsWith(prefix));
        Undo.RegisterCreatedObjectUndo(root, "Build L2 routes");

        // Prefabs (invisible trigger points like the front-door route; visuals are plain placeholders, no AI art).
        var bedsheetP = PointPrefab("Bedsheet", L2RoutePoint.Action.Bedsheet, .65f);
        var snackP = PointPrefab("Snack", L2RoutePoint.Action.Snack, .65f, icon: snackSprite);
        var yardKeyP = PointPrefab("YardKey", L2RoutePoint.Action.YardKey, .7f, icon: keySprite);
        var windowP = PointPrefab("StudyWindow", L2RoutePoint.Action.StudyWindow, .9f, sprite, true);
        var backDoorP = PointPrefab("BackDoor", L2RoutePoint.Action.BackDoor, .9f);
        var yardExitP = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/YardExit.prefab");

        // Study window route.
        Place(bedsheetP, root, gf, Mark("Item_Bedsheet").position, "Bedsheet");
        // The window sits in the study's top wall: put the bars on the wall and the
        // interaction point on the floor just below it.
        Vector2 barsMarker = Mark("WindowBars_Interact").position;
        var wallHit = Physics2D.RaycastAll(barsMarker, Vector2.up, 10f).FirstOrDefault(h => !h.collider.isTrigger);
        float wallY = wallHit.collider != null ? wallHit.point.y : barsMarker.y + 1.5f;
        var window = Place(windowP, root, gf, new Vector2(barsMarker.x, wallY - .9f), "StudyWindow");
        var bars = window.transform.Find("Visual");
        bars.position = new Vector3(window.transform.position.x, wallY + .75f, 0);
        Report.AppendLine($"Study wall line y={wallY:0.00} (hit {(wallHit.collider != null ? wallHit.collider.name : "nothing")})");
        PrefabUtility.RecordPrefabInstancePropertyModifications(bars);

        // Move the crafting point from mid-floor to the front of the bedroom desk.
        var craft = UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).First(p => p.Kind == L2RoutePoint.Action.Craft);
        Undo.RecordObject(craft.transform, "Move craft point");
        craft.transform.position = Snap(gf, (Vector2)gf.position + new Vector2(5.6f, -2.9f), "Craft desk"); // in front of the bedroom desk
        PrefabUtility.RecordPrefabInstancePropertyModifications(craft.transform);

        // Backyard route.
        foreach (var snack in marks.Where(t => t.name.StartsWith("Item_Snack_")).OrderBy(t => t.name))
        {
            if (snack.name.StartsWith("Item_Snack_01") && f1.Find("Kitchen/Kitchen_Fridge_Snack") != null) continue;
            Place(snackP, root, f1, snack.position, "Snack" + snack.name.Substring(10, 3));
        }
        var backDoor = Door("Door_Backyard");
        var doorBox = (BoxCollider2D)backDoor.solidCollider;
        Vector2 doorCentre = doorBox.transform.TransformPoint(doorBox.offset);
        Vector2 living = Mark("Room_Living").position;
        float inside = Mathf.Sign(living.x - doorCentre.x);
        var backPoint = Place(backDoorP, root, f1, doorCentre + new Vector2(inside * .9f, 0), "BackDoor");
        SetRef(backPoint.GetComponent<L2RoutePoint>(), "door", backDoor);
        var so = new SerializedObject(backDoor);
        so.FindProperty("interactionHandledExternally").boolValue = true;
        so.ApplyModifiedProperties();
        Place(yardExitP, root, f1, gatePosition, "YardExit");
        // Hidden until Doge is bribed; then it appears just inside the back door.
        var yardKey = Place(yardKeyP, root, f1, doorCentre + new Vector2(inside * 2f, -.6f), "YardKey");
        yardKey.SetActive(false);

        // Characters come from the team's character branch (art + animator, left untouched).
        // Each is wrapped in an L2_* prefab that adds the Level 2 behaviour, speech-bubble icons
        // (Kenney Emotes, CC0) and sounds (CC0, see Art/L2/ThirdParty/CREDITS.md).
        var icons = LoadEmotes();
        AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{file}");
        var step = Clip("footstep.ogg");

        var mom = Character("L2_Mom", "Assets/Characters/NPCs/Mom/NPC_Mom.prefab", 1.05f, typeof(L2MomAI), root, playerVisual, icons);
        if (mom != null)
        {
            mom.transform.position = Mark("MomSpawn").position;
            var ai = mom.GetComponent<L2MomAI>();
            ai.waypoints = marks.Where(t => t.name.StartsWith("Mom_WP_")).OrderBy(t => t.name).ToArray();
            ai.cookSpot = Mark("MomSpawn");
            ai.stepClip = step;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            PrefabUtility.RecordPrefabInstancePropertyModifications(mom.transform);
            Report.AppendLine($"Mom: {ai.waypoints.Length} waypoints, cooks at {(Vector2)ai.cookSpot.position}");
        }

        var dad = Character("L2_Dad", "Assets/Characters/NPCs/Dad/DadGenerated/NPC_Dad.prefab", 1.1f, typeof(L2DadAI), root, playerVisual, icons);
        if (dad != null)
        {
            var ai = dad.GetComponent<L2DadAI>();
            ai.sofaSpot = Mark("DadSpawn");
            dad.transform.position = ai.sofaSpot.position;
            ai.waypoints = marks.Where(t => t.name.StartsWith("Dad_WP_")).OrderBy(t => t.name).ToArray();
            ai.tv = marks.FirstOrDefault(t => t.name == "TV");
            var blind = marks.FirstOrDefault(t => t.name.StartsWith("Zone_DadTVBlindSpot"));
            ai.tvBlindSpot = blind != null ? blind.GetComponent<Collider2D>() : null;
            ai.snoreClip = Clip("snore.ogg");
            ai.tvClip = Clip("tv_static.wav");
            ai.stepClip = step;
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            PrefabUtility.RecordPrefabInstancePropertyModifications(dad.transform);
            Report.AppendLine($"Dad: {ai.waypoints.Length} waypoints, sofa at {(Vector2)ai.sofaSpot.position}, TV {(ai.tv != null ? "found" : "MISSING")}, blind spot {(ai.tvBlindSpot != null ? "found" : "MISSING")}");
        }

        var doge = Character("L2_Doge", "Assets/Characters/NPCs/Doge/NPC_Doge.prefab", .5f, typeof(L2DogeAI), root, playerVisual, icons);
        if (doge != null)
        {
            var ai = doge.GetComponent<L2DogeAI>();
            doge.transform.position = Mark("DogeSpawn").position;
            var zone = marks.FirstOrDefault(t => t.name.StartsWith("Zone_DogZone"));
            ai.dogZone = zone != null ? zone.GetComponent<Collider2D>() : null;
            ai.dogHouse = marks.FirstOrDefault(t => t.name == "DogHouse");
            // He slides the key under the back door: bring it to the outside of the back door.
            var outside = new GameObject("Doge_KeyDrop");
            outside.transform.SetParent(root.transform, false);
            outside.transform.position = doorCentre - new Vector2(inside * 1.2f, 0);
            ai.bribeSpot = outside.transform;
            ai.carriedKey = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/L2/ThirdParty/Kenney/kenney_1bit_key_yellow.png");
            ai.barkClip = Clip("dog_bark.wav");
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            PrefabUtility.RecordPrefabInstancePropertyModifications(doge.transform);
            Report.AppendLine($"Doge: zone {(ai.dogZone != null ? "found" : "MISSING")}, dog house {(ai.dogHouse != null ? "found" : "MISSING")}, key drop at {(Vector2)outside.transform.position}");
        }
        Report.AppendLine($"Icons: {icons.Count(kv => kv.Value != null)}/5, sounds: footstep {step != null}, snore {Clip("snore.ogg") != null}, tv {Clip("tv_static.wav") != null}, bark {Clip("dog_bark.wav") != null}");


        // Stacked floors: the front-door route points belong to a floor too.
        foreach (var rp in UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rp.transform.root.name != "FrontDoorRoute" || rp.Kind == L2RoutePoint.Action.Stairs) continue;
            string f = rp.Kind == L2RoutePoint.Action.FrontDoor || rp.Kind == L2RoutePoint.Action.Exit ? "GF" : "1F";
            var m = rp.GetComponent<L2FloorMember>();
            if (m == null) m = Undo.AddComponent<L2FloorMember>(rp.gameObject);   // == null, not ?? (Unity fake null)
            m.floor = f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(m);
        }

        // Route controller references.
        var route = player.GetComponent<L2FrontDoorRoute>();
        var rso = new SerializedObject(route);
        rso.FindProperty("spawnPoint").objectReferenceValue = Mark("PlayerSpawn");
        rso.ApplyModifiedProperties();

        Verify(gf, f1, Door("Door_Backyard"), Door("Door_Front"));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        var log = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2RouteBuild.txt"));
        File.WriteAllText(log, Report.ToString());
        Debug.Log("L2 routes built. Report: " + log + "\n" + Report);
    }

    static GameObject PointPrefab(string name, L2RoutePoint.Action action, float radius, Sprite barsSprite = null, bool bars = false, Sprite icon = null)
    {
        var go = new GameObject(name);
        if (icon != null) MakeIcon(go.transform, icon);
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true; circle.radius = radius;
        var point = go.AddComponent<L2RoutePoint>();
        var s = new SerializedObject(point);
        s.FindProperty("action").enumValueIndex = (int)action;
        if (bars)
        {
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            for (int i = 0; i < 4; i++)
            {
                var bar = new GameObject("Bar" + i).AddComponent<SpriteRenderer>();
                bar.sprite = barsSprite; bar.color = new Color(.55f, .58f, .62f);
                bar.sortingOrder = 30;
                bar.transform.SetParent(visual, false);
                bar.transform.localPosition = new Vector3(-.6f + i * .4f, 0, 0);
                bar.transform.localScale = new Vector3(.09f, 1.3f, 1);
            }
            s.FindProperty("stateVisual").objectReferenceValue = visual.gameObject;
        }
        s.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }


    static void MakeIcon(Transform parent, Sprite icon)
    {
        var old = parent.Find("Icon");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var r = new GameObject("Icon").AddComponent<SpriteRenderer>();
        r.transform.SetParent(parent, false);
        r.sprite = icon;
        if (iconStyle != null) { r.sortingLayerID = iconStyle.sortingLayerID; r.sortingOrder = iconStyle.sortingOrder; }
    }

    // Adds the item art to an existing pickup prefab (keeps its trigger and route settings).
    static void AddIcon(string prefabPath, Sprite icon)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        MakeIcon(root.transform, icon);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static GameObject Place(GameObject prefab, GameObject root, Transform floor, Vector2 desired, string label)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        go.name = label;
        go.transform.position = Snap(floor, desired, label);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        go.AddComponent<L2FloorMember>().floor = floor.name;
        return go;
    }


    static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).objectReferenceValue = value;
        s.ApplyModifiedProperties();
    }

    // ---- walkability ----
    static Tilemap Ground(Transform floor) => floor.Find("Ground").GetComponent<Tilemap>();
    // Floors and the stair corridor all have a "Ground" tilemap.
    static Tilemap[] grounds = new Tilemap[0];
    // Stacked floors: walkability is checked for one floor at a time (plus the shared stairs).
    static string ctxFloor = "";
    static bool AnyGround(Vector2 p) => grounds.Any(m => (ctxFloor == "" || L2Floors.CountsOn(m, ctxFloor)) && m.HasTile(m.WorldToCell(p)));

    static bool Walkable(Transform floor, Vector2 p, Vector2 size, bool ignoreAllDoors, Collider2D[] alsoIgnore = null)
    {
        if (!AnyGround(p)) return false;
        foreach (var hit in Physics2D.OverlapBoxAll(p, size, 0))
        {
            if (hit.isTrigger || hit == playerCollider) continue;
            if (ctxFloor != "" && !L2Floors.CountsOn(hit, ctxFloor)) continue;
            var door = hit.GetComponentInParent<DoorController>();
            if (door != null && (ignoreAllDoors || !door.isLocked)) continue;
            if (alsoIgnore != null && alsoIgnore.Contains(hit)) continue;
            return false;
        }
        return true;
    }

    static Vector2 Snap(Transform floor, Vector2 desired, string label)
    {
        ctxFloor = floor.name;
        for (float r = 0; r <= 3f; r += .25f)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(r * 8));
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2 / steps;
                var p = desired + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (Walkable(floor, p, probeSize, true))
                {
                    Report.AppendLine($"{label}: {desired} -> {p} (moved {r:0.00})");
                    return p;
                }
            }
        }
        Report.AppendLine($"{label}: {desired} NO WALKABLE SPOT within 3 units");
        return desired;
    }

    static List<Vector2> FindPath(Transform floor, Vector2 from, Vector2 to, bool ignoreAllDoors)
    {
        ctxFloor = floor.name;
        const float cell = .25f;
        var small = probeSize * .7f;
        Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / cell));
        Vector2 Pos(Vector2Int k) => new Vector2(k.x * cell, k.y * cell);
        var start = Key(from); var goal = Key(to);
        var prev = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (queue.Count > 0 && prev.Count < 200000)
        {
            var k = queue.Dequeue();
            if ((k - goal).sqrMagnitude <= 2) { goal = k; break; }
            foreach (var d in dirs)
            {
                var n = k + d;
                if (prev.ContainsKey(n) || !Walkable(floor, Pos(n), small, ignoreAllDoors)) continue;
                prev[n] = k; queue.Enqueue(n);
            }
        }
        var path = new List<Vector2>();
        if (!prev.ContainsKey(goal) || (goal - Key(to)).sqrMagnitude > 2) return path;
        for (var k = goal; ; k = prev[k]) { path.Add(Pos(k)); if (k == start) break; }
        path.Reverse();
        return path;
    }

    static List<Vector2> Simplify(List<Vector2> path)
    {
        var result = new List<Vector2>();
        for (int i = 0; i < path.Count; i++)
        {
            bool corner = i == 0 || i == path.Count - 1 ||
                (path[i] - path[i - 1]).normalized != (path[i + 1] - path[i]).normalized;
            if (corner) result.Add(path[i]);
        }
        return result;
    }

    const string AudioFolder = "Assets/Audio/L2/ThirdParty";
    const string EmoteFolder = "Assets/Art/L2/ThirdParty/Kenney/Emotes";

    static Dictionary<string, Sprite> LoadEmotes()
    {
        var d = new Dictionary<string, Sprite>();
        foreach (var k in new[] { "question", "alert", "sleep", "heart", "bark" })
            d[k] = AssetDatabase.LoadAssetAtPath<Sprite>($"{EmoteFolder}/emote_{k}.png");
        return d;
    }

    // Wraps a team character prefab in an L2_* prefab with the behaviour script, emotes and sound.
    static GameObject Character(string name, string artPath, float heightRatio, Type ai, GameObject root, SpriteRenderer playerVisual, Dictionary<string, Sprite> icons)
    {
        var artPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(artPath);
        if (artPrefab == null) { Report.AppendLine($"{name}: {artPath} not found (import it from the character branch)."); return null; }
        var wrapper = new GameObject(name);
        wrapper.AddComponent(ai);
        var art = (GameObject)PrefabUtility.InstantiatePrefab(artPrefab);
        art.transform.SetParent(wrapper.transform, false);
        var artRenderer = art.GetComponentInChildren<SpriteRenderer>();
        float targetHeight = playerCollider.bounds.size.y * heightRatio;
        if (artRenderer != null && artRenderer.sprite != null)
        {
            float height = artRenderer.bounds.size.y;
            if (height > 0) art.transform.localScale *= targetHeight / height;
            art.transform.localPosition -= artRenderer.bounds.center - wrapper.transform.position;
            if (playerVisual != null) { artRenderer.sortingLayerID = playerVisual.sortingLayerID; artRenderer.sortingOrder = playerVisual.sortingOrder; }
            Report.AppendLine($"{name} art: sprite {artRenderer.sprite.name}, scaled to {targetHeight:0.00} units tall");
        }
        var emote = wrapper.AddComponent<L2Emote>();
        emote.height = targetHeight * .5f + .45f;
        emote.question = icons["question"]; emote.alert = icons["alert"]; emote.sleep = icons["sleep"]; emote.heart = icons["heart"]; emote.bark = icons["bark"];
        wrapper.AddComponent<L2Sound>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabFolder}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(wrapper);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
    }

    static void Verify(Transform gf, Transform f1, DoorController backDoor, DoorController frontDoor)
    {
        Report.AppendLine("--- reachability from the bedroom spawn (locked doors block, unlocked doors open) ---");
        var points = UnityEngine.Object.FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None);
        Vector2 spawn = GameObject.Find("L2_Player_Alex").transform.position;
        // 1F part: bedroom -> platform (still 1F); GF part: platform -> the point (floor switched).
        var landing = GameObject.Find("Landing_Mid");
        Vector2 landing1F = landing != null ? (Vector2)landing.transform.position : spawn;
        bool toUpstairs = landing == null || FindPath(gf, spawn, landing1F, false).Count > 0;
        Report.AppendLine("1F bedroom -> GF stair landing: " + (toUpstairs ? "reachable" : "NOT REACHABLE"));
        foreach (var p in points)
        {
            bool locked = p.Kind == L2RoutePoint.Action.Exit || p.Kind == L2RoutePoint.Action.YardExit;
            bool on1F = L2Floors.FloorOf(p.transform) == "GF";
            bool ok = on1F ? toUpstairs && FindPath(f1, landing1F, p.transform.position, ignoreAllDoors: locked).Count > 0
                           : FindPath(gf, spawn, p.transform.position, ignoreAllDoors: locked).Count > 0;
            Report.AppendLine($"{p.Kind} '{p.name}' ({(on1F ? "GF" : "1F")}): {(ok ? "reachable" : "NOT REACHABLE")}{(locked ? " (with its locked door opened)" : "")}");
        }
        var yard = points.First(p => p.Kind == L2RoutePoint.Action.YardExit).transform.position;
        bool bypass = FindPath(f1, landing1F, yard, ignoreAllDoors: false).Count > 0;
        Report.AppendLine("Yard fence reachable WITHOUT unlocking the back door: " + (bypass ? "YES (route can be skipped!)" : "no (good)"));
        ctxFloor = "";
    }
}
