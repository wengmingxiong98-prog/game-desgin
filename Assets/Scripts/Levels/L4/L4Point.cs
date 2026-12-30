using UnityEngine;

// A marker, never a movement collider. E/F ownership stays in one place.
public sealed class L4Point : MonoBehaviour
{
    public enum Kind
    {
        Container, Safe, Desk, Uniform, Tools, Bush, Pickup, Office, Canteen, Kitchen,
        Storage, Cell, Panel, Reader, Cargo, Director, Guard, Friend, Cook
    }

    public Kind kind;
    public string label;
    public Vector2 offset;
    public float reach = 2.2f;
    public SearchContainer contents;
    public L4Door door;
    public SearchItemType pickup;
    public int clue;
    [Tooltip("Letter revealed when this container is opened. -1 = none.")]
    public int letter = -1;
    public bool used;

    public Vector2 Anchor => transform.TransformPoint(offset);

    public void State(string name, params string[] alternatives)
    {
        // Prefabs from the prop artist carry their own state switcher; use it when it knows this state.
        var props = GetComponent<L4PropController>();
        if (props && System.Enum.TryParse(name, out L4PropState look) && props.TrySetState(look)) return;
        foreach (var child in alternatives)
        {
            var target = transform.Find(child);
            if (target) target.gameObject.SetActive(child == name);
        }
    }
}
