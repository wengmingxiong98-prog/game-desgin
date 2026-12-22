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

    private void Start()
    {
        route = FindFirstObjectByType<L2FrontDoorRoute>();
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
    private static void ResetTimer() { keepTimer = false; collectedBooks.Clear(); }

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
        foreach (var player in FindObjectsByType<AlexMovement>(FindObjectsSortMode.None))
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
        collectedBooks.Clear();
        foreach (var book in FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (book.Collected) collectedBooks.Add(BookKey(book));
    }

}
