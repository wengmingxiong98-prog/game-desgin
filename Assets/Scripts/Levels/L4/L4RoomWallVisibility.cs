using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Fade each room's upper wall independently. Map/Wall stays visible and solid.</summary>
[DisallowMultipleComponent]
public sealed class L4RoomWallVisibility : MonoBehaviour
{
    [SerializeField] private Transform map;
    [SerializeField] private RoomSlotSortingManager roomSorting;
    [SerializeField] private PlayerMovement[] players;
    [Tooltip("Seconds to fully reveal or hide a high wall. Zero switches instantly.")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.25f;

    private sealed class UpperWall
    {
        public RoomSlotSortingManager.RoomBand room;
        public Tilemap tiles;
        public TilemapRenderer renderer;
        public Color originalColor;
        public float progress;
    }

    private readonly List<UpperWall> walls = new();

    private void OnEnable()
    {
        foreach (var room in roomSorting.Rooms)
        {
            var root = map.Find(room.roomName);
            var wall = root != null ? root.Find("Wall") : null;
            if (wall == null || !wall.TryGetComponent(out Tilemap tiles) ||
                !wall.TryGetComponent(out TilemapRenderer renderer)) continue;

            walls.Add(new UpperWall
            {
                room = room, tiles = tiles, renderer = renderer, originalColor = tiles.color
            });
            renderer.forceRenderingOff = true;
        }
    }

    private RoomSlotSortingManager.RoomBand OccupiedRoom()
    {
        foreach (var player in players)
        {
            if (player == null || !player.isActiveAndEnabled) continue;
            var feet = RoomSlotSortingManager.CharacterFootPoint(player.transform);
            return roomSorting.FindRoomAt(feet);
        }
        return null;
    }

    private void LateUpdate()
    {
        var occupied = OccupiedRoom();
        float step = fadeDuration > 0f ? Time.deltaTime / fadeDuration : 1f;
        if (step <= 0f) return;

        foreach (var wall in walls)
        {
            float target = wall.room == occupied ? 1f : 0f;
            if (wall.progress == target) continue;

            // Reverse from the current opacity if the player turns back at the door.
            wall.progress = Mathf.MoveTowards(wall.progress, target, step);
            Color tint = wall.originalColor;
            tint.a *= Mathf.SmoothStep(0f, 1f, wall.progress);
            wall.tiles.color = tint;
            wall.renderer.forceRenderingOff = wall.progress == 0f;
        }
    }

    private void OnDisable()
    {
        foreach (var wall in walls)
        {
            if (wall.tiles != null) wall.tiles.color = wall.originalColor;
            if (wall.renderer != null) wall.renderer.forceRenderingOff = false;
        }
        walls.Clear();
    }
}