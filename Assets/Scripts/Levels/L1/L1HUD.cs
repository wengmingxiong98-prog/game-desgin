using HouseArrest.HUDUI;
using UnityEngine;

/// <summary>
/// Level 1 data for the shared HUD: objective with the textbook count, the 03:00 time-star target as the
/// countdown, and the shared bottom-centre interaction prompt (blue frame + keycap + action text) matching L2/L3.
/// Level 1 has no way to lose a chance, so the hearts stay full.
/// </summary>
[RequireComponent(typeof(LevelHUDBridge))]
public sealed class L1HUD : MonoBehaviour
{
    private LevelHUDBridge bridge;
    private int shownCollectibles = -1;

    private UnityEngine.UI.Text promptKeyText;
    private string lastAction = "";
    private string lastKey = "";
    private bool promptVisible;
    private InteractablePromptEffect[] promptEffects;
    private Wardrobe[] wardrobes;
    private PlayerMovement player;
    private L1LockedDoor lockedDoor;
    private bool timedOut;
    private InteractablePromptEffect promptTarget;

    private void Awake()
    {
        bridge = GetComponent<LevelHUDBridge>();
        // L1 previously relied on L1StatsHud (fallback only) to start the clock; the shared HUD scene
        // only has L1HUD + LevelHUDBridge, so start the L1 run timer here like L2HUD.Awake does.
        L1LevelStats.BeginLevel();
        bridge.Countdown = () => Mathf.Max(0f, L1LevelStats.TimeTargetSeconds - L1LevelStats.ElapsedSeconds);
        bridge.IsTraitAvailable = () =>
        {
            if (lockedDoor == null) lockedDoor = Object.FindFirstObjectByType<L1LockedDoor>();
            return lockedDoor == null || !lockedDoor.AlexFreeLockUsed;
        };
    }

    private void OnEnable()
    {
        SearchUIState.LevelPromptKey = GetWorldPromptKey;
        SearchUIState.PickupAllowed = IsPromptTarget;
    }

    private void OnDisable()
    {
        if (SearchUIState.LevelPromptKey == GetWorldPromptKey) SearchUIState.LevelPromptKey = null;
        if (SearchUIState.PickupAllowed == IsPromptTarget) SearchUIState.PickupAllowed = null;
    }

    // E must act on what the centre prompt names, e.g. the door and not a textbook lying next to it.
    private bool IsPromptTarget(Component pickup) =>
        promptTarget == null || promptTarget.GetComponentInParent<CollectibleInteractable>() == pickup;

    private void Update()
    {
        // Tick every frame (like L2HUD.ElapsedSeconds = Time.time - runStart), even while a modal/Study
        // temporarily blocks interaction; pause already stops Time.time via timeScale = 0.
        L1LevelStats.Tick();

        int n = L1LevelStats.Collectibles;
        if (n != shownCollectibles)
        {
            shownCollectibles = n;
            bridge.SetObjective("Escape the bedroom. Textbooks " + n + "/" + L1LevelStats.CollectibleGoal);
        }
        CheckTimeout();
    }

    private void CheckTimeout()
    {
        if (timedOut || L1LevelCompletePanel.Completed || bridge == null || bridge.IsGameOver) return;
        if (SearchUIState.InteractionBlocked) return; // Study, ending or transition in progress
        // Align with L2HUD.CheckTimeout: timeout triggers when elapsed reaches the set time (not only after it).
        if (L1LevelStats.ElapsedSeconds < L1LevelStats.TimeTargetSeconds) return;
        timedOut = true;
        SearchUIState.InteractionBlocked = true;
        if (SearchContainerUI.Instance != null) SearchContainerUI.Instance.Close();
        if (CraftingUI.Instance != null) CraftingUI.Instance.Close();
        foreach (var p in Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
            if (p.isActiveAndEnabled) p.SetMovementLocked(true);

        MissThePartyScreen.OpenLevel1Timeout();
    }

    private void LateUpdate()
    {
        var hud = bridge != null ? bridge.Hud : null;
        if (hud == null || hud.interactionPrompt == null) return;
        if (promptKeyText == null)
            promptKeyText = hud.interactionPrompt.transform.Find("Key_Text")?.GetComponent<UnityEngine.UI.Text>();

        string action = null;
        string key = "E";
        promptTarget = null;
        if (!SearchUIState.HasOpenModal && !SearchUIState.InteractionBlocked && !L1LevelCompletePanel.Completed &&
            TryGetPlayer(out var movement))
        {
            if (movement.IsHiding)
            {
                foreach (var w in GetWardrobes())
                    if (w != null && w.isActiveAndEnabled && w.IsOccupied) { action = "Leave wardrobe"; key = "F"; break; }
            }
            else
            {
                ResolvePrompt(movement, out action, out key);
            }
        }

        if (action == lastAction && key == lastKey && promptVisible == (action != null)) return;
        lastAction = action;
        lastKey = key;
        promptVisible = action != null;
        if (string.IsNullOrEmpty(action))
        {
            hud.HideInteractionPrompt();
            return;
        }
        if (promptKeyText != null) promptKeyText.text = key;
        hud.ShowInteractionPrompt(action);
    }

    private bool TryGetPlayer(out PlayerMovement movement)
    {
        if (player == null) player = Object.FindFirstObjectByType<PlayerMovement>();
        movement = player;
        return movement != null && movement.isActiveAndEnabled;
    }

    /// <summary>
    /// L3-style world prompt: replace the old full label with only the key hint near the sparkle;
    /// the action text is shown in the shared blue centre HUD prompt instead.
    /// </summary>
    private string GetWorldPromptKey(InteractablePromptEffect effect)
    {
        if (effect == null || L1LevelCompletePanel.Completed) return null;
        if (SearchUIState.InteractionBlocked || SearchUIState.HasOpenModal) return null;
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen) return null;
        if (!TryGetPlayer(out var movement)) return null;

        var sc = effect.GetComponentInParent<SearchContainer>();
        var w = effect.GetComponentInParent<Wardrobe>();
        if (movement.IsHiding)
            return w != null && w.isActiveAndEnabled && w.IsOccupied ? "F" : null;

        Vector2 delta = (Vector2)movement.transform.position - (Vector2)effect.WorldRangePosition;
        if (delta.sqrMagnitude > effect.DetectRange * effect.DetectRange) return null;

        if (sc != null && sc.isActiveAndEnabled)
            return w != null && w.isActiveAndEnabled ? "E / F" : "E";
        if (w != null && w.isActiveAndEnabled) return "F";
        var desk = effect.GetComponentInParent<L1CraftingDesk>();
        if (desk != null && desk.isActiveAndEnabled) return "E";
        var door = effect.GetComponentInParent<L1LockedDoor>();
        if (door != null && door.isActiveAndEnabled) return "E";
        var col = effect.GetComponentInParent<CollectibleInteractable>();
        if (col != null && col.isActiveAndEnabled && !col.Collected) return "E";
        return "E";
    }

    private void ResolvePrompt(PlayerMovement movement, out string action, out string key)
    {
        action = null;
        key = "E";
        if (promptEffects == null)
            promptEffects = Object.FindObjectsByType<InteractablePromptEffect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        InteractablePromptEffect best = null;
        float bestSq = float.MaxValue;
        Vector2 p = movement.transform.position;
        for (int i = 0; i < promptEffects.Length; i++)
        {
            var fx = promptEffects[i];
            if (fx == null || !fx.isActiveAndEnabled || !fx.IsPlayerInRange) continue;
            float d = ((Vector2)fx.WorldRangePosition - p).sqrMagnitude;
            if (d < bestSq) { bestSq = d; best = fx; }
        }
        promptTarget = best;
        if (best == null) return;

        var sc = best.GetComponentInParent<SearchContainer>();
        var w = best.GetComponentInParent<Wardrobe>();
        var desk = best.GetComponentInParent<L1CraftingDesk>();
        var door = best.GetComponentInParent<L1LockedDoor>();
        var col = best.GetComponentInParent<CollectibleInteractable>();

        if (sc != null && sc.isActiveAndEnabled)
        {
            action = "Search " + sc.ContainerName;
            if (w != null && w.isActiveAndEnabled)
                action = w.IsOpen ? "Search / F Hide" : "Search / F Open";
            key = "E";
        }
        else if (desk != null && desk.isActiveAndEnabled)
        {
            action = desk.IsStudyUnlocked() ? "Craft / Q Study" : "Craft";
            key = "E";
        }
        else if (door != null && door.isActiveAndEnabled)
        {
            action = door.GetHudAction();
            key = "E";
        }
        else if (col != null && col.isActiveAndEnabled && !col.Collected)
        {
            string itemName = SearchItemDatabase.Instance != null
                ? SearchItemDatabase.Instance.GetDisplayName(col.ItemType)
                : SearchItemNames.DisplayName(col.ItemType);
            action = "Pick up " + itemName;
            key = "E";
        }
        else if (w != null && w.isActiveAndEnabled)
        {
            action = "Hide in wardrobe";
            key = "F";
        }
    }

    private Wardrobe[] GetWardrobes()
    {
        if (wardrobes == null) wardrobes = Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        return wardrobes;
    }
}
