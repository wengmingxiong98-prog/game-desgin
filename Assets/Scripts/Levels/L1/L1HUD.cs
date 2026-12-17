using UnityEngine;

/// <summary>
/// Level 1 data for the shared HUD: objective with the textbook count, and the 03:00 time-star target as the
/// countdown. Level 1 has no way to lose a chance, so the hearts stay full.
/// </summary>
[RequireComponent(typeof(LevelHUDBridge))]
public sealed class L1HUD : MonoBehaviour
{
    private LevelHUDBridge bridge;
    private int shownCollectibles = -1;

    private void Awake()
    {
        bridge = GetComponent<LevelHUDBridge>();
        bridge.Countdown = () => Mathf.Max(0f, L1LevelStats.TimeTargetSeconds - L1LevelStats.ElapsedSeconds);
    }

    private void Update()
    {
        int n = L1LevelStats.Collectibles;
        if (n == shownCollectibles) return;
        shownCollectibles = n;
        bridge.SetObjective("Escape the bedroom. Textbooks " + n + "/" + L1LevelStats.CollectibleGoal);
    }
}
