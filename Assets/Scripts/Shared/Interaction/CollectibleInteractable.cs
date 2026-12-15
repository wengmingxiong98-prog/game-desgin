using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

/// <summary>
/// Collectible attached to a tilemap object. When the active player is within range and
/// presses E, adds the item(s) to the shared PlayerBackpack and hides this tilemap object.
/// Pair it with InteractablePromptEffect for the in-range sparkle hint.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class CollectibleInteractable : MonoBehaviour
{
    [SerializeField] private SearchItemType itemType = SearchItemType.Textbook;
    [SerializeField, Min(1)] private int amount = 1;
    [SerializeField, Min(0.1f)] private float interactRange = 1.8f;
    [SerializeField] private bool useTilemapCenter = true;
    [SerializeField] private Vector3 focusOffset = Vector3.zero;

    public bool Collected { get; private set; }
    public SearchItemType ItemType => itemType;
    public int Amount => amount;
    public float InteractRange => interactRange;

    public Vector3 FocusPosition
    {
        get
        {
            if (useTilemapCenter)
            {
                var tm = GetComponent<Tilemap>();
                if (tm != null)
                    return InteractableFocusUtility.GetTilemapCenterWorld(tm) + focusOffset;
            }
            return transform.position + focusOffset;
        }
    }

    private void Update()
    {
        if (Collected) return;
        if (SearchContainerUI.IsOpen || SearchUIState.InteractionBlocked) return;

        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.eKey.wasPressedThisFrame) return;
        if (SearchUIState.IsInteractionUsedThisFrame) return;

        AlexMovement player = FindActivePlayer();
        if (player == null || player.IsHiding) return;

        Vector3 focus = FocusPosition;
        Vector2 delta = (Vector2)player.transform.position - (Vector2)focus;
        if (delta.sqrMagnitude > interactRange * interactRange) return;

        var backpack = player.GetComponent<PlayerBackpack>();
        if (backpack == null) return;

        // This collectible takes priority over other E interactions on the same frame.
        SearchUIState.MarkInteractionUsed();

        string itemName = SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetDisplayName(itemType)
            : SearchItemNames.DisplayName(itemType);

        if (backpack.UsedSlots + amount > backpack.Capacity)
        {
            backpack.ShowMessage("背包已满，无法收集" + itemName + "。");
            return;
        }

        int added = 0;
        for (int i = 0; i < amount; i++)
        {
            if (backpack.TryAddItem(itemType)) added++;
            else break;
        }

        if (added <= 0)
        {
            backpack.ShowMessage("背包已满，无法收集" + itemName + "。");
            return;
        }

        Collected = true;
        foreach (var effect in GetComponents<InteractablePromptEffect>())
            if (effect != null) effect.enabled = false;

        backpack.ShowMessage("获得 " + itemName + " ×" + added);
        gameObject.SetActive(false);
    }

    private static AlexMovement FindActivePlayer()
    {
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                return players[i];
        return null;
    }
}
