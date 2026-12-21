using UnityEngine;

/// <summary>
/// Shared star-rating rules for all three levels (see report 2.12.2).
/// - Collectibles: 3 per level, 1 point each (0–3 points).
/// - Capture record: never caught 3, caught once 2, caught twice 1, caught 3+ times 0.
/// - Time: within 3/5 of the set time 3, within 4/5 2, within 5/5 (set time) 1, beyond set time 0.
/// - The three category scores are added (0–9) and converted to a 3-star overall rating:
///   7–9 → 3 stars, 4–6 → 2 stars, 1–3 → 1 star, 0 → 0 stars.
/// Set times: L1 = 03:00 (180 s), L2 = 05:00 (300 s), L3 = 12:00 (720 s).
/// </summary>
public static class LevelRatingRules
{
    public const int CollectibleGoal = 3;
    public const int MaxCategoryPoints = 3;
    public const int MaxTotalPoints = 9;
    public const float L1SetTimeSeconds = 180f;
    public const float L2SetTimeSeconds = 300f;
    public const float L3SetTimeSeconds = 720f;

    public struct Result
    {
        public int Level;
        public int Collectibles;
        public int Captures;
        public float ElapsedSeconds;
        public float SetTimeSeconds;
        public int CollectiblePoints;
        public int CapturePoints;
        public int TimePoints;
        public int TotalPoints;
        public int Stars;
    }

    public static float GetSetTime(int level)
    {
        switch (level)
        {
            case 1: return L1SetTimeSeconds;
            case 2: return L2SetTimeSeconds;
            case 3: return L3SetTimeSeconds;
            default: return L1SetTimeSeconds;
        }
    }

    public static int CollectiblePoints(int collectibles)
    {
        return Mathf.Clamp(collectibles, 0, CollectibleGoal);
    }

    public static int CapturePoints(int captures)
    {
        if (captures <= 0) return 3;
        if (captures == 1) return 2;
        if (captures == 2) return 1;
        return 0;
    }

    public static int TimePoints(float elapsedSeconds, float setTimeSeconds)
    {
        if (setTimeSeconds <= 0f) return 0;
        float t = Mathf.Max(0f, elapsedSeconds);
        const float tolerance = 0.0001f;
        if (t <= setTimeSeconds * 3f / 5f + tolerance) return 3;
        if (t <= setTimeSeconds * 4f / 5f + tolerance) return 2;
        if (t <= setTimeSeconds + tolerance) return 1;
        return 0;
    }

    public static int ConvertToStars(int totalPoints)
    {
        if (totalPoints >= 7) return 3;
        if (totalPoints >= 4) return 2;
        if (totalPoints >= 1) return 1;
        return 0;
    }

    public static Result Evaluate(int level, int collectibles, int captures, float elapsedSeconds,
        float setTimeOverride = -1f, bool timedOut = false)
    {
        float setTime = setTimeOverride > 0f ? setTimeOverride : GetSetTime(level);
        int collectiblePoints = CollectiblePoints(collectibles);
        int capturePoints = CapturePoints(captures);
        int timePoints = timedOut ? 0 : TimePoints(elapsedSeconds, setTime);
        int total = collectiblePoints + capturePoints + timePoints;
        return new Result
        {
            Level = level,
            Collectibles = Mathf.Clamp(collectibles, 0, CollectibleGoal),
            Captures = Mathf.Max(0, captures),
            ElapsedSeconds = Mathf.Max(0f, elapsedSeconds),
            SetTimeSeconds = setTime,
            CollectiblePoints = collectiblePoints,
            CapturePoints = capturePoints,
            TimePoints = timePoints,
            TotalPoints = total,
            Stars = ConvertToStars(total)
        };
    }

    public static int GetStars(int level, int collectibles, int captures, float elapsedSeconds,
        float setTimeOverride = -1f, bool timedOut = false)
    {
        return Evaluate(level, collectibles, captures, elapsedSeconds, setTimeOverride, timedOut).Stars;
    }

    public static string FormatClock(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    public static string FormatBreakdown(Result r)
    {
        return "Collectibles " + r.Collectibles + "/3 (" + r.CollectiblePoints + "pts) · Caught " +
               r.Captures + " (" + r.CapturePoints + "pts) · Time " + FormatClock(r.ElapsedSeconds) +
               " (" + r.TimePoints + "pts) → " + r.TotalPoints + "/9 = " + r.Stars + " Stars";
    }
}
