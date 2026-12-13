using UnityEngine;

// Stair landing trigger: while the player's body centre is inside it, that floor is the one shown.
// (Centre, not any overlap, so two triggers next to each other never flicker.)
[RequireComponent(typeof(Collider2D))]
public sealed class L2FloorTrigger : MonoBehaviour
{
    public string floor = "GF";
    Collider2D area;

    void Awake() => area = GetComponent<Collider2D>();

    void OnTriggerStay2D(Collider2D other)
    {
        if (other.GetComponentInParent<L2FrontDoorRoute>() == null) return;
        if (area.OverlapPoint(other.bounds.center)) L2Floors.Set(floor);
    }
}
