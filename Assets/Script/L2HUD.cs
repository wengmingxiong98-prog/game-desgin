using UnityEngine;

/// <summary>
/// Level 2 data for the shared HUD: each time Mom or Dad catches the player one chance is lost (Game Over when none
/// are left), a detection flash when a parent starts chasing, and the route messages as HUD notifications.
/// </summary>
[RequireComponent(typeof(LevelHUDBridge))]
public sealed class L2HUD : MonoBehaviour
{
    private LevelHUDBridge bridge;
    private bool chasing;

    private void Awake() { bridge = GetComponent<LevelHUDBridge>(); bridge.Countdown = () => null; }
    private void OnEnable() { L2FrontDoorRoute.PlayerWasCaught += OnCaught; }
    private void OnDisable() { L2FrontDoorRoute.PlayerWasCaught -= OnCaught; }

    // Level 2 reloads itself after a catch, so the remaining chances are carried into the reload.
    private void OnCaught() { if (!bridge.LoseChance()) bridge.KeepChancesForReload(); }

    private void Update()
    {
        bool now = false;
        foreach (var mom in FindObjectsByType<L2MomAI>(FindObjectsSortMode.None))
            if (mom.Current == L2MomAI.State.Chase) now = true;
        foreach (var dad in FindObjectsByType<L2DadAI>(FindObjectsSortMode.None))
            if (dad.Current == L2DadAI.State.Chase) now = true;
        if (now && !chasing) bridge.PlayDetected();
        chasing = now;
    }
}
