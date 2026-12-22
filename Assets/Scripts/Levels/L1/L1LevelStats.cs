using UnityEngine;

/// <summary>
/// Level-scoring data for L1. Shared by the top-left stats HUD and the completion/rating
/// panel. Textbooks are collectibles tracked by CollectibleTracker (they do not enter the
/// backpack). Star rating follows the shared LevelRatingRules (report 2.12.2).
/// </summary>
public static class L1LevelStats
{
    public const int CollectibleGoal = LevelRatingRules.CollectibleGoal;       // 3 textbooks
    public const float TimeTargetSeconds = LevelRatingRules.L1SetTimeSeconds;  // L1 set time: 03:00

    public static float ElapsedSeconds { get; private set; }
    public static int Collectibles =>
        Mathf.Clamp(CollectibleTracker.Count(SearchItemType.Textbook), 0, CollectibleGoal);
    public static int MaxChances { get; private set; }
    public static bool IsTracking { get; private set; }

    private static float startTime;
    internal static void RestoreTime(float elapsed)
    {
        // Like L2HUD.RestoreTime: keep the timer running from the saved elapsed value.
        elapsed = Mathf.Max(0f, elapsed);
        startTime = Time.time - elapsed;
        ElapsedSeconds = elapsed;
        IsTracking = true;
    }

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

    /// <summary>L1 has no capture system, so the capture record is always "never caught".</summary>
    public static int Captures => 0;

    /// <summary>Full L1 rating breakdown: collectibles / capture record / time → total / 9 → 3-star rating.</summary>
    public static LevelRatingRules.Result Rating =>
        LevelRatingRules.Evaluate(1, Collectibles, Captures, ElapsedSeconds, TimeTargetSeconds);

    public static int Stars => Rating.Stars;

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
