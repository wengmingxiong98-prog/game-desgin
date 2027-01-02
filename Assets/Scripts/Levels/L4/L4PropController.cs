using UnityEngine;

public enum L4PropState
{
    Closed, Open, Locked, Unlocked, LatchedOutside, Broken, OpenWithUniform,
    Full, Empty, UniformOnly, VoucherOnly, Idle, Deny, Allow, On, Off, Sealed
}

/// <summary>Inspector and gameplay share the same visual states. Quest rules belong to the caller.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(160)]
public sealed class L4PropController : MonoBehaviour
{
    [System.Serializable]
    private struct Variant
    {
        public L4PropState state;
        public GameObject[] visible;
        public Sprite sprite;
    }

    [SerializeField] private L4PropState state;
    [SerializeField] private Variant[] variants = System.Array.Empty<Variant>();
    [SerializeField] private BoxCollider2D doorBlocker;
    [SerializeField] private SpriteRenderer spriteTarget;
    [SerializeField] private Wardrobe wardrobe;

    public int StateCount => variants.Length;
    public L4PropState StateAt(int index) => variants[index].state;

    // Wardrobe animates during F hide/exit. Keep that component authoritative at runtime.
    private bool Animated => wardrobe != null && Application.IsPlaying(gameObject) && wardrobe.isActiveAndEnabled;
    public L4PropState CurrentState => Animated
        ? (wardrobe.IsOpen ? L4PropState.Open : L4PropState.Closed) : state;

    // A separate L4Door owns collision and occupancy for the isolation cell.
    internal void UseVisualsOnly()
    {
        if (doorBlocker) doorBlocker.enabled = false;
        doorBlocker = null;
    }

    private void Awake() => TrySetState(state);

    public bool TrySetState(L4PropState next)
    {
        for (int i = 0; i < variants.Length; i++)
        {
            if (variants[i].state != next) continue;
            if (Animated)
            {
                if (wardrobe.IsBusy || wardrobe.IsOccupied) return false;
                if (CurrentState != next && !wardrobe.TryToggleDoors()) return false;
                state = next;
                return true;
            }

            bool block = next != L4PropState.Open;
            if (doorBlocker != null && block && !doorBlocker.enabled &&
                Application.IsPlaying(gameObject) && DoorwayOccupied()) return false;

            state = next;
            if (doorBlocker != null) doorBlocker.enabled = block;
            if (spriteTarget != null) spriteTarget.sprite = variants[i].sprite;

            // Only switch the bound visuals. GroundPoint, pivots, drop points and base art stay intact.
            var selected = variants[i].visible;
            foreach (var variant in variants)
            {
                foreach (var obj in variant.visible)
                {
                    if (obj == null) continue;
                    bool show = System.Array.IndexOf(selected, obj) >= 0;
                    if (obj.activeSelf != show) obj.SetActive(show);
                }
            }
            return true;
        }
        return false;
    }

    private bool DoorwayOccupied()
    {
        // A disabled collider has empty bounds, so query the actual local box in world space.
        var t = doorBlocker.transform;
        var scale = t.lossyScale;
        var size = Vector2.Scale(doorBlocker.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        var center = t.TransformPoint(doorBlocker.offset);
        foreach (var hit in Physics2D.OverlapBoxAll(center, size, t.eulerAngles.z))
        {
            if (hit.isTrigger || hit.transform.IsChildOf(transform)) continue;
            var body = hit.attachedRigidbody;
            if ((body != null && body.bodyType != RigidbodyType2D.Static) ||
                hit.GetComponentInParent<PlayerMovement>() != null) return true;
        }
        return false;
    }
}
