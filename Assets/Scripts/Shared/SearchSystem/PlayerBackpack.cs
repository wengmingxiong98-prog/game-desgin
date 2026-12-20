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
    GarageRemote
}

public static class SearchItemNames
{
    public static string DisplayName(SearchItemType type)
    {
        switch (type)
        {
            case SearchItemType.Hanger: return "衣架";
            case SearchItemType.Lockpick: return "简易开锁器";
            case SearchItemType.Screwdriver: return "螺丝刀";
            case SearchItemType.Crowbar: return "撬棍";
            case SearchItemType.KeyBlue: return "蓝色钥匙";
            case SearchItemType.KeyRed: return "红色钥匙";
            case SearchItemType.KeyYellow: return "黄色钥匙";
            case SearchItemType.Snack: return "零食";
            case SearchItemType.Cake: return "蛋糕";
            case SearchItemType.Sausage: return "高级香肠";
            case SearchItemType.Sock: return "袜子";
            case SearchItemType.Textbook: return "教科书";
            case SearchItemType.Generic: return "道具";
            case SearchItemType.Bedsheet: return "床单";
            case SearchItemType.BedsheetRope: return "床单绳索";
            case SearchItemType.YardKey: return "后院钥匙";
            case SearchItemType.LockpickKit: return "强化撬锁套装";
            case SearchItemType.GarageRemote: return "车库遥控器";
            default: return "空";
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

        var movement = GetComponent<AlexMovement>();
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
        if (added > 0) ShowMessage("获得衣架 ×" + added);
        if (added < amount) ShowMessage("背包已满，只放入了 " + added + " 个衣架。");
    }

    public void AddLockpick(int amount = 1)
    {
        int added = 0;
        for (int i = 0; i < amount; i++)
        {
            if (!TryAddItem(SearchItemType.Lockpick)) break;
            added++;
        }
        if (added > 0) ShowMessage("获得简易开锁器 ×" + added);
        if (added < amount) ShowMessage("背包已满，只放入了 " + added + " 个开锁器。");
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
        GUI.depth = 10;
        GameUIFont.Apply(); if (LevelHUDBridge.IsActive || SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
            return;

        if (!string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil)
        {
            var messageStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(18, 18, 10, 10)
            };
            GUI.Box(new Rect((Screen.width - 560f) * 0.5f, Screen.height - 200f, 560f, 44f),
                message, messageStyle);
        }
    }
}
