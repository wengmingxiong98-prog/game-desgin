using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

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
    private bool timeoutRestarting;

    private void Start() => route = FindFirstObjectByType<L2FrontDoorRoute>();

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

    // Escape timer. It keeps running when the level reloads after a catch and restarts on a fresh entry or 重玩.
    private static float runStart;
    internal static void RestoreTime(float elapsed) => runStart = Time.time - elapsed;
    private static bool keepTimer;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTimer() { keepTimer = false; }

    /// <summary>Seconds spent on this Level 2 run (pauses while the game is paused).</summary>
    public static float ElapsedSeconds => Time.time - runStart;

    private void Awake()
    {
        bridge = GetComponent<LevelHUDBridge>();
        if (!keepTimer)
        {
            runStart = Time.time;
            CollectibleTracker.ResetAll();
        }
        keepTimer = false;
        bridge.IsTraitAvailable = () => route == null || !route.LockTrickUsed;
        // Same "Party Countdown" as Level 1: time left before the set time; beyond it the level restarts (see 2.12.2).
        bridge.Countdown = () => Mathf.Max(0f, L2LevelCompletePanel.TimeTargetSeconds -
            (L2LevelCompletePanel.Completed ? L2LevelCompletePanel.EscapeSeconds : ElapsedSeconds));
    }

    private void Update()
    {
        CheckTimeout();
    }

    private void CheckTimeout()
    {
        if (timeoutRestarting || L2LevelCompletePanel.Completed || bridge == null || bridge.IsGameOver) return;
        if (SearchUIState.InteractionBlocked) return; // capture/game-over/modal transition in progress
        float limit = L2LevelCompletePanel.TimeTargetSeconds > 0f
            ? L2LevelCompletePanel.TimeTargetSeconds
            : LevelRatingRules.L2SetTimeSeconds;
        if (ElapsedSeconds <= limit + 0.0001f) return;
        StartCoroutine(RestartAfterTimeout());
    }

    private IEnumerator RestartAfterTimeout()
    {
        timeoutRestarting = true;
        SearchUIState.InteractionBlocked = true;
        if (SearchContainerUI.Instance != null) SearchContainerUI.Instance.Close();
        if (CraftingUI.Instance != null) CraftingUI.Instance.Close();
        bridge?.Notify("Time's up! Restarting L2...", 1.2f);

        var players = FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                players[i].SetMovementLocked(true);

        yield return new WaitForSecondsRealtime(1.2f);
        SearchUIState.InteractionBlocked = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
    private void OnEnable() { L2FrontDoorRoute.PlayerWasCaught += OnCaught; }
    private void OnDisable() { L2FrontDoorRoute.PlayerWasCaught -= OnCaught; }

    // Level 2 reloads itself after a catch, so the remaining chances are carried into the reload.
    private void OnCaught() { if (!bridge.LoseChance()) { bridge.KeepChancesForReload(); keepTimer = true; } }

}
