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
        allWalls.Clear();

        if (mappings == null) return;
        for (int i = 0; i < mappings.Length; i++)
        {
            var mapping = mappings[i];
            if (mapping == null) continue;

            RegisterTilemaps(mapping.wallTilemapsToHide);
            RegisterTilemaps(mapping.decorationTilemapsToHide);
        }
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

        Vector2 point = activePlayer.transform.position;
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
                        if (wall != null)
                            wallsToHide.Add(wall);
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
            Vector2 point = activePlayer.transform.position;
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
