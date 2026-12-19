using UnityEngine;

/// <summary>
/// Level 2 data for the shared HUD: each time Mom or Dad catches the player one chance is lost (Game Over when none
/// are left) and the route messages appear as HUD notifications.
/// </summary>
[RequireComponent(typeof(LevelHUDBridge))]
public sealed class L2HUD : MonoBehaviour
{
    private LevelHUDBridge bridge;

    // Escape timer. It keeps running when the level reloads after a catch and restarts on a fresh entry or 重玩.
    private static float runStart;
    private static bool keepTimer;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTimer() { keepTimer = false; }

    /// <summary>Seconds spent on this Level 2 run (pauses while the game is paused).</summary>
    public static float ElapsedSeconds => Time.time - runStart;

    private void Awake()
    {
        bridge = GetComponent<LevelHUDBridge>();
        if (!keepTimer) runStart = Time.time;
        keepTimer = false;
        // Same "Party Countdown" as Level 1: time left for the time star; at 00:00 the star is lost, the run goes on.
        bridge.Countdown = () => Mathf.Max(0f, L2LevelCompletePanel.TimeTargetSeconds -
            (L2LevelCompletePanel.Completed ? L2LevelCompletePanel.EscapeSeconds : ElapsedSeconds));
    }
    private void OnEnable() { L2FrontDoorRoute.PlayerWasCaught += OnCaught; }
    private void OnDisable() { L2FrontDoorRoute.PlayerWasCaught -= OnCaught; }

    // Level 2 reloads itself after a catch, so the remaining chances are carried into the reload.
    private void OnCaught() { if (!bridge.LoseChance()) { bridge.KeepChancesForReload(); keepTimer = true; } }

}
