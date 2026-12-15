using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 second step: at the desk, consume 1 Hanger and craft 1 Lockpick.
/// </summary>
public sealed class L1CraftingDesk : MonoBehaviour
{
    [SerializeField] private PlayerBackpack inventory;
    [SerializeField, Min(0.1f)] private float interactRange = 2.0f;

    private AlexMovement nearbyPlayer;

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerBackpack>();
    }

    private void Update()
    {
        if (SearchContainerUI.IsOpen || SearchUIState.InteractionBlocked) return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        if (inventory == null) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame &&
            !SearchUIState.IsInteractionUsedThisFrame)
        {
            SearchUIState.MarkInteractionUsed();
            Craft();
        }
    }

    private void Craft()
    {
        if (!inventory.ConsumeHanger())
        {
            inventory.ShowMessage("制作失败：需要 1 个衣架。");
            return;
        }

        inventory.AddLockpick();
        inventory.ShowMessage("制作成功：简易开锁器 ×1。");
    }

    private PlayerBackpack ResolveInventory(AlexMovement player)
    {
        if (player != null)
        {
            var onPlayer = player.GetComponent<PlayerBackpack>();
            if (onPlayer != null) return onPlayer;
        }

        if (inventory != null) return inventory;
        return Object.FindFirstObjectByType<PlayerBackpack>();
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
        if (GetComponent<InteractablePromptEffect>() != null)
            return;
        if (SearchContainerUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (nearbyPlayer == null || inventory == null) return;

        string text = inventory.HasHanger ? "E  制作简易开锁器" : "E  制作（需要衣架）";
        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 320f) * 0.5f, Screen.height - 96f, 320f, 38f), text, style);
    }
}
