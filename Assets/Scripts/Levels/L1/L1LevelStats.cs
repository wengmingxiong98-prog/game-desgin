using UnityEngine;

/// <summary>
/// Placeholder level-scoring data for L1. Shared by the top-left stats HUD and the
/// completion/rating panel. Time, collectible and star rules are placeholders until
/// the final scoring rubric is confirmed.
/// </summary>
public static class L1LevelStats
{
    public const int CollectibleGoal = 3;          // placeholder: 3 textbooks
    public const float TimeTargetSeconds = 180f;   // placeholder: complete within 03:00 for the time star

    public static float ElapsedSeconds { get; private set; }
    public static int Collectibles { get; private set; }
    public static int MaxChances { get; private set; }
    public static bool IsTracking { get; private set; }

    private static float startTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatic()
    {
        startTime = 0f;
        ElapsedSeconds = 0f;
        Collectibles = 0;
        MaxChances = 3;
        IsTracking = false;
    }

    public static void BeginLevel()
    {
        startTime = Time.time;
        ElapsedSeconds = 0f;
        Collectibles = 0;
        MaxChances = CharacterRules.MaxChances;
        IsTracking = true;
    }

    public static void Tick(PlayerBackpack inventory = null)
    {
        if (!IsTracking) return;
        ElapsedSeconds = Mathf.Max(0f, Time.time - startTime);
        if (inventory != null)
            Collectibles = Mathf.Clamp(inventory.CountOf(SearchItemType.Textbook), 0, CollectibleGoal);
    }

    public static void Stop(PlayerBackpack inventory = null)
    {
        if (IsTracking)
        {
            ElapsedSeconds = Mathf.Max(0f, Time.time - startTime);
            if (inventory != null)
                Collectibles = Mathf.Clamp(inventory.CountOf(SearchItemType.Textbook), 0, CollectibleGoal);
        }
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
