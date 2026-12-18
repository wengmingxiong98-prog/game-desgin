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
    [SerializeField] private string studyPromptText = "Q 学习";

    private AlexMovement nearbyPlayer;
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

        // L1 hidden route: Q at the desk starts the placeholder study action.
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
            inventory.ShowMessage("制作失败：需要 1 个衣架。");
            return;
        }

        inventory.AddLockpick();
        inventory.ShowMessage("制作成功：简易开锁器 ×1。");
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
        if (nearbyPlayer == null || inventory == null) return;

        string text = IsStudyUnlocked()
            ? studyPromptText + "    E  使用制作台"
            : (inventory.HasHanger ? "E  使用制作台" : "E  使用制作台（需要材料）");
        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 320f) * 0.5f, Screen.height - 96f, 320f, 38f), text, style);
    }
}
