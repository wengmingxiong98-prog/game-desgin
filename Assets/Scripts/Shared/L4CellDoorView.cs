using UnityEngine;

// State selection and occupancy belong to the caller. This view owns only the swing.
[DisallowMultipleComponent, DefaultExecutionOrder(300)]
public sealed class L4CellDoorView : MonoBehaviour
{
    [SerializeField] GameObject open;
    [SerializeField] SpriteRenderer locked, latched, bolt;
    [SerializeField] Transform rig, leaf;
    [SerializeField, Min(.01f)] float duration = .24f;
    Quaternion openPose;
    float progress;

    void Awake()
    {
        // The Open child previews the final pose in Edit Mode. Keep its rig alive
        // across state changes so a closing leaf can finish its motion.
        // L4_Main has a separate gameplay door. The preview still uses the prop colliders.
        if (TryGetComponent<L4Point>(out var point) && point.kind == L4Point.Kind.Cell)
            foreach (var box in GetComponentsInChildren<BoxCollider2D>(true)) box.enabled = false;
        openPose = leaf.localRotation;
        rig.SetParent(transform, false);
        locked.enabled = latched.enabled = false;
        progress = open.activeSelf ? 1f : 0f;
        Draw();
    }

    void LateUpdate()
    {
        progress = Mathf.MoveTowards(progress, open.activeSelf ? 1f : 0f,
            Time.deltaTime / Mathf.Max(.01f, duration));
        Draw();
    }

    void Draw()
    {
        leaf.localRotation = Quaternion.Slerp(Quaternion.identity, openPose,
            Mathf.SmoothStep(0f, 1f, progress));
        bolt.enabled = progress == 0f && latched.gameObject.activeSelf;
    }
}
