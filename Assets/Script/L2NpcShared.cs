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
