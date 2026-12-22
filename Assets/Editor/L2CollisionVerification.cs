using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Tilemaps;

// Runs the real movement component and 2D solver without saving test objects.
[InitializeOnLoad]
public static class L2CollisionVerification
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Call(PlayerMovement mover, string name) => typeof(PlayerMovement).GetMethod(name, Private).Invoke(mover, null);
    static void DynamicInputUpdate() => InputSystem.Update();
    static void Check(bool pass, string message) { if (!pass) throw new Exception(message); Debug.Log("[L2Collision] PASS " + message); }
    static L2CollisionVerification() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!SessionState.GetBool("L2CollisionPending", false) || !EditorApplication.isPlaying || Time.frameCount < 5) return;
        SessionState.SetBool("L2CollisionPending", false);
        try { Verify(); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        SessionState.SetBool("L2CollisionPending", true);
        EditorApplication.EnterPlaymode();
    }
    static void Verify()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var maps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToArray();
        var walls = maps.Where(t => t.name == "AirWalls").ToArray();
        Check(walls.Length == 2, "Both floors have solid wall tilemaps");
        foreach (var wall in walls)
        {
                        var ground = wall.transform.parent.Find("Ground").GetComponent<Tilemap>();
            Check(wall.GetComponent<TilemapRenderer>() == null, "Air walls are invisible");
            Check(wall.cellBounds.yMax == ground.cellBounds.yMax + 2, "Upper collision is moved up exactly one tile cell");
            Check(wall.cellBounds.yMin == ground.cellBounds.yMin - 1, "Bottom boundary stays at floor edge");
            Check(!wall.transform.parent.Find("Wall-True").GetComponent<Rigidbody2D>().simulated, "Visual wall no longer has duplicate collision");
            Check(!wall.transform.parent.Find("BoundaryFrame").GetComponent<MeshRenderer>().enabled, "Boundary helper lines are hidden");
            Vector3Int highest = default; bool foundTop = false;
            foreach (var groundCell in ground.cellBounds.allPositionsWithin)
                if (ground.HasTile(groundCell) && (!foundTop || groundCell.y > highest.y)) { highest = groundCell; foundTop = true; }
            Check(foundTop, "Top floor cell exists");
            for (int row = 1; row <= 1; row++) Check(!wall.HasTile(highest + Vector3Int.up * row), "One-cell upper allowance: row=" + row);
            Check(wall.HasTile(highest + Vector3Int.up * 2), "Top boundary still blocks beyond allowance");
            var tileCollider = wall.GetComponent<TilemapCollider2D>();
            Check(tileCollider != null && tileCollider.enabled && !tileCollider.isTrigger, wall.transform.parent.name + " wall collider is solid");
            Check(wall.GetComponent<CompositeCollider2D>().pathCount > 0, "Wall collision geometry exists after normal startup");
        }
        Check(maps.Where(t => t.name == "Wall-Fake").All(t => t.GetComponent<Collider2D>() == null), "Upper decorative wall faces stay non-solid");
        var player = GameObject.Find("L2_Player_Alex");
        var mover = player.GetComponent<PlayerMovement>();
        var body = player.GetComponent<Rigidbody2D>();
        Call(mover, "Awake");
        InputSystem.settings = UnityEngine.Object.Instantiate(InputSystem.settings);
        InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var doors = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)).ToArray();
        Check(doors.Length == 6, "Exactly six original Level 2 doors replaced");
        foreach (var door in doors)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Door-left_right.prefab").GetComponent<DoorController>();
            Check(door.closedSprite == source.closedSprite && door.openSprite == source.openSprite, "Uses Level 1 prefab: " + door.name);
            var triggerEnter = typeof(DoorController).GetMethod("OnTriggerEnter2D", Private);
            var triggerExit = typeof(DoorController).GetMethod("OnTriggerExit2D", Private);
            var doorUpdate = typeof(DoorController).GetMethod("Update", Private);
            void PressDoorKey()
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); DynamicInputUpdate();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E)); DynamicInputUpdate();
                doorUpdate.Invoke(door, null);
            }
            bool before = door.isOpen;
            PressDoorKey();
            Check(door.isOpen == before, "E outside range does not operate door");
            triggerEnter.Invoke(door, new object[] { player.GetComponent<Collider2D>() });
            PressDoorKey();
            Check(door.isOpen == (door.isLocked ? before : !before), "E respects proximity and lock: " + door.name);
            Check(door.solidCollider.enabled == !door.isOpen, "Door blocking follows open state");
            Check(door.GetComponent<SpriteRenderer>().sprite == (door.isOpen ? door.openSprite : door.closedSprite), "Open/closed sprite matches state");
            if (!door.isLocked) { PressDoorKey(); Check(door.isOpen == before, "Second E closes door"); }
            triggerExit.Invoke(door, new object[] { player.GetComponent<Collider2D>() });
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); DynamicInputUpdate();
        var originalMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            // Put the real scene player in an isolated area with a wall and open doorway.
            // The wall has a two-unit opening centred on y=0.
            foreach (float y in new[] {-3f, 3f})
            {
                var barrier = new GameObject("Collision verification wall");
                barrier.transform.position = new Vector3(1002, y, 0);
                barrier.AddComponent<BoxCollider2D>().size = new Vector2(1, 4);
            }
            void Position(float y)
            {
                body.position = new Vector2(1000, y + 0.079074f);
                body.linearVelocity = Vector2.zero;
                Physics2D.SyncTransforms();
            }
            void Step(int count, params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                DynamicInputUpdate();
                Call(mover, "Update");
                for (int i = 0; i < count; i++) { Call(mover, "FixedUpdate"); Physics2D.Simulate(0.02f); }
            }
            Position(-3);
            Step(100, Key.D);
            Check(body.position.x < 1001.5f && body.position.x > 1000.5f, "Holding right for 2 seconds stops at wall: x=" + body.position.x);
            Position(-4);
            Step(50, Key.D, Key.W);
            Check(body.position.x < 1001.5f && body.position.y > -2.2f, "Diagonal movement slides along wall without crossing");
            Position(0);
            Step(100, Key.D);
            Check(body.position.x > 1005f, "Open doorway remains passable: x=" + body.position.x);
            Step(1);
            Check(body.linearVelocity.sqrMagnitude < 0.001f, "Releasing keys stops movement");
            Step(1, Key.D);
            Call(mover, "OnDisable");
            Check(body.linearVelocity.sqrMagnitude < 0.001f, "Switching off character stops residual movement");
            // Verify the actual tilemap stops the same player too.
            var map = walls[0];
            Vector3Int cell = default;
            bool found = false;
            foreach (var c in map.cellBounds.allPositionsWithin)
                if (map.HasTile(c) && !map.HasTile(c + Vector3Int.down) && !map.HasTile(c + Vector3Int.down * 2))
                { cell = c; found = true; break; }
            Check(found, "Found actual wall edge for scene collision test");
            Vector2 centre = map.GetCellCenterWorld(cell);
            body.position = centre + Vector2.down * 2.2f + Vector2.up * 0.079074f;
            Physics2D.SyncTransforms();
            Step(100, Key.W);
            Check(body.position.y - 0.079074f < centre.y - 0.45f, "Actual Level 2 wall blocks player");
            foreach (var boundary in walls)
            {
                var floor = boundary.transform.parent;
                var ground = floor.Find("Ground").GetComponent<Tilemap>();
                var trueWall = floor.Find("Wall-True").GetComponent<Tilemap>();
                var fakeWall = floor.Find("Wall-Fake").GetComponent<Tilemap>();
                foreach (bool wallFace in new[] { true, false })
                foreach (var direction in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right })
                {
                    bool tested = false;
                    foreach (var candidate in ground.cellBounds.allPositionsWithin)
                    {
                        if (direction == Vector3Int.up) continue; // The upper allowance is explicitly tested below.
                        var outside = candidate + direction;
                        if (!ground.HasTile(candidate) || ground.HasTile(outside) || !ground.HasTile(candidate - direction)) continue;
                        if ((trueWall.HasTile(outside) || fakeWall.HasTile(outside)) != wallFace) continue;
                        Vector2 start = ground.GetCellCenterWorld(candidate - direction);
                        var overlaps = Physics2D.OverlapBoxAll(start, player.GetComponent<Collider2D>().bounds.size, 0);
                        if (overlaps.Any(c => !c.isTrigger && c.gameObject != player)) continue;
                        body.position = start + Vector2.up * 0.079074f;
                        body.linearVelocity = Vector2.zero; Physics2D.SyncTransforms();
                        Step(100, direction == Vector3Int.up ? Key.W : direction == Vector3Int.down ? Key.S : direction == Vector3Int.left ? Key.A : Key.D);
                        var endCell = ground.WorldToCell(body.position - Vector2.up * 0.079074f);
                        bool withinArea = false;
                        for (int row = 0; row <= 1; row++) withinArea |= ground.HasTile(endCell - Vector3Int.up * row);
                        Check(withinArea, "Cannot enter " + (wallFace ? "wall face" : "black area") + " on " + floor.name + " direction=" + direction);
                        tested = true; break;
                    }
                    if (!tested) Debug.Log("[L2Collision] No exposed " + (wallFace ? "wall" : "void") + " candidate in direction " + direction + " on " + floor.name);
                }
            }
            foreach (var door in doors)
            {
                bool front = door.name.StartsWith("Door_Front");
                Vector2 direction = front ? Vector2.up : Vector2.right;
                bool locked = door.isLocked;
                door.isLocked = false;
                door.isOpen = false; door.ApplyDoorState();
                Vector2 doorCentre = door.solidCollider.bounds.center;
                var ground = door.transform.parent.parent.Find("Ground").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                for (int n = -3; n <= 3; n++)
                    Check(ground.HasTile(ground.WorldToCell(doorCentre + direction * n)), "Door approach has floor: " + door.name + " step=" + n);
                void AtApproach()
                {
                    body.position = doorCentre - direction * 3 + Vector2.up * 0.079074f;
                    body.linearVelocity = Vector2.zero;
                    Physics2D.SyncTransforms();
                }
                AtApproach();
                Step(100, front ? Key.W : Key.D);
                Check(Vector2.Dot(body.position - doorCentre, direction) < 0, "Closed door blocks actual passage: " + door.name);
                door.TryToggleDoor();
                AtApproach();
                Step(100, front ? Key.W : Key.D);
                Check(Vector2.Dot(body.position - doorCentre, direction) > 1.5f, "Open door allows crossing actual passage: " + door.name + " position=" + body.position);
                door.isOpen = false; door.isLocked = locked; door.ApplyDoorState();
            }
            Debug.Log("[L2Collision] ALL CHECKS PASSED");
        }
        finally { InputSystem.RemoveDevice(keyboard); Physics2D.simulationMode = originalMode; }
    }
}
