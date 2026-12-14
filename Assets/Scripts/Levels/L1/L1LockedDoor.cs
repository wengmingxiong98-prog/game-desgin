using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 final step: the bedroom door needs a Lockpick. Without one it stays closed
/// and shows "需要开锁器"; with one it consumes the pick and opens.
/// </summary>
public sealed class L1LockedDoor : MonoBehaviour
{
    [SerializeField] private L1SimpleInventory inventory;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Collider2D solidCollider;
    [SerializeField, Min(0.1f)] private float interactRange = 2.2f;
    [SerializeField] private bool startsOpen;
    [SerializeField] private bool completeLevelWhenOpen;

    private AlexMovement nearbyPlayer;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<L1SimpleInventory>();
        if (visual == null)
            visual = GetComponent<SpriteRenderer>();
        if (solidCollider == null)
        {
            var colliders = GetComponents<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
                if (!colliders[i].isTrigger)
                {
                    solidCollider = colliders[i];
                    break;
                }
        }

        isOpen = startsOpen;
        ApplyState();
    }

    private void Update()
    {
        if (L1ContainerUI.IsOpen || L1LevelCompletePanel.Completed) return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            TryOpen();
    }

    private void TryOpen()
    {
        if (isOpen)
        {
            if (completeLevelWhenOpen)
            {
                L1LevelCompletePanel.Complete();
                return;
            }

            inventory?.ShowMessage("门已经打开了。");
            return;
        }

        if (inventory == null || !inventory.HasLockpick)
        {
            inventory?.ShowMessage("门锁住了，需要开锁器。");
            return;
        }

        inventory.ConsumeLockpick();
        isOpen = true;
        ApplyState();
        inventory.ShowMessage("用开锁器打开了门。");
    }

    private void ApplyState()
    {
        if (visual != null)
            visual.sprite = isOpen ? openSprite : closedSprite;
        if (solidCollider != null)
            solidCollider.enabled = !isOpen;
    }

    private L1SimpleInventory ResolveInventory(AlexMovement player)
    {
        if (player != null)
        {
            var onPlayer = player.GetComponent<L1SimpleInventory>();
            if (onPlayer != null) return onPlayer;
        }

        if (inventory != null) return inventory;
        return Object.FindFirstObjectByType<L1SimpleInventory>();
    }

    private AlexMovement FindNearbyPlayer()
    {
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;
        Vector2 point = transform.position;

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

        string text;
        if (isOpen)
            text = "门已经打开了";
        else if (inventory != null && inventory.HasLockpick)
            text = "E  使用开锁器开门";
        else
            text = "门锁住了：需要开锁器";

        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 340f) * 0.5f, Screen.height - 96f, 340f, 38f), text, style);
    }
}
