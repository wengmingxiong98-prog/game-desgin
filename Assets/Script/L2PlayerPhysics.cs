using UnityEngine;

// Level 2 moves the player with Rigidbody2D velocity (stairs edge colliders, stacked-floor collision filtering,
// doorway steering). The shared player prefabs use transform movement, so this adds the body and a solid
// capsule on the player at load (or on a character spawned at runtime) and switches PlayerMovement over.
// The capsule is given in world units so the level's walkable space does not change with the sprite scale.
[DefaultExecutionOrder(-1000)]
public sealed class L2PlayerPhysics : MonoBehaviour
{
    public static readonly Vector2 WorldOffset = new Vector2(-0.007f, -0.1017f);
    public static readonly Vector2 WorldSize = new Vector2(0.9033f, 2.2905f);

    void Awake() => Ensure(gameObject);

    public static void Ensure(GameObject go)
    {
        var body = go.GetComponent<Rigidbody2D>();
        if (body == null) body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        var cap = go.GetComponent<CapsuleCollider2D>();
        if (cap == null)
        {
            bool solid = false;
            foreach (var c in go.GetComponents<Collider2D>()) if (!c.isTrigger) solid = true;
            if (!solid) cap = go.AddComponent<CapsuleCollider2D>();
        }
        if (cap != null)
        {
            Vector3 s = go.transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(s.x)), sy = Mathf.Max(1e-4f, Mathf.Abs(s.y));
            cap.isTrigger = false;
            cap.direction = CapsuleDirection2D.Vertical;
            cap.offset = new Vector2(WorldOffset.x / sx, WorldOffset.y / sy);
            cap.size = new Vector2(WorldSize.x / sx, WorldSize.y / sy);
        }
        var move = go.GetComponent<PlayerMovement>();
        if (move != null) { move.RefreshBody(); move.UsePhysicsMovement = true; }
    }
}
