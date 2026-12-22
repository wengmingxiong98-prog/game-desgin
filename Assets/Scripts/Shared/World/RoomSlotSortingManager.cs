using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

public enum RoomSortSlot
{
    Wall = 0,
    FurnitureLow = 1,
    DecorationsLow = 2,
    Player = 3,
    FurnitureHigh = 4,
    DecorationsHigh = 5
}

/// <summary>
/// Room-band depth sorting:
/// lower rooms (smaller world Y) get a higher block than upper rooms, and inside each room:
/// Decorations-High > Furniture-High > Player > Decorations-Low > Furniture-Low > Wall.
/// Tilemaps / plain renderers are configured statically in the scene; this runtime component
/// switches character SortingGroups to the current room's Player slot and keeps prop
/// SortingGroups (wardrobes, pickups, ...) on their room slot despite GroundYSort updates.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class RoomSlotSortingManager : MonoBehaviour
{
    [Serializable]
    public sealed class RoomBand
    {
        public string roomName = "";
        public Collider2D[] zones = new Collider2D[0];
        public int baseOrder = 0;
        public float centerY = 0f;
    }

    private sealed class GroupEntry
    {
        public SortingGroup group;
        public bool isCharacter;
        public bool isLevel2Mom;
        public Transform characterAnchor;
    }

    [Header("Room bands (lower rooms must have higher baseOrder)")]
    [SerializeField] private RoomBand[] rooms = new RoomBand[0];
    [Tooltip("Only match zones on the object's current floor (stacked floors such as L2_House).")]
    [SerializeField] private bool restrictToFloor = false;
    [Tooltip("Non-character SortingGroups under these roots keep their authored order (for example L3's helper-object roots). Characters are still sorted.")]
    [SerializeField] private Transform[] nonCharacterGroupExclusions = new Transform[0];

    [SerializeField] private Transform yardDepthProps;
    [SerializeField] private Transform garageDepthProps;
    private float yardMinY, yardMaxY;
    private int yardRearOrder, yardFrontOrder;

    [Header("Slot offsets inside one room band")]
    [SerializeField] private int wallOffset = 0;
    [SerializeField] private int furnitureLowOffset = 10;
    [SerializeField] private int decorationsLowOffset = 20;
    [SerializeField] private int playerOffset = 30;
    [SerializeField] private int furnitureHighOffset = 40;
    [SerializeField] private int decorationsHighOffset = 50;

    private readonly List<GroupEntry> groupEntries = new List<GroupEntry>();
    private bool initialized;

    public RoomBand[] Rooms => rooms;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        groupEntries.Clear();

        var groups = FindObjectsByType<SortingGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            if (group == null) continue;
            var go = group.gameObject;
            bool character = IsCharacterObject(go);
            if (!character && IsUnderExcludedRoot(go.transform)) continue;
            var entry = new GroupEntry { group = group, isCharacter = character };
            if (character)
            {
                entry.characterAnchor = FindCharacterAnchor(group.transform);
                entry.isLevel2Mom = go.GetComponentInParent<L2MomAI>(true) != null;
            }
            groupEntries.Add(entry);
        }

        ApplyFolderSorting();
        InitializeYardDepth();
        InitializeGarageDepth();
    }

    private bool IsUnderExcludedRoot(Transform t)
    {
        if (nonCharacterGroupExclusions == null || nonCharacterGroupExclusions.Length == 0) return false;
        for (var cur = t; cur != null; cur = cur.parent)
        {
            for (int i = 0; i < nonCharacterGroupExclusions.Length; i++)
                if (nonCharacterGroupExclusions[i] != null && cur == nonCharacterGroupExclusions[i]) return true;
        }
        return false;
    }

    /// <summary>
    /// Gives every plain renderer (TilemapRenderer / SpriteRenderer) that sits inside one of the
    /// room dressing folders the sorting order of that folder's slot, so art dropped into
    /// Furniture-High / Furniture-Low / Decorations-High / Decorations-Low works without a manual
    /// scene bake. Objects inside a SortingGroup are left to the SortingGroup pass in Initialize().
    /// </summary>
    public int ApplyFolderSorting()
    {
        int applied = 0;
        var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var seen = new HashSet<Renderer>();
        for (int i = 0; i < transforms.Length; i++)
        {
            var folder = transforms[i];
            if (folder == null) continue;
            RoomSortSlot slot;
            if (!TryParseFolderSlot(folder.name, out slot)) continue;

            Transform roomNode = FindRoomNode(folder);
            RoomBand namedRoom = null;
            if (roomNode != null && rooms != null)
            {
                for (int r = 0; r < rooms.Length; r++)
                {
                    if (rooms[r] != null && rooms[r].roomName == roomNode.name) { namedRoom = rooms[r]; break; }
                }
            }

            ApplyFolderRenderers(folder.GetComponents<Renderer>(), folder, slot, namedRoom, seen, ref applied);
            ApplyFolderRenderers(folder.GetComponentsInChildren<Renderer>(true), folder, slot, namedRoom, seen, ref applied);
        }
        return applied;
    }

    private void ApplyFolderRenderers(Renderer[] renderers, Transform folder, RoomSortSlot slot, RoomBand namedRoom, HashSet<Renderer> seen, ref int applied)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null || !seen.Add(r)) continue;
            // SortingGroups are handled by the per-frame group pass; skip their child renderers.
            if (r.GetComponentInParent<SortingGroup>(true) != null) continue;

            RoomBand band = namedRoom;
            if (band == null)
            {
                string floor = L2Floors.FloorOf(r.transform);
                band = FindRoomAt(r.bounds.center, floor, true, true);
            }
            if (band == null) continue;

            int expected = SlotOrder(band, slot);
            if (r is TilemapRenderer tmr)
            {
                if (tmr.sortingLayerName != "Characters" || tmr.sortingOrder != expected)
                {
                    tmr.sortingLayerName = "Characters";
                    tmr.sortingOrder = expected;
                    applied++;
                }
            }
            else if (r is SpriteRenderer sr)
            {
                if (sr.sortingLayerName != "Characters" || sr.sortingOrder != expected)
                {
                    sr.sortingLayerName = "Characters";
                    sr.sortingOrder = expected;
                    applied++;
                }
            }
        }
    }

    private static Transform FindRoomNode(Transform folder)
    {
        Transform cur = folder;
        while (cur.parent != null && cur.parent.parent != null) cur = cur.parent;
        return cur.parent != null ? cur : null;
    }

    public static bool TryParseFolderSlot(string rawName, out RoomSortSlot slot)
    {
        slot = RoomSortSlot.FurnitureHigh;
        if (string.IsNullOrEmpty(rawName)) return false;
        string n = rawName.ToLowerInvariant();
        if (n.Contains("decorations-high") || n.Contains("decorations_high") || n.Contains("decorations high")) { slot = RoomSortSlot.DecorationsHigh; return true; }
        if (n.Contains("decorations-low") || n.Contains("decorations_low") || n.Contains("decorations low")) { slot = RoomSortSlot.DecorationsLow; return true; }
        if (n.Contains("furniture-high") || n.Contains("furniture_high") || n.Contains("furniture high")
            || n.Contains("furnitures-high") || n.Contains("furnitures_high") || n.Contains("furnitures high")) { slot = RoomSortSlot.FurnitureHigh; return true; }
        if (n.Contains("furniture-low") || n.Contains("furniture_low") || n.Contains("furniture low")
            || n.Contains("furnitures-low") || n.Contains("furnitures_low") || n.Contains("furnitures low")) { slot = RoomSortSlot.FurnitureLow; return true; }
        return false;
    }

    private void LateUpdate()
    {
        if (!initialized) Initialize();

        for (int i = 0; i < groupEntries.Count; i++)
        {
            var entry = groupEntries[i];
            if (entry == null || entry.group == null) continue;

            if (entry.isCharacter)
            {
                // Use the character's root (player root / NPC root), not a child SortingGroup offset,
                // so NPCs switch room bands at the same boundaries as the player.
                Transform anchor = entry.characterAnchor != null ? entry.characterAnchor : entry.group.transform;
                Vector2 feet = CharacterFootPoint(anchor);
                var room = FindRoomFor(anchor, feet);
                if (room == null) continue; // outside room zones: let GroundYSort handle the fallback order
                entry.group.sortingLayerName = "Characters";
                // The cooking anchor overlaps the high kitchen furniture.
                entry.group.sortingOrder = entry.isLevel2Mom && room.roomName == "Kitchen"
                    ? SlotOrder(room, RoomSortSlot.DecorationsHigh) + 1
                    : yardDepthProps != null && IsYardBand(room)
                        ? YardDepthOrder(feet.y)
                        : garageDepthProps != null && room.roomName == "Garage"
                            ? GarageDepthOrder(room, feet.y)
                            : SlotOrder(room, RoomSortSlot.Player);
            }
            else
            {
                // Resolved every frame so stacked-floor scenes whose floor controller disables the
                // other floor's zone colliders (L3) classify props on the active floor only.
                Vector2 roomPoint = entry.group.transform.position;
                var wardrobe = entry.group.GetComponent<Wardrobe>();
                if (wardrobe != null) roomPoint = wardrobe.InteractionPosition;
                var room = FindRoomFor(entry.group.transform, roomPoint);
                if (room == null) continue;
                RoomSortSlot slot = ClassifyObjectSlot(entry.group.gameObject, room, roomPoint.y);
                entry.group.sortingLayerName = "Characters";
                entry.group.sortingOrder = SlotOrder(room, slot);
            }
        }
    }

    private float garageCenterY;

    private void InitializeGarageDepth()
    {
        if (garageDepthProps == null) return;
        var room = Array.Find(rooms, band => band != null && band.roomName == "Garage");
        if (room == null || room.zones.Length == 0 || room.zones[0] is not BoxCollider2D zone)
        {
            garageDepthProps = null;
            return;
        }
        garageCenterY = zone.transform.TransformPoint(zone.offset).y;

        foreach (var renderer in garageDepthProps.GetComponentsInChildren<Renderer>(true))
        {
            var prop = renderer.transform;
            while (prop.parent != garageDepthProps) prop = prop.parent;
            var footprint = prop.GetComponentInChildren<BoxCollider2D>(true);
            float footY = footprint != null ? footprint.transform.TransformPoint(footprint.offset).y : prop.position.y;
            renderer.sortingLayerName = "Characters";
            renderer.sortingOrder = GarageDepthOrder(room, footY);
        }
    }

    private int GarageDepthOrder(RoomBand room, float footY)
    {
        // Keep the furniture inside the garage's sorting band while preserving foot-depth order.
        float depth = Mathf.Clamp((garageCenterY - footY) * 4f, -24f, 24f);
        return SlotOrder(room, RoomSortSlot.Player) + Mathf.RoundToInt(depth);
    }

    private static bool IsYardBand(RoomBand room) =>
        room.roomName.StartsWith("Backyard_", StringComparison.Ordinal);

    private void InitializeYardDepth()
    {
        if (yardDepthProps == null) return;
        yardMinY = float.PositiveInfinity;
        yardMaxY = float.NegativeInfinity;
        yardRearOrder = int.MaxValue;
        yardFrontOrder = int.MinValue;
        foreach (var room in rooms)
        {
            if (room == null || !IsYardBand(room)) continue;
            foreach (var zone in room.zones)
            {
                if (zone is not BoxCollider2D box) continue;
                var low = box.transform.TransformPoint(box.offset - box.size * 0.5f);
                var high = box.transform.TransformPoint(box.offset + box.size * 0.5f);
                yardMinY = Mathf.Min(yardMinY, low.y, high.y);
                yardMaxY = Mathf.Max(yardMaxY, low.y, high.y);
                yardRearOrder = Mathf.Min(yardRearOrder, SlotOrder(room, RoomSortSlot.Player));
                yardFrontOrder = Mathf.Max(yardFrontOrder, SlotOrder(room, RoomSortSlot.Player));
            }
        }
        var renderers = yardDepthProps.GetComponentsInChildren<TilemapRenderer>(true);
        if (yardMinY >= yardMaxY)
        {
            ApplyYardPropDepthWithinBands(renderers);
            yardDepthProps = null;
            return;
        }

        foreach (var renderer in renderers)
        {
            renderer.sortingLayerName = "Characters";
            renderer.sortingOrder = YardDepthOrder(renderer.transform.position.y);
        }
    }

    private void ApplyYardPropDepthWithinBands(TilemapRenderer[] renderers)
    {
        // Scenes without yard zone colliders still have authored room bands.
        // Sort props within their band without crossing the wall or player slots.
        var ranges = new Dictionary<int, Vector2>();
        foreach (var renderer in renderers)
        {
            float footY = renderer.transform.parent.position.y;
            int order = renderer.sortingOrder;
            ranges[order] = ranges.TryGetValue(order, out var range)
                ? new Vector2(Mathf.Min(range.x, footY), Mathf.Max(range.y, footY))
                : new Vector2(footY, footY);
        }

        foreach (var renderer in renderers)
        {
            Vector2 range = ranges[renderer.sortingOrder];
            if (Mathf.Approximately(range.x, range.y)) continue;
            float depth = Mathf.InverseLerp(range.y, range.x, renderer.transform.parent.position.y);
            renderer.sortingOrder += Mathf.RoundToInt(Mathf.Lerp(-8f, 8f, depth));
        }
    }

    private int YardDepthOrder(float footY)
    {
        float depth = Mathf.InverseLerp(yardMaxY, yardMinY, footY);
        return Mathf.RoundToInt(Mathf.Lerp(yardRearOrder, yardFrontOrder, depth));
    }

    public int SlotOrder(RoomBand room, RoomSortSlot slot)
    {
        if (room == null) return 0;
        int offset;
        switch (slot)
        {
            case RoomSortSlot.Wall: offset = wallOffset; break;
            case RoomSortSlot.FurnitureLow: offset = furnitureLowOffset; break;
            case RoomSortSlot.DecorationsLow: offset = decorationsLowOffset; break;
            case RoomSortSlot.Player: offset = playerOffset; break;
            case RoomSortSlot.FurnitureHigh: offset = furnitureHighOffset; break;
            case RoomSortSlot.DecorationsHigh: offset = decorationsHighOffset; break;
            default: offset = 0; break;
        }
        return room.baseOrder + offset;
    }

    public RoomBand FindRoomFor(Transform t, Vector2 point)
    {
        string floor = GetFloorFor(t);
        return FindRoomAt(point, floor);
    }

    public RoomBand FindRoomAt(Vector2 point, string floor = null, bool includeInactive = false, bool alwaysFilterFloor = false)
    {
        if (rooms == null) return null;
        RoomBand best = null;
        float bestArea = float.MaxValue;
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            if (room == null || room.zones == null) continue;
            for (int j = 0; j < room.zones.Length; j++)
            {
                var zone = room.zones[j];
                if (zone == null || !zone.enabled) continue;
                if (!includeInactive && !zone.gameObject.activeInHierarchy) continue;
                if ((restrictToFloor || alwaysFilterFloor) && !string.IsNullOrEmpty(floor))
                {
                    string zf = L2Floors.FloorOf(zone.transform);
                    if (!string.IsNullOrEmpty(zf) && zf != floor) continue;
                }
                Bounds b = zone.bounds;
                if (point.x < b.min.x || point.x > b.max.x || point.y < b.min.y || point.y > b.max.y) continue;
                float area = b.size.x * b.size.y;
                if (area < bestArea)
                {
                    bestArea = area;
                    best = room;
                }
            }
        }
        return best;
    }

    private string GetFloorFor(Transform t)
    {
        if (!restrictToFloor) return "";
        string f = L2Floors.FloorOf(t);
        if (!string.IsNullOrEmpty(f)) return f;
        return L2Floors.Current;
    }

    internal static Vector2 CharacterFootPoint(Transform anchor)
    {
        // Use the movement body, never a hearing, pickup or interaction trigger.
        var body = anchor.GetComponent<CapsuleCollider2D>();
        if (body != null && body.isActiveAndEnabled && !body.isTrigger &&
            (body.attachedRigidbody == null || body.attachedRigidbody.simulated))
        {
            var bounds = body.bounds;
            return new Vector2(bounds.center.x, bounds.min.y + .04f);
        }
        var ground = anchor.Find("GroundPoint");
        if (ground == null) ground = anchor.Find("visual/GroundPoint");
        return ground != null ? (Vector2)ground.position : (Vector2)anchor.position;
    }

    private static Transform FindCharacterAnchor(Transform t)
    {
        for (var cur = t; cur != null; cur = cur.parent)
        {
            if (cur.GetComponent<PlayerMovement>() != null) return cur;
            var mbsHere = cur.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbsHere.Length; i++)
            {
                var mb = mbsHere[i];
                if (mb == null) continue;
                string n = mb.GetType().Name;
                if (n == "PlayerMovement" || n.EndsWith("AI") || n.StartsWith("L3_PlayerAgent")
                    || n == "L3_PickpocketWindowScheduler" || n == "L3_AliceBribeInteractable" || n == "L3_DogeBribeInteractable") return cur;
            }
        }
        return t;
    }

    public static bool IsCharacterObject(GameObject go)
    {
        if (go == null) return false;
        if (go.GetComponent<PlayerMovement>() != null) return true;
        // L2 NPCs carry their AI on the root object while their SortingGroup sits on a child model.
        if (go.GetComponentInParent<L2MomAI>(true) != null || go.GetComponentInParent<L2DadAI>(true) != null ||
            go.GetComponentInParent<L2DogeAI>(true) != null) return true;
        var mbs = go.GetComponents<MonoBehaviour>();
        for (int i = 0; i < mbs.Length; i++)
        {
            var mb = mbs[i];
            if (mb == null) continue;
            string n = mb.GetType().Name;
            if (n == "PlayerMovement" || n.EndsWith("AI") || n.StartsWith("L3_PlayerAgent")
                || n == "L3_PickpocketWindowScheduler" || n == "L3_AliceBribeInteractable" || n == "L3_DogeBribeInteractable")
                return true;
        }
        string lower = go.name.ToLowerInvariant();
        return lower.StartsWith("npc_") || lower.Contains("player");
    }

    /// <summary>
    /// Returns the folder slot when the object sits under one of the four room dressing folders
    /// (Furniture-High / Furniture-Low / Decorations-High / Decorations-Low, including the
    /// plural "Furnitures-*" spelling). Objects outside those folders return null.
    /// </summary>
    public static RoomSortSlot? FolderSlotInHierarchy(Transform t)
    {
        for (var current = t; current != null; current = current.parent)
        {
            RoomSortSlot slot;
            if (TryParseFolderSlot(current.name, out slot)) return slot;
        }
        return null;
    }

    public static RoomSortSlot ClassifyTilemapSlot(Tilemap tm)
    {
        if (tm == null) return RoomSortSlot.FurnitureHigh;
        var folderSlot = FolderSlotInHierarchy(tm.transform);
        if (folderSlot.HasValue) return folderSlot.Value;
        string n = tm.name.ToLowerInvariant();
        if (n == "wall" || n.StartsWith("wall_strip")) return RoomSortSlot.Wall;
        if (n.Contains("decorations-high") || n.Contains("decorations_high") || n.Contains("decorations high")) return RoomSortSlot.DecorationsHigh;
        if (n.Contains("furniture-high") || n.Contains("furniture_high") || n.Contains("furniture high") || n.Contains("furnitures-high") || n.Contains("furnitures_high")) return RoomSortSlot.FurnitureHigh;
        if (n.Contains("decorations-low") || n.Contains("decorations_low") || n.Contains("decorations low")) return RoomSortSlot.DecorationsLow;
        if (n.Contains("furniture-low") || n.Contains("furniture_low") || n.Contains("furniture low") || n.Contains("furnitures-low") || n.Contains("furnitures_low")) return RoomSortSlot.FurnitureLow;
        // L2 room dressing tilemaps have no folder slot yet: put them all in Furniture-High for now.
        return RoomSortSlot.FurnitureHigh;
    }

    public static RoomSortSlot ClassifyObjectSlot(GameObject owner, RoomBand room, float pointY)
    {
        if (owner == null) return RoomSortSlot.FurnitureLow;
        // Hiding wardrobes always use the FurnitureLow slot, even when placed under a Furniture-High folder.
        if (IsWardrobeObject(owner)) return RoomSortSlot.FurnitureLow;
        var folderSlot = FolderSlotInHierarchy(owner.transform);
        if (folderSlot.HasValue) return folderSlot.Value;
        var names = new List<string>();
        for (var t = owner.transform; t != null; t = t.parent)
            names.Add(t.name.ToLowerInvariant());

        bool pickup = false, wardrobe = false, bed = false, desk = false, door = false, decoration = false;
        for (int i = 0; i < names.Count; i++)
        {
            string n = names[i];
            if (n.StartsWith("item_") || n.StartsWith("pickup_") || n.Contains("pickup") || n.Contains("collectible") || n.Contains("snack"))
                pickup = true;
            if (n.Contains("wardrobe") || n.Contains("衣柜") || n.StartsWith("hidingspot") || n.Contains("hiding spot") || n.Contains("closet"))
                wardrobe = true;
            if ((n.Contains("bed") || n.Contains("床")) && !n.Contains("bedroom") && !n.Contains("bedside") && !n.Contains("床单"))
                bed = true;
            if (n.Contains("desk") || n.Contains("书桌")) desk = true;
            if (n.Contains("door") || n.Contains("门")) door = true;
            if (n.Contains("decor") || n.Contains("painting") || n.Contains("rug") || n.Contains("clock") || n.Contains("lamp") || n.Contains("vase") || n.Contains("flower") || n.Contains("frame") || n.Contains("sconce") || n.Contains("plant"))
                decoration = true;
        }

        if (pickup) return RoomSortSlot.DecorationsLow;
        if (wardrobe) return RoomSortSlot.FurnitureLow;
        if (bed) return RoomSortSlot.FurnitureHigh;
        if (desk) return RoomSortSlot.FurnitureLow;
        if (door) return RoomSortSlot.Wall;

        bool high = room == null || pointY <= room.centerY;
        if (decoration)
            return high ? RoomSortSlot.DecorationsHigh : RoomSortSlot.DecorationsLow;
        return high ? RoomSortSlot.FurnitureHigh : RoomSortSlot.FurnitureLow;
    }

    private static bool IsWardrobeObject(GameObject owner)
    {
        if (owner == null) return false;
        if (owner.GetComponent<Wardrobe>() != null) return true;
        string n = owner.name.ToLowerInvariant();
        return n.Contains("wardrobe") || n.Contains("衣柜") || n.StartsWith("hidingspot") || n.Contains("hiding spot") || n.Contains("closet");
    }
}
