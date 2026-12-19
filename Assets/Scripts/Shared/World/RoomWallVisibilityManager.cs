using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Hides configured wall Tilemaps while the player is inside a room trigger area, and restores
/// them when the player leaves. Only the wall Tilemap renderer is toggled, so furniture,
/// decorations, interactables and collisions are untouched. Overlapping room zones use union
/// semantics (a wall stays hidden while any active room targets it), avoiding flicker at doors.
/// </summary>
public sealed class RoomWallVisibilityManager : MonoBehaviour
{
    [Serializable]
    public sealed class Mapping
    {
        [Tooltip("Room the player enters (for readability in the Inspector).")]
        public string enteredRoomName = "";

        [Tooltip("Trigger/Box areas covering the entered room. Multiple boxes are allowed for L-shaped rooms.")]
        public Collider2D[] roomZones = new Collider2D[0];

        [Tooltip("Wall Tilemaps to hide while the player is inside roomZones.")]
        public Tilemap[] wallTilemapsToHide = new Tilemap[0];

        [Tooltip("Decorations-Low Tilemaps to hide together with the walls.")]
        public Tilemap[] decorationTilemapsToHide = new Tilemap[0];
    }

    [Header("Room -> Wall Tilemaps")]
    [SerializeField] private Mapping[] mappings = new Mapping[0];
    [Tooltip("Only test room zones that belong to the player's current floor (for stacked-floor scenes such as L2_House, using L2Floors.Current).")]
    [SerializeField] private bool restrictToPlayerFloor = false;

    private sealed class WallState
    {
        public TilemapRenderer renderer;
        public bool initiallyEnabled;
    }

    private readonly Dictionary<Tilemap, WallState> wallStates = new Dictionary<Tilemap, WallState>();
    private readonly Dictionary<Tilemap, List<Tilemap>> decorationsLowByWall = new Dictionary<Tilemap, List<Tilemap>>();
    private readonly List<Tilemap> allWalls = new List<Tilemap>();
    private readonly HashSet<Tilemap> wallsToHide = new HashSet<Tilemap>();
    private bool initialized;
    private AlexMovement player;

    private void Awake()
    {
        Initialize();
    }

    private void OnValidate()
    {
        initialized = false;
        wallStates.Clear();
        decorationsLowByWall.Clear();
        allWalls.Clear();
    }

    private void OnDisable()
    {
        RestoreAllWalls();
    }

    private void OnDestroy()
    {
        RestoreAllWalls();
    }

    private void Initialize()
    {
        initialized = true;
        wallStates.Clear();
        decorationsLowByWall.Clear();
        allWalls.Clear();

        if (mappings == null) return;
        for (int i = 0; i < mappings.Length; i++)
        {
            var mapping = mappings[i];
            if (mapping == null) continue;

            RegisterTilemaps(mapping.wallTilemapsToHide);
            RegisterDecorationsLowForWalls(mapping.wallTilemapsToHide);
            RegisterTilemaps(mapping.decorationTilemapsToHide);
        }
    }

    private void RegisterDecorationsLowForWalls(Tilemap[] wallTilemaps)
    {
        if (wallTilemaps == null) return;
        for (int i = 0; i < wallTilemaps.Length; i++)
        {
            Tilemap wall = wallTilemaps[i];
            if (wall == null) continue;
            Transform folder = wall.transform.parent;
            if (folder == null) continue;
            List<Tilemap> list = null;
            for (int c = 0; c < folder.childCount; c++)
            {
                Transform child = folder.GetChild(c);
                if (child == null || !IsDecorationsLowFolderName(child.name)) continue;
                var tilemaps = child.GetComponentsInChildren<Tilemap>(true);
                for (int t = 0; t < tilemaps.Length; t++)
                {
                    Tilemap deco = tilemaps[t];
                    if (deco == null) continue;
                    if (list == null) list = new List<Tilemap>();
                    if (!list.Contains(deco)) list.Add(deco);
                    RegisterTilemaps(new[] { deco });
                }
            }
            if (list != null && list.Count > 0)
                decorationsLowByWall[wall] = list;
        }
    }

    private static bool IsDecorationsLowFolderName(string folderName)
    {
        if (string.IsNullOrEmpty(folderName)) return false;
        string n = folderName.ToLowerInvariant();
        return n.Contains("decorations-low") || n.Contains("decorations_low") || n.Contains("decorations low") ||
               n.Contains("decoration-low") || n.Contains("decoration_low") || n.Contains("decoration low") ||
               n.Contains("decorationslow") || n.Contains("decorationlow");
    }

    private void RegisterTilemaps(Tilemap[] tilemaps)
    {
        if (tilemaps == null) return;
        for (int i = 0; i < tilemaps.Length; i++)
        {
            Tilemap tilemap = tilemaps[i];
            if (tilemap == null || wallStates.ContainsKey(tilemap)) continue;

            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            wallStates[tilemap] = new WallState
            {
                renderer = renderer,
                initiallyEnabled = renderer != null && renderer.enabled
            };
            allWalls.Add(tilemap);
        }
    }

    private void Update()
    {
        if (!initialized)
            Initialize();

        AlexMovement activePlayer = ResolvePlayer();
        if (activePlayer == null)
        {
            RestoreAllWalls();
            return;
        }

        Vector2 point = CharacterFootPoint(activePlayer);
        string currentFloor = restrictToPlayerFloor ? L2Floors.Current : "";
        wallsToHide.Clear();

        if (mappings != null)
        {
            for (int i = 0; i < mappings.Length; i++)
            {
                var mapping = mappings[i];
                if (mapping == null) continue;
                if (!IsInsideAnyZone(mapping.roomZones, point, currentFloor)) continue;

                if (mapping.wallTilemapsToHide != null)
                {
                    for (int j = 0; j < mapping.wallTilemapsToHide.Length; j++)
                    {
                        Tilemap wall = mapping.wallTilemapsToHide[j];
                        if (wall == null) continue;
                        wallsToHide.Add(wall);
                        if (decorationsLowByWall.TryGetValue(wall, out List<Tilemap> extraDecorationsLow))
                        {
                            for (int k = 0; k < extraDecorationsLow.Count; k++)
                                if (extraDecorationsLow[k] != null)
                                    wallsToHide.Add(extraDecorationsLow[k]);
                        }
                    }
                }

                if (mapping.decorationTilemapsToHide != null)
                {
                    for (int j = 0; j < mapping.decorationTilemapsToHide.Length; j++)
                    {
                        Tilemap deco = mapping.decorationTilemapsToHide[j];
                        if (deco != null)
                            wallsToHide.Add(deco);
                    }
                }
            }
        }

        for (int i = 0; i < allWalls.Count; i++)
        {
            Tilemap wall = allWalls[i];
            if (wall == null || !wallStates.TryGetValue(wall, out WallState state)) continue;
            SetWallVisible(state, !wallsToHide.Contains(wall));
        }
    }

    private AlexMovement ResolvePlayer()
    {
        if (player != null && player.isActiveAndEnabled)
            return player;

        player = null;
        var players = FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].isActiveAndEnabled)
            {
                player = players[i];
                break;
            }
        }
        return player;
    }

    private static bool IsInsideAnyZone(Collider2D[] zones, Vector2 point, string currentFloor = "")
    {
        if (zones == null) return false;
        for (int i = 0; i < zones.Length; i++)
        {
            Collider2D zone = zones[i];
            if (zone == null || !zone.enabled || !zone.gameObject.activeInHierarchy)
                continue;

            if (!string.IsNullOrEmpty(currentFloor))
            {
                string zoneFloor = L2Floors.FloorOf(zone.transform);
                if (!string.IsNullOrEmpty(zoneFloor) && zoneFloor != currentFloor)
                    continue;
            }

            Bounds b = zone.bounds;
            if (point.x >= b.min.x && point.x <= b.max.x &&
                point.y >= b.min.y && point.y <= b.max.y)
                return true;
        }
        return false;
    }

    private static void SetWallVisible(WallState state, bool visible)
    {
        if (state == null) return;
        if (state.renderer != null)
            state.renderer.enabled = visible && state.initiallyEnabled;
    }

    private static Vector2 CharacterFootPoint(AlexMovement player)
    {
        var collider = player != null ? player.GetComponent<Collider2D>() : null;
        return collider != null
            ? new Vector2(collider.bounds.center.x, collider.bounds.min.y + .04f)
            : (Vector2)player.transform.position;
    }

    private static Vector2 CharacterFootPoint(AlexMovement player)
    {
        var collider = player != null ? player.GetComponent<Collider2D>() : null;
        return collider != null
            ? new Vector2(collider.bounds.center.x, collider.bounds.min.y + .04f)
            : (Vector2)player.transform.position;
    }

    private void RestoreAllWalls()
    {
        for (int i = 0; i < allWalls.Count; i++)
        {
            Tilemap wall = allWalls[i];
            if (wall != null && wallStates.TryGetValue(wall, out WallState state))
                SetWallVisible(state, true);
        }
        wallsToHide.Clear();
    }

    /// <summary>Debug helper: the room name whose zone currently contains the player (or first active).</summary>
    public string ActiveRoomName
    {
        get
        {
            AlexMovement activePlayer = ResolvePlayer();
            if (activePlayer == null || mappings == null) return "";
            Vector2 point = CharacterFootPoint(activePlayer);
            string currentFloor = restrictToPlayerFloor ? L2Floors.Current : "";
            for (int i = 0; i < mappings.Length; i++)
            {
                var mapping = mappings[i];
                if (mapping != null && IsInsideAnyZone(mapping.roomZones, point, currentFloor))
                    return mapping.enteredRoomName;
            }
            return "";
        }
    }
}
