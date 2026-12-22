using System.Collections.Generic;
using HouseArrest.HUDUI;
using UnityEngine;

/// <summary>
/// Level 2 data for the shared HUD: each time Mom or Dad catches the player one chance is lost (Game Over when none
/// are left) and the route messages appear as HUD notifications.
/// </summary>
[RequireComponent(typeof(LevelHUDBridge))]
public sealed class L2HUD : MonoBehaviour
{
    private LevelHUDBridge bridge;
    private L2FrontDoorRoute route;
    private string lastAction, lastKey;
    private bool timedOut;

    // Textbooks already collected in this run. The reload after a catch brings their objects back, so hide them again.
    private static readonly HashSet<string> collectedBooks = new HashSet<string>();
    private static string BookKey(CollectibleInteractable book) => book.transform.root.name + "/" + book.name;

    // Safe Box slots saved when the player is caught, put back after the reload.
    private static readonly List<SearchItemType> safeItems = new List<SearchItemType>();

    private static void SaveSafeBox()
    {
        safeItems.Clear();
        foreach (var box in FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int section = box.SafeBoxSection;
            if (section < 0) continue;
            for (int i = 0; i < box.GetSectionCapacity(section); i++) safeItems.Add(box.GetSlot(section, i));
            return;
        }
    }

    private static void RestoreSafeBox()
    {
        if (!safeItems.Exists(item => item != SearchItemType.None)) return;
        var boxes = FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var safe = System.Array.Find(boxes, box => box.SafeBoxSection >= 0);
        if (safe == null) return;
        for (int i = 0; i < safeItems.Count; i++)
            if (safe.TryAddItemAt(safe.SafeBoxSection, i, safeItems[i])) RemoveOriginal(safeItems[i], boxes);
    }

    // The reload also puts every item back in its first place; take one away for each item kept in the Safe Box.
    private static void RemoveOriginal(SearchItemType item, SearchContainer[] boxes)
    {
        foreach (var box in boxes)
        for (int s = 0; s < box.SectionCount; s++)
        {
            if (s == box.SafeBoxSection) continue;
            for (int i = 0; i < box.GetSectionCapacity(s); i++)
                if (box.GetSlot(s, i) == item) { box.TryRemoveAt(s, i, out _); return; }
        }

        L2RoutePoint.Action kind;
        switch (item)
        {
            case SearchItemType.Hanger: kind = L2RoutePoint.Action.Hanger; break;
            case SearchItemType.Screwdriver: kind = L2RoutePoint.Action.Screwdriver; break;
            case SearchItemType.Bedsheet: kind = L2RoutePoint.Action.Bedsheet; break;
            case SearchItemType.Snack: kind = L2RoutePoint.Action.Snack; break;
            default: return;
        }
        foreach (var point in FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None))
            if (point.Kind == kind && point.GetComponent<SearchContainer>() == null) { point.gameObject.SetActive(false); return; }
    }

    private void Start()
    {
        route = FindFirstObjectByType<L2FrontDoorRoute>();
        RestoreSafeBox();
        if (collectedBooks.Count == 0) return;
        foreach (var book in FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (collectedBooks.Contains(BookKey(book))) book.MarkCollected();
    }

    private void LateUpdate()
    {
        var hud = bridge.Hud;
        if (hud == null || hud.interactionPrompt == null) return;
        string action = route != null && route.isActiveAndEnabled && !bridge.IsGameOver &&
            !L2LevelCompletePanel.Completed && !SearchUIState.HasOpenModal ? route.HudAction : null;
        string key = action == null ? null : route.HudKey;
        if (lastAction == action && lastKey == key) return;
        lastAction = action;
        lastKey = key;
        if (string.IsNullOrEmpty(action)) { hud.HideInteractionPrompt(); return; }
        var label = hud.interactionPrompt?.transform.Find("Key_Text")?.GetComponent<UnityEngine.UI.Text>();
        if (label != null) label.text = key;
        hud.ShowInteractionPrompt(action);
    }

    // Escape timer. It keeps running when the level reloads after a catch and restarts on a fresh entry or replay.
    private static float runStart;
    internal static void RestoreTime(float elapsed) => runStart = Time.time - elapsed;
    private static bool keepTimer;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTimer() { keepTimer = false; collectedBooks.Clear(); safeItems.Clear(); }

    /// <summary>Seconds spent on this Level 2 run (pauses while the game is paused).</summary>
    public static float ElapsedSeconds => Time.time - runStart;

    private void Awake()
    {
        bridge = GetComponent<LevelHUDBridge>();
        if (!keepTimer)
        {
            runStart = Time.time;
            CollectibleTracker.ResetAll();
            collectedBooks.Clear();
            safeItems.Clear();
        }
        keepTimer = false;
        bridge.IsTraitAvailable = () => route == null || !route.LockTrickUsed;
        bridge.Countdown = () => Mathf.Max(0f, L2LevelCompletePanel.TimeTargetSeconds -
            (L2LevelCompletePanel.Completed ? L2LevelCompletePanel.EscapeSeconds : ElapsedSeconds));
    }

    private void Update()
    {
        CheckTimeout();
    }

    private void CheckTimeout()
    {
        if (timedOut || L2LevelCompletePanel.Completed || bridge == null || bridge.IsGameOver) return;
        if (SearchUIState.InteractionBlocked) return; // capture/game-over/modal transition in progress
        float limit = L2LevelCompletePanel.TimeTargetSeconds > 0f
            ? L2LevelCompletePanel.TimeTargetSeconds
            : LevelRatingRules.L2SetTimeSeconds;
        if (ElapsedSeconds < limit) return;

        timedOut = true;
        keepTimer = false;
        SearchUIState.InteractionBlocked = true;
        SearchContainerUI.Instance?.Close();
        CraftingUI.Instance?.Close();
        foreach (var player in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
            if (player.isActiveAndEnabled) player.SetMovementLocked(true);

        MissThePartyScreen.OpenLevel2Timeout();
    }

    private void OnEnable() { L2FrontDoorRoute.PlayerWasCaught += OnCaught; }
    private void OnDisable() { L2FrontDoorRoute.PlayerWasCaught -= OnCaught; }

    // Level 2 reloads itself after a catch, so the remaining chances are carried into the reload.
    private void OnCaught()
    {
        if (bridge.LoseChance()) return;
        bridge.KeepChancesForReload();
        keepTimer = true;
        SaveSafeBox();
        collectedBooks.Clear();
        foreach (var book in FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (book.Collected) collectedBooks.Add(BookKey(book));
    }

}
