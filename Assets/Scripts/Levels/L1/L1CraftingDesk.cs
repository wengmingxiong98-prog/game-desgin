using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 crafting desk: pressing E near the desk opens the shared CraftingUI.
/// The UI lists all recipes (Hanger -> Lockpick, Bedsheet -> Bedsheet Rope,
/// Hanger + Screwdriver -> Lockpick Kit) and crafting is triggered by clicking
/// the result slot.
/// </summary>
public sealed class L1CraftingDesk : MonoBehaviour
{
    [SerializeField] private PlayerBackpack inventory;
    [SerializeField, Min(0.1f)] private float interactRange = 2.0f;
    [Header("Study Unlock (Q prompt)")]
    [Tooltip("集齐 3 本教科书后，交互提示显示的 Q 提示文字。")]
    [SerializeField] private string studyPromptText = "Q Study";

    private PlayerMovement nearbyPlayer;
    private InteractablePromptEffect promptEffect;

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerBackpack>();
        promptEffect = GetComponent<InteractablePromptEffect>();
    }

    private void Update()
    {
        bool blocked = SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked;
        bool studyUnlocked = IsStudyUnlocked();

        // Q prompt replaces the generic sparkle prompt once the study action is unlocked.
        if (promptEffect != null)
            promptEffect.SetPromptOverride(!blocked && studyUnlocked, studyPromptText);

        if (blocked) return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        if (inventory == null) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // L1 hidden route: Q at the desk starts the study animation.
        if (keyboard.qKey.wasPressedThisFrame && studyUnlocked &&
            !SearchUIState.IsInteractionUsedThisFrame)
        {
            SearchUIState.MarkInteractionUsed();
            RequestStudy();
            return;
        }

        if (keyboard.eKey.wasPressedThisFrame && !SearchUIState.IsInteractionUsedThisFrame)
        {
            SearchUIState.MarkInteractionUsed();
            nearbyPlayer?.PlayInteract();
            OpenCrafting();
        }
    }

    private void OpenCrafting()
    {
        CraftingUI ui = CraftingUI.Instance;
        if (ui != null)
        {
            ui.Open(nearbyPlayer, inventory);
            return;
        }

        // Fallback for older scenes whose UI prefab has no CraftingUI component yet.
        if (!inventory.ConsumeHanger())
        {
            inventory.ShowMessage("Crafting failed: needs 1 Hanger.");
            return;
        }

        inventory.AddLockpick();
        inventory.ShowMessage("Crafted: Lockpick ×1.");
    }

    /// <summary>True when all 3 collectible textbooks have been collected in L1.</summary>
    public bool IsStudyUnlocked()
    {
        return GameTestMode.AllConditionsTrue || L1LevelStats.Collectibles >= L1LevelStats.CollectibleGoal;
    }

    private void RequestStudy()
    {
        L1GoodStudentEnding flow = L1GoodStudentEnding.Instance;
        if (flow == null)
            flow = Object.FindFirstObjectByType<L1GoodStudentEnding>();
        if (flow != null)
            flow.BeginStudy(nearbyPlayer);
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
