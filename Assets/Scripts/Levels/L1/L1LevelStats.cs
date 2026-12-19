using UnityEngine;

/// <summary>
/// Placeholder level-scoring data for L1. Shared by the top-left stats HUD and the
/// completion/rating panel. Textbooks are collectibles tracked by CollectibleTracker
/// (they do not enter the backpack). Scoring rules remain placeholders until confirmed.
/// </summary>
public static class L1LevelStats
{
    public const int CollectibleGoal = 3;          // placeholder: 3 textbooks
    public const float TimeTargetSeconds = 180f;   // placeholder: complete within 03:00 for the time star

    public static float ElapsedSeconds { get; private set; }
    public static int Collectibles =>
        Mathf.Clamp(CollectibleTracker.Count(SearchItemType.Textbook), 0, CollectibleGoal);
    public static int MaxChances { get; private set; }
    public static bool IsTracking { get; private set; }

    private static float startTime;
    internal static void RestoreTime(float elapsed) { startTime = Time.time - elapsed; ElapsedSeconds = elapsed; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatic()
    {
        startTime = 0f;
        ElapsedSeconds = 0f;
        MaxChances = 3;
        IsTracking = false;
        CollectibleTracker.ResetAll();
    }

    public static void BeginLevel()
    {
        startTime = Time.time;
        ElapsedSeconds = 0f;
        MaxChances = CharacterRules.MaxChances;
        IsTracking = true;
        CollectibleTracker.ResetAll();
    }

    public static void Tick(PlayerBackpack inventory = null)
    {
        if (!IsTracking) return;
        ElapsedSeconds = Mathf.Max(0f, Time.time - startTime);
    }

    public static void Stop(PlayerBackpack inventory = null)
    {
        if (IsTracking)
            ElapsedSeconds = Mathf.Max(0f, Time.time - startTime);
        IsTracking = false;
    }

    /// <summary>Placeholder 3-star rule: completion = 1 star, time target = +1, all collectibles = +1.</summary>
    public static int Stars
    {
        get
        {
            int stars = 1;
            if (ElapsedSeconds <= TimeTargetSeconds) stars++;
            if (Collectibles >= CollectibleGoal) stars++;
            return Mathf.Clamp(stars, 1, 3);
        }
    }

    public static string FormattedTime()
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(ElapsedSeconds));
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    public static string FormattedTimeTarget()
    {
        int total = Mathf.FloorToInt(TimeTargetSeconds);
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }
}
