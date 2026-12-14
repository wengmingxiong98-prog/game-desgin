using UnityEngine;

public enum L1ItemType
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
    Generic
}

public static class L1ItemNames
{
    public static string DisplayName(L1ItemType type)
    {
        switch (type)
        {
            case L1ItemType.Hanger: return "衣架";
            case L1ItemType.Lockpick: return "简易开锁器";
            case L1ItemType.Screwdriver: return "螺丝刀";
            case L1ItemType.Crowbar: return "撬棍";
            case L1ItemType.KeyBlue: return "蓝色钥匙";
            case L1ItemType.KeyRed: return "红色钥匙";
            case L1ItemType.KeyYellow: return "黄色钥匙";
            case L1ItemType.Snack: return "零食";
            case L1ItemType.Cake: return "蛋糕";
            case L1ItemType.Sausage: return "高级香肠";
            case L1ItemType.Sock: return "袜子";
            case L1ItemType.Textbook: return "教科书";
            case L1ItemType.Generic: return "道具";
            default: return "空";
        }
    }
}

/// <summary>
/// Four-slot L1 backpack. The container UI moves one item per click.
/// The HUD is intentionally temporary OnGUI; replace it with the real HUD later.
/// </summary>
public sealed class L1SimpleInventory : MonoBehaviour
{
    public const int SlotCount = 4;
    public static L1SimpleInventory Instance { get; private set; }

    [SerializeField] private L1ItemType[] slots = new L1ItemType[SlotCount];
    [SerializeField] private float messageSeconds = 3f;

    private string message;
    private float messageUntil;

    public int Capacity => SlotCount;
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

    public int HangerCount => CountOf(L1ItemType.Hanger);
    public int LockpickCount => CountOf(L1ItemType.Lockpick);
    public bool HasHanger => HangerCount > 0;
    public bool HasLockpick => LockpickCount > 0;
    public bool IsFull => UsedSlots >= SlotCount;

    private void Awake()
    {
        Instance = this;
        EnsureSlots();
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

    public int CountOf(L1ItemType type)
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
            if (!TryAddItem(L1ItemType.Hanger)) break;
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
            if (!TryAddItem(L1ItemType.Lockpick)) break;
            added++;
        }
        if (added > 0) ShowMessage("获得简易开锁器 ×" + added);
        if (added < amount) ShowMessage("背包已满，只放入了 " + added + " 个开锁器。");
    }

    public bool ConsumeHanger(int amount = 1)
    {
        return Consume(L1ItemType.Hanger, amount);
    }

    public bool ConsumeLockpick(int amount = 1)
    {
        return Consume(L1ItemType.Lockpick, amount);
    }

    private bool Consume(L1ItemType type, int amount)
    {
        if (amount <= 0) return true;
        if (CountOf(type) < amount) return false;

        int removed = 0;
        EnsureSlots();
        for (int i = 0; i < slots.Length && removed < amount; i++)
        {
            if (slots[i] == type)
            {
                slots[i] = L1ItemType.None;
                removed++;
            }
        }
        return removed == amount;
    }

    public void ShowMessage(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + messageSeconds;
    }

    private void OnGUI()
    {
        if (L1ContainerUI.IsOpen)
            return;

        var inventoryStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 12, 8, 8)
        };
        GUI.Box(new Rect(16f, 16f, 360f, 38f),
            $"背包 {UsedSlots}/{SlotCount}：衣架 ×{HangerCount}    开锁器 ×{LockpickCount}", inventoryStyle);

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
