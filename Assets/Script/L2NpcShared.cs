using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Shared bits for the Level 2 characters (Mom, Dad, Doge).

// A parent that Doge's barking can call over.
public interface IL2Parent
{
    string Floor { get; }
    Vector2 Position { get; }
    // Go and look at a point (wakes Dad up). Ignored while chasing or catching.
    void Summon(Vector2 point);
}

public static class L2Parents
{
    static readonly List<IL2Parent> All = new List<IL2Parent>();
    public static void Register(IL2Parent p) { if (!All.Contains(p)) All.Add(p); }
    public static void Unregister(IL2Parent p) => All.Remove(p);

    // Nearest parent on the same floor (any floor if none there).
    public static IL2Parent Nearest(Vector2 point, string floor)
    {
        var live = All.Where(p => p != null && (p as Object) != null).ToList();
        var same = live.Where(p => p.Floor == floor).ToList();
        return (same.Count > 0 ? same : live).OrderBy(p => (p.Position - point).sqrMagnitude).FirstOrDefault();
    }
}

// Shared by both houses. Level adapters supply floor/occlusion and execute movement.
public sealed class ParentPursuit
{
    public enum Action { Chase, SearchLastPosition, Investigate, Catch }
    public Vector2 Target { get; private set; }
    float seenAt = float.NegativeInfinity;

    public void Reset() { seenAt = float.NegativeInfinity; Target = default; }
    internal void Transfer(ResumeRecord d)
    {
        Vector2 target = Target;
        d.Field("target", ref target);
        d.Clock(nameof(seenAt), ref seenAt);
        if (d.reading) Target = target;
    }
    public void Observe(Vector2 position, float now) { Target = position; seenAt = now; }
    public bool ConfirmAlert(float now) => now - seenAt < .3f;

    public Action Decide(bool visible, float distance, float catchRadius, float now, float memory)
    {
        if (visible) return distance < catchRadius ? Action.Catch : Action.Chase;
        return now - seenAt > memory ? Action.Investigate : Action.SearchLastPosition;
    }

    public static float Range(float normal, bool chasing) => chasing ? normal * 1.5f : normal;

    // Close contact bypasses the cone, never a wall or a hiding spot.
    public static bool InView(Vector2 facing, Vector2 offset, float range, float halfAngle, float contact)
    {
        float distance = offset.magnitude;
        return distance < contact || (distance <= range && Vector2.Angle(facing, offset) <= halfAngle);
    }
}

// Visual outline only. Each level still checks line of sight before detection.
public static class ParentVisionCone
{
    public static void Draw(LineRenderer line, Vector3 origin, Vector2 facing, float halfAngle, float range)
    {
        const int segments = 14;
        Vector2 forward = facing.sqrMagnitude > .000001f ? facing.normalized : Vector2.down;
        line.loop = true;
        line.useWorldSpace = true;
        line.positionCount = segments + 2;
        line.SetPosition(0, origin);
        for (int i = 0; i <= segments; i++)
        {
            float angle = halfAngle * (2f * i / segments - 1f);
            Vector2 ray = Quaternion.Euler(0f, 0f, angle) * forward;
            line.SetPosition(i + 1, origin + (Vector3)(ray * range));
        }
    }
}

public static class NpcHearing
{
    public static bool Hears(bool noisy, float distance, float radius) =>
        !GameTestMode.NpcAggroDisabled && noisy && distance <= radius;
}

public sealed class DogeReaction
{
    public const float SpotSeconds = .6f;
    float barkAt;
    public bool Pending { get; private set; }
    public void Spot(float now, float delay) { Pending = true; barkAt = now + delay; }
    public void Cancel() => Pending = false;
    public bool TryBark(float now)
    {
        if (!Pending || now < barkAt) return false;
        Pending = false;
        return true;
    }
}
