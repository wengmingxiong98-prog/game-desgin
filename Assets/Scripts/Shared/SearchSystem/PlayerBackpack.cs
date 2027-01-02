using UnityEngine;
using UnityEngine.InputSystem;

public enum SearchItemType
{
    None,
    Hanger,
    Lockpick,
    Screwdriver,
    Crowbar,
    KeyBlue,
    KeyRed,
    KeyYellow,
    Snack,
    Cake,
    Sausage,
    Sock,
    Textbook,
    Generic,
    Bedsheet,
    BedsheetRope,
    LockpickKit,
    YardKey,
    GarageRemote,
    // L4: append only. Earlier IDs are serialized in L1-L3 prefabs.
    GuardUniform = 19,
    CourierUniform = 20,
    MasterKey = 21,
    WarehouseKey = 22,
    KitchenKey = 23,
    AccessCard = 24,
    DeliveryPass = 25,
    Stone = 26,
    Twig = 27,
    Ring = 28,
    Letter1 = 29,
    // Kcin's names from level_4-map (bush/bin loot). Same items as Stone/Twig, so saves and L4Level agree.
    Pebble = Stone,
    Stick = Twig
}

public static class SearchItemNames
{
    public static string DisplayName(SearchItemType type)
    {
        switch (type)
        {
            case SearchItemType.Hanger: return "Hanger";
            case SearchItemType.Lockpick: return "Lockpick";
            case SearchItemType.Screwdriver: return "Screwdriver";
            case SearchItemType.Crowbar: return "Crowbar";
            case SearchItemType.KeyBlue: return "Blue Key";
            case SearchItemType.KeyRed: return "Red Key";
            case SearchItemType.KeyYellow: return "Yellow Key";
            case SearchItemType.Snack: return "Snack";
            case SearchItemType.Cake: return "Cake";
            case SearchItemType.Sausage: return "Premium Sausage";
            case SearchItemType.Sock: return "Sock";
            case SearchItemType.Textbook: return "Textbook";
            case SearchItemType.Generic: return "Item";
            case SearchItemType.Bedsheet: return "Bedsheet";
            case SearchItemType.BedsheetRope: return "Bedsheet Rope";
            case SearchItemType.YardKey: return "Yard Key";
            case SearchItemType.LockpickKit: return "Lockpick Kit";
            case SearchItemType.GarageRemote: return "Garage Remote";
            case SearchItemType.GuardUniform: return "Guard Uniform";
            case SearchItemType.CourierUniform: return "Courier Uniform";
            case SearchItemType.MasterKey: return "Master Key";
            case SearchItemType.WarehouseKey: return "Warehouse Key";
            case SearchItemType.KitchenKey: return "Kitchen Key";
            case SearchItemType.AccessCard: return "Access Card";
            case SearchItemType.DeliveryPass: return "Delivery Pass";
            case SearchItemType.Stone: return "Pebble";
            case SearchItemType.Twig: return "Stick";
            case SearchItemType.Ring: return "Ring";
            case SearchItemType.Letter1: return "Old Letter";
            default: return "Empty";
        }
    }
}

/// <summary>
/// L1 backpack. Base capacity is 4 slots; Nina's OCD trait expands it to 6 slots.
/// The container UI moves one item per click.
/// </summary>
public sealed class PlayerBackpack : MonoBehaviour
{
    public const int DefaultSlotCount = 4;
    public const int ExpandedSlotCount = 6;
    public static PlayerBackpack Instance { get; private set; }

    [SerializeField] private SearchItemType[] slots = new SearchItemType[DefaultSlotCount];
    [Tooltip("Backpack slot count for Alex / Leo / Mia.")]
    [SerializeField] private int baseSlotCount = DefaultSlotCount;
    [Tooltip("Backpack slot count for Nina (OCD trait: +2).")]
    [SerializeField] private int expandedSlotCount = ExpandedSlotCount;
    [SerializeField] private float messageSeconds = 3f;

    private string message;
    private float messageUntil;

    public int Capacity
    {
        get
        {
            EnsureSlots();
            return slots.Length;
        }
    }
    public int UsedSlots
    {
        get
        {
            EnsureSlots();
            int used = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != SearchItemType.None) used++;
            return used;
        }
    }

    public int HangerCount => CountOf(SearchItemType.Hanger);
    public int LockpickCount => CountOf(SearchItemType.Lockpick);
    public bool HasHanger => HangerCount > 0;
    public bool HasLockpick => LockpickCount > 0;
    public bool IsFull => UsedSlots >= Capacity;

    private void Awake()
    {
        Instance = this;
        EnsureSlots();
    }

    private void Update()
    {
        if (SearchUIState.InteractionBlocked || CraftingUI.IsOpen) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (!keyboard.tabKey.wasPressedThisFrame && !keyboard.bKey.wasPressedThisFrame)
            return;

        var ui = SearchContainerUI.Instance;
        if (ui == null) return;

        if (SearchContainerUI.IsOpen)
        {
            ui.Close();
            return;
        }

        var movement = GetComponent<PlayerMovement>();
        if (movement != null && (movement.IsHiding || movement.MovementLocked))
            return;

        ui.OpenBackpack(movement, this);
    }

    /// <summary>Re-applies Nina's expanded inventory size after character selection changes.</summary>
    public void RefreshCapacity()
    {
        EnsureSlots();
    }

    private int DesiredSlotCount()
    {
        return CharacterRules.IsNina
            ? Mathf.Max(1, expandedSlotCount)
            : Mathf.Max(1, baseSlotCount);
    }

    private void EnsureSlots()
    {
        int desired = DesiredSlotCount();
        if (slots == null || slots.Length != desired)
        {
            var resized = new SearchItemType[desired];
            if (slots != null)
            {
                int copy = Mathf.Min(slots.Length, desired);
                for (int i = 0; i < copy; i++) resized[i] = slots[i];
            }
            slots = resized;
        }
    }

    public SearchItemType GetSlot(int index)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length) return SearchItemType.None;
        return slots[index];
    }

    public bool TryAddItem(SearchItemType type, bool playPickupSound = true)
    {
        if (type == SearchItemType.None) return false;
        EnsureSlots();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == SearchItemType.None)
            {
                slots[i] = type;
                if (playPickupSound) ItemPickupAudio.Play();
                return true;
            }
        }
        return false;
    }

    public bool TryAddItemAt(int index, SearchItemType type)
    {
        if (type == SearchItemType.None) return false;
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] != SearchItemType.None)
            return false;
        slots[index] = type;
        ItemPickupAudio.Play();
        return true;
    }

    public bool TryRemoveAt(int index, out SearchItemType removed)
    {
        removed = SearchItemType.None;
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] == SearchItemType.None)
            return false;
        removed = slots[index];
        slots[index] = SearchItemType.None;
        return true;
    }

    public int CountOf(SearchItemType type)
    {
        EnsureSlots();
        int count = 0;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] == type) count++;
        return count;
    }

    public void AddHanger(int amount = 1)
    {
        int added = 0;
        for (int i = 0; i < amount; i++)
        {
            if (!TryAddItem(SearchItemType.Hanger)) break;
            added++;
        }
        if (added > 0) ShowMessage("Got Hanger ×" + added);
        if (added < amount) ShowMessage("Backpack full. Hangers added: " + added + ".");
    }

    public void AddLockpick(int amount = 1)
    {
        int added = 0;
        for (int i = 0; i < amount; i++)
        {
            if (!TryAddItem(SearchItemType.Lockpick)) break;
            added++;
        }
        if (added > 0) ShowMessage("Got Lockpick ×" + added);
        if (added < amount) ShowMessage("Backpack full. Lockpicks added: " + added + ".");
    }

    public bool ConsumeHanger(int amount = 1)
    {
        return Consume(SearchItemType.Hanger, amount);
    }

    public bool ConsumeLockpick(int amount = 1)
    {
        return Consume(SearchItemType.Lockpick, amount);
    }

    /// <summary>Shared helpers used by the crafting UI and future items/recipes.</summary>
    public bool HasItem(SearchItemType type, int amount = 1)
    {
        return CountOf(type) >= amount;
    }

    public bool ConsumeItem(SearchItemType type, int amount = 1)
    {
        return Consume(type, amount);
    }

    private bool Consume(SearchItemType type, int amount)
    {
        if (amount <= 0) return true;
        if (CountOf(type) < amount) return false;

        int removed = 0;
        EnsureSlots();
        for (int i = 0; i < slots.Length && removed < amount; i++)
        {
            if (slots[i] == type)
            {
                slots[i] = SearchItemType.None;
                removed++;
            }
        }
        return removed == amount;
    }

    public void ShowMessage(string text)
    {
        // Match L2/L3: while the shared HUD is active, feedback appears in its
        // yellow-framed notification panel (same style as L2FrontDoorRoute.Notify).
        if (LevelHUDBridge.IsActive)
        {
            LevelHUDBridge.Instance.Notify(text, messageSeconds);
            return;
        }
        message = text;
        messageUntil = Time.unscaledTime + messageSeconds;
    }

    private void OnGUI()
    {
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }
}
