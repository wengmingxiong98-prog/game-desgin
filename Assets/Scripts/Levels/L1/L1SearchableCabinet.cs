using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 first step: search the bedroom cabinet once to get a Hanger.
/// Uses distance-based proximity and the new Input System; OnGUI is temporary.
/// </summary>
public sealed class L1SearchableCabinet : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Field(nameof(searched), ref searched);
    }

    [SerializeField] private PlayerBackpack inventory;
    [SerializeField, Min(0.1f)] private float interactRange = 2.0f;
    [SerializeField] private bool searched;

    private PlayerMovement nearbyPlayer;
    private Transform interactPoint;

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerBackpack>();

        interactPoint = transform.Find("InteractPoint");
    }

    private void Update()
    {
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
        {
            nearbyPlayer = null;
            return;
        }
        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        if (inventory == null) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            Search();
    }

    private void Search()
    {
        nearbyPlayer?.PlayInteract();
        if (searched)
        {
            inventory.ShowMessage("Already searched. Nothing else in here.");
            return;
        }

        searched = true;
        inventory.AddHanger();
        inventory.ShowMessage("Found a Hanger! Added to your backpack.");
    }

    private PlayerBackpack ResolveInventory(PlayerMovement player)
    {
        if (player != null)
        {
            var onPlayer = player.GetComponent<PlayerBackpack>();
            if (onPlayer != null) return onPlayer;
        }

        if (inventory != null) return inventory;
        return Object.FindFirstObjectByType<PlayerBackpack>();
    }

    private PlayerMovement FindNearbyPlayer()
    {
        var players = Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        PlayerMovement best = null;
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
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }
}
