using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 final step: the bedroom door needs a Lockpick. Without one it stays closed
/// and shows "需要开锁器"; with one it consumes the pick and opens.
/// </summary>
public sealed class L1LockedDoor : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Field(nameof(isOpen), ref isOpen);
        d.Field(nameof(alexFreeLockUsed), ref alexFreeLockUsed);
        if (d.reading) ApplyState();
    }

    [SerializeField] private PlayerBackpack inventory;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Collider2D solidCollider;
    [SerializeField, Min(0.1f)] private float interactRange = 2.2f;
    [SerializeField] private bool startsOpen;
    [SerializeField] private bool completeLevelWhenOpen;

    [SerializeField, Min(0)] private int alexFreeBasicLocks = 1;

    private PlayerMovement nearbyPlayer;
    private bool isOpen;
    private bool alexFreeLockUsed;

    public bool IsOpen => isOpen;
    public bool AlexFreeLockUsed => alexFreeLockUsed;

    /// <summary>HUD interaction-prompt action text, mirroring TryOpen() conditions.</summary>
    public string GetHudAction()
    {
        if (isOpen) return completeLevelWhenOpen ? "Leave bedroom" : "Door is open";
        if (GameTestMode.AllConditionsTrue) return "Open door";
        var bag = inventory != null ? inventory : PlayerBackpack.Instance;
        // Match L2: the prompt shows the action ("撬锁"); missing-tool feedback is a HUD notification.
        if (bag != null && bag.HasLockpick) return "Pick lock";
        if (CharacterRules.HasPranksterTrait && !alexFreeLockUsed && alexFreeBasicLocks > 0)
            return "Use Lock Trick";
        return "Pick lock";
    }

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerBackpack>();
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
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame &&
            !SearchUIState.IsInteractionUsedThisFrame)
        {
            SearchUIState.MarkInteractionUsed();
            nearbyPlayer?.PlayInteract();
            TryOpen();
        }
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

            inventory?.ShowMessage("The door is already open.");
            return;
        }

        if (GameTestMode.AllConditionsTrue)
        {
            OpenDoor("Test mode: door opened.");
            return;
        }

        if (inventory == null || !inventory.HasLockpick)
        {
            if (CharacterRules.HasPranksterTrait && !alexFreeLockUsed && alexFreeBasicLocks > 0)
            {
                alexFreeLockUsed = true;
                OpenDoor("Lock Trick used: basic lock opened for free! (0 left)");
                return;
            }

            inventory?.ShowMessage("Door locked. Craft a Lockpick from a Hanger.");
            return;
        }

        inventory.ConsumeLockpick();
        OpenDoor("Door unlocked! The Lockpick was used up.");
    }

    private void OpenDoor(string message)
    {
        bool opening = !isOpen;
        isOpen = true;
        ApplyState();
        if (opening) DoorOpeningAudio.Play(transform.position);
        inventory?.ShowMessage(message);
    }

    private void ApplyState()
    {
        if (visual != null)
            visual.sprite = isOpen ? openSprite : closedSprite;
        if (solidCollider != null)
            solidCollider.enabled = !isOpen;
    }

    public void SetOpenForTest(bool open)
    {
        isOpen = open;
        ApplyState();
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
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }
}
