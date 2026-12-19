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

    private AlexMovement nearbyPlayer;
    private bool isOpen;
    private bool alexFreeLockUsed;

    public bool IsOpen => isOpen;
    public bool AlexFreeLockUsed => alexFreeLockUsed;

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

            inventory?.ShowMessage("门已经打开了。");
            return;
        }

        if (GameTestMode.AllConditionsTrue)
        {
            OpenDoor("测试模式：无视条件打开了门。");
            return;
        }

        if (inventory == null || !inventory.HasLockpick)
        {
            if (CharacterRules.HasPranksterTrait && !alexFreeLockUsed && alexFreeBasicLocks > 0)
            {
                alexFreeLockUsed = true;
                OpenDoor("淘气：免道具打开了基础锁。");
                return;
            }

            inventory?.ShowMessage("门锁住了，需要开锁器。");
            return;
        }

        inventory.ConsumeLockpick();
        OpenDoor("用开锁器打开了门。");
    }

    private void OpenDoor(string message)
    {
        isOpen = true;
        ApplyState();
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
        GUI.depth = 10;
        GameUIFont.Apply(); if (GetComponent<InteractablePromptEffect>() != null)
            return;
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (nearbyPlayer == null) return;

        string text;
        if (isOpen)
            text = "门已经打开了";
        else if (inventory != null && inventory.HasLockpick)
            text = "E  使用开锁器开门";
        else if (CharacterRules.HasPranksterTrait && !alexFreeLockUsed && alexFreeBasicLocks > 0)
            text = "E  淘气：免道具开锁（1/1）";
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
