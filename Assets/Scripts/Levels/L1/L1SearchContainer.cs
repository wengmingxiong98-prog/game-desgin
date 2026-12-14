using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A searchable 4-slot container (the L1 wardrobe). Press E near its InteractPoint
/// to open the two-panel loot UI. The container starts with 4 hangers.
/// </summary>
public sealed class L1SearchContainer : MonoBehaviour
{
    public const int SlotCount = 4;

    [SerializeField] private string containerName = "衣柜";
    [SerializeField] private L1ItemType[] slots = new L1ItemType[SlotCount];
    [SerializeField] private bool initializeWithHangers = true;
    [SerializeField] private Transform interactPoint;
    [SerializeField, Min(0.1f)] private float interactRange = 2.2f;

    private AlexMovement nearbyPlayer;
    private L1SimpleInventory nearbyInventory;
    private bool initialized;

    public string ContainerName => containerName;
    public int Capacity => SlotCount;
    public bool IsFull => UsedSlots >= SlotCount;
    public int UsedSlots
    {
        get
        {
            EnsureSlots();
            int used = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != L1ItemType.None) used++;
            return used;
        }
    }

    private void Awake()
    {
        if (interactPoint == null)
            interactPoint = transform.Find("InteractPoint");
        EnsureSlots();
        InitializeContents();
    }

    private void EnsureSlots()
    {
        if (slots == null || slots.Length != SlotCount)
        {
            var resized = new L1ItemType[SlotCount];
            if (slots != null)
            {
                int copy = Mathf.Min(slots.Length, SlotCount);
                for (int i = 0; i < copy; i++) resized[i] = slots[i];
            }
            slots = resized;
        }
    }

    private void InitializeContents()
    {
        if (initialized || !initializeWithHangers) return;
        initialized = true;

        bool any = false;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != L1ItemType.None) { any = true; break; }

        if (!any)
            for (int i = 0; i < slots.Length; i++)
                slots[i] = L1ItemType.Hanger;
    }

    public L1ItemType GetSlot(int index)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length) return L1ItemType.None;
        return slots[index];
    }

    public bool TryAddItem(L1ItemType type)
    {
        if (type == L1ItemType.None) return false;
        EnsureSlots();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == L1ItemType.None)
            {
                slots[i] = type;
                return true;
            }
        }
        return false;
    }

    public bool TryAddItemAt(int index, L1ItemType type)
    {
        if (type == L1ItemType.None) return false;
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] != L1ItemType.None)
            return false;
        slots[index] = type;
        return true;
    }

    public bool TryRemoveAt(int index, out L1ItemType removed)
    {
        removed = L1ItemType.None;
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] == L1ItemType.None)
            return false;
        removed = slots[index];
        slots[index] = L1ItemType.None;
        return true;
    }

    private void Update()
    {
        if (L1ContainerUI.IsOpen || L1LevelCompletePanel.Completed)
            return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        nearbyInventory = nearbyPlayer.GetComponent<L1SimpleInventory>();
        if (nearbyInventory == null) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            L1ContainerUI.Instance.Open(nearbyPlayer, nearbyInventory, this);
    }

    private AlexMovement FindNearbyPlayer()
    {
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;
        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;

        for (int i = 0; i < players.Length; i++)
        {
            var player = players[i];
            if (player == null || !player.isActiveAndEnabled || player.IsHiding) continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance <= interactRange * interactRange && distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        return best;
    }

    private void OnGUI()
    {
        if (L1ContainerUI.IsOpen || L1LevelCompletePanel.Completed) return;
        if (nearbyPlayer == null) return;

        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 300f) * 0.5f, Screen.height - 96f, 300f, 38f),
            "E  搜索" + containerName, style);
    }
}
