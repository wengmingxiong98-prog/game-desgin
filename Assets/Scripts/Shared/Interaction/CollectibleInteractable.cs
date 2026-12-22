using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

/// <summary>
/// Collectible attached to a tilemap object. When the active player is within range and
/// presses E, records the collectible in the shared CollectibleTracker and hides this
/// tilemap object. Textbooks and similar collectibles are not placed into the backpack by
/// default (addToBackpack = false); set addToBackpack = true for pickups that should also
/// occupy a backpack slot. Pair it with InteractablePromptEffect for the in-range sparkle.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class CollectibleInteractable : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord record)
    {
        bool collected = Collected;
        record.Field("collected", ref collected);
        if (!record.reading || !collected || Collected) return;
        CollectibleTracker.Add(itemType, amount);
        MarkCollected();
    }

    /// <summary>Hides a collectible that was already counted (level reload after a catch, or a resumed save).</summary>
    internal void MarkCollected()
    {
        Collected = true;
        foreach (var effect in GetComponents<InteractablePromptEffect>())
            if (effect != null) effect.enabled = false;
        gameObject.SetActive(false);
    }

    [SerializeField] private SearchItemType itemType = SearchItemType.Textbook;
    [SerializeField, Min(1)] private int amount = 1;
    [Tooltip("勾选后会把物品放进背包；教科书这类收集品保持关闭，只记录到 CollectibleTracker。")]
    [SerializeField] private bool addToBackpack = false;
    [SerializeField, Min(0.1f)] private float interactRange = 1.8f;
    [SerializeField] private bool useTilemapCenter = true;
    [SerializeField] private Vector3 focusOffset = Vector3.zero;

    public bool Collected { get; private set; }
    public SearchItemType ItemType => itemType;
    public int Amount => amount;
    public bool AddToBackpack => addToBackpack;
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
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;

        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.eKey.wasPressedThisFrame) return;
        if (SearchUIState.IsInteractionUsedThisFrame) return;

        PlayerMovement player = FindActivePlayer();
        if (player == null || player.IsHiding) return;

        Vector3 focus = FocusPosition;
        Vector2 delta = (Vector2)player.transform.position - (Vector2)focus;
        if (delta.sqrMagnitude > interactRange * interactRange) return;
        if (SearchUIState.PickupAllowed?.Invoke(this) == false) return;

        var backpack = player.GetComponent<PlayerBackpack>();
        if (addToBackpack && backpack == null) return;

        // This collectible takes priority over other E interactions on the same frame.
        SearchUIState.MarkInteractionUsed();
        player.PlayInteract();

        string itemName = SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetDisplayName(itemType)
            : SearchItemNames.DisplayName(itemType);

        if (addToBackpack)
        {
            if (backpack.UsedSlots + amount > backpack.Capacity)
            {
                backpack.ShowMessage("Backpack full. Cannot collect " + itemName + ".");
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
                backpack.ShowMessage("Backpack full. Cannot collect " + itemName + ".");
                return;
            }

            CollectibleTracker.Add(itemType, added);
            Collected = true;
            foreach (var effect in GetComponents<InteractablePromptEffect>())
                if (effect != null) effect.enabled = false;

            backpack.ShowMessage("Got " + itemName + " ×" + added);
            gameObject.SetActive(false);
            return;
        }

        // Collectibles such as textbooks are tracked separately and never enter the backpack.
        CollectibleTracker.Add(itemType, amount);
        ItemPickupAudio.Play();
        Collected = true;
        foreach (var effect in GetComponents<InteractablePromptEffect>())
            if (effect != null) effect.enabled = false;

        if (backpack != null)
            backpack.ShowMessage("Got " + itemName + " ×" + amount);
        gameObject.SetActive(false);
    }

    private static PlayerMovement FindActivePlayer()
    {
        var players = Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                return players[i];
        return null;
    }
}
