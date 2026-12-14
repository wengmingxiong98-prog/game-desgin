using UnityEngine;

/// <summary>
/// Minimal L1 inventory + message UI. Replace the OnGUI drawing with the real HUD later.
/// Attach to the active player (Player_Alex in Base).
/// </summary>
public sealed class L1SimpleInventory : MonoBehaviour
{
    public static L1SimpleInventory Instance { get; private set; }

    [SerializeField] private int hangerCount;
    [SerializeField] private int lockpickCount;
    [SerializeField] private float messageSeconds = 3f;

    private string message;
    private float messageUntil;

    public int HangerCount => hangerCount;
    public int LockpickCount => lockpickCount;
    public bool HasHanger => hangerCount > 0;
    public bool HasLockpick => lockpickCount > 0;

    private void Awake()
    {
        Instance = this;
    }

    public void AddHanger(int amount = 1)
    {
        hangerCount += Mathf.Max(0, amount);
        ShowMessage("获得衣架 ×" + amount);
    }

    public void AddLockpick(int amount = 1)
    {
        lockpickCount += Mathf.Max(0, amount);
        ShowMessage("获得简易开锁器 ×" + amount);
    }

    public bool ConsumeHanger(int amount = 1)
    {
        if (hangerCount < amount) return false;
        hangerCount -= amount;
        return true;
    }

    public bool ConsumeLockpick(int amount = 1)
    {
        if (lockpickCount < amount) return false;
        lockpickCount -= amount;
        return true;
    }

    public void ShowMessage(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + messageSeconds;
    }

    private void OnGUI()
    {
        var inventoryStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 12, 8, 8)
        };
        GUI.Box(new Rect(16f, 16f, 330f, 38f),
            $"背包：衣架 ×{hangerCount}    开锁器 ×{lockpickCount}", inventoryStyle);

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
