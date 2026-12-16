using UnityEngine;

// Stair landing trigger: while the player's body centre is inside it, that floor is the one shown.
// (Centre, not any overlap, so two triggers next to each other never flicker.)
// The two door triggers (name ends in "_door") sit where a floor's room meets the stairwell, and because the
// floors are stacked a door trigger can also lie under the OTHER floor's rooms (1F door is under a GF room).
// So a door trigger only switches floors when the player has just come off the stairs (touched a flight /
// platform trigger a moment ago); walking past it inside the other floor's room does nothing.
[RequireComponent(typeof(Collider2D))]
public sealed class L2FloorTrigger : MonoBehaviour
{
    public string floor = "1F";
    Collider2D area;
    bool isDoor;
    static float lastOnStairs = -10f;
    public static string LastSetBy = "";
    const float StairMemory = 0.6f;

    void Awake()
    {
        area = GetComponent<Collider2D>();
        isDoor = name.EndsWith("_door");
    }

    void OnTriggerStay2D(Collider2D other)
    {
        // Only the player's solid body (foot capsule) counts; the larger trigger box on the sprite has another centre.
        if (other.isTrigger || other.GetComponent<L2FrontDoorRoute>() == null) return;
        if (!area.OverlapPoint(other.bounds.center)) return;
        if (L2Floors.Current != floor) LastSetBy = $"{name} by {other.name}/{other.GetType().Name} centre {(Vector2)other.bounds.center}";
        if (!isDoor) { lastOnStairs = Time.time; L2Floors.Set(floor); return; }
        if (L2Floors.Current == floor || Time.time - lastOnStairs <= StairMemory) { lastOnStairs = Time.time; L2Floors.Set(floor); }
    }
}
