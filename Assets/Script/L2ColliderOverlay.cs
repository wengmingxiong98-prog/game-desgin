using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Level 2 debug view: press F3 in Play mode to draw every solid collider of the floor you are on.
//   red    = air walls (AirWall tilemaps, room air walls, outer air walls)
//   yellow = furniture / other solid colliders
//   cyan   = doors (solid part; hidden while the door is open)
//   green  = the player's and the parents' movement capsules
// Only the current floor is drawn (GF and 1F overlap in world space). Not saved in the scene.
public sealed class L2ColliderOverlay : MonoBehaviour
{
    public static bool Visible;
    static readonly Color AirWall = new Color(1f, .15f, .15f, .95f), Furniture = new Color(1f, .85f, .1f, .9f),
        Door = new Color(.2f, .95f, 1f, .95f), Body = new Color(.25f, 1f, .35f, .95f);

    readonly List<(Collider2D collider, List<LineRenderer> lines)> drawn = new List<(Collider2D, List<LineRenderer>)>();
    readonly List<LineRenderer> pool = new List<LineRenderer>();
    readonly List<Vector2> path = new List<Vector2>();
    Material material;
    string builtFor = null;
    float nextRebuild;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded += (s, m) => Attach(s);
        Attach(SceneManager.GetActiveScene());
    }

    static void Attach(Scene scene)
    {
        if (scene.name != "L2_House" || FindFirstObjectByType<L2ColliderOverlay>() != null) return;
        var go = new GameObject("[L2 Collider Overlay]") { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<L2ColliderOverlay>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f3Key.wasPressedThisFrame) Visible = !Visible;
        if (!Visible) { if (builtFor != null) Clear(); return; }
        string floor = L2Floors.Current ?? "";
        if (floor != builtFor || Time.unscaledTime >= nextRebuild) Rebuild(floor);
        else Refresh();
    }

    void OnDestroy() { if (material != null) Destroy(material); }

    void Clear()
    {
        foreach (var lr in pool) if (lr != null) lr.gameObject.SetActive(false);
        drawn.Clear();
        builtFor = null;
    }

    // Full rebuild on floor change and every 2 s (doors, furniture spawned at runtime).
    void Rebuild(string floor)
    {
        Clear();
        builtFor = floor;
        nextRebuild = Time.unscaledTime + 2f;
        int used = 0;
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c == null || c.isTrigger || !c.isActiveAndEnabled) continue;
            if (c.compositeOperation != Collider2D.CompositeOperation.None) continue;                       // drawn through its CompositeCollider2D
            if (!string.IsNullOrEmpty(floor) && !L2Floors.CountsOn(c, floor)) continue;
            var lines = new List<LineRenderer>();
            int paths = PathCount(c);
            for (int i = 0; i < paths; i++) lines.Add(Take(ref used, ColorOf(c)));
            drawn.Add((c, lines));
        }
        Refresh();
    }

    void Refresh()
    {
        foreach (var (c, lines) in drawn)
        {
            bool show = c != null && c.isActiveAndEnabled;
            for (int i = 0; i < lines.Count; i++)
            {
                var lr = lines[i];
                if (!show) { lr.enabled = false; continue; }
                lr.enabled = true;
                path.Clear();
                GetPath(c, i, path);
                lr.positionCount = path.Count;
                for (int k = 0; k < path.Count; k++) lr.SetPosition(k, new Vector3(path[k].x, path[k].y, 0f));
                lr.loop = !(c is EdgeCollider2D);
            }
        }
    }

    LineRenderer Take(ref int used, Color color)
    {
        if (material == null) material = new Material(Shader.Find("Sprites/Default"));
        LineRenderer lr;
        if (used < pool.Count) lr = pool[used];
        else
        {
            var go = new GameObject("line") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = .07f;
            lr.numCornerVertices = 2;
            lr.sharedMaterial = material;
            lr.sortingLayerName = "Characters";
            lr.sortingOrder = 32000;
            pool.Add(lr);
        }
        used++;
        lr.gameObject.SetActive(true);
        lr.startColor = lr.endColor = color;
        return lr;
    }

    static Color ColorOf(Collider2D c)
    {
        if (c.GetComponentInParent<AlexMovement>() != null || c.GetComponentInParent<L2MomAI>() != null
            || c.GetComponentInParent<L2DadAI>() != null) return Body;
        var door = c.GetComponentInParent<DoorController>();
        if (door != null && door.solidCollider == c) return Door;
        for (var t = c.transform; t != null; t = t.parent)
            if (t.name.Contains("AirWall") || t.name.Contains("Air Wall") || t.name.Contains("Perimeter")) return AirWall;
        return Furniture;
    }

    static int PathCount(Collider2D c)
    {
        switch (c)
        {
            case CompositeCollider2D cc: return cc.pathCount;
            case PolygonCollider2D pc: return pc.pathCount;
            default: return 1;
        }
    }

    static readonly List<Vector2> tmp = new List<Vector2>();

    static void GetPath(Collider2D c, int index, List<Vector2> into)
    {
        var t = c.transform;
        switch (c)
        {
            case CompositeCollider2D cc:
                if (index >= cc.pathCount) return;
                tmp.Clear(); cc.GetPath(index, tmp);
                foreach (var p in tmp) into.Add(t.TransformPoint(p));
                break;
            case PolygonCollider2D pc:
                if (index >= pc.pathCount) return;
                foreach (var p in pc.GetPath(index)) into.Add(t.TransformPoint(p + pc.offset));
                break;
            case EdgeCollider2D ec:
                foreach (var p in ec.points) into.Add(t.TransformPoint(p + ec.offset));
                break;
            case BoxCollider2D bc:
            {
                Vector2 h = bc.size * .5f, o = bc.offset;
                into.Add(t.TransformPoint(o + new Vector2(-h.x, -h.y)));
                into.Add(t.TransformPoint(o + new Vector2(h.x, -h.y)));
                into.Add(t.TransformPoint(o + new Vector2(h.x, h.y)));
                into.Add(t.TransformPoint(o + new Vector2(-h.x, h.y)));
                break;
            }
            case CircleCollider2D ci:
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    into.Add(t.TransformPoint(ci.offset + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ci.radius));
                }
                break;
            case CapsuleCollider2D cap:
            {
                // Vertical capsule: two half circles joined by straight sides.
                Vector2 s = cap.size, o = cap.offset;
                bool vertical = cap.direction == CapsuleDirection2D.Vertical;
                float r = (vertical ? s.x : s.y) * .5f, half = Mathf.Max(0f, (vertical ? s.y : s.x) * .5f - r);
                for (int i = 0; i <= 12; i++)
                {
                    float a = Mathf.PI * i / 12f;
                    Vector2 v = vertical ? new Vector2(Mathf.Cos(a) * r, half + Mathf.Sin(a) * r) : new Vector2(half + Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                    into.Add(t.TransformPoint(o + v));
                }
                for (int i = 0; i <= 12; i++)
                {
                    float a = Mathf.PI + Mathf.PI * i / 12f;
                    Vector2 v = vertical ? new Vector2(Mathf.Cos(a) * r, -half + Mathf.Sin(a) * r) : new Vector2(-half + Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                    into.Add(t.TransformPoint(o + v));
                }
                break;
            }
            default:
            {
                var b = c.bounds;   // e.g. a TilemapCollider2D not merged into a composite
                into.Add(new Vector2(b.min.x, b.min.y)); into.Add(new Vector2(b.max.x, b.min.y));
                into.Add(new Vector2(b.max.x, b.max.y)); into.Add(new Vector2(b.min.x, b.max.y));
                break;
            }
        }
    }

    void OnGUI()
    {
        if (!Visible) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft, richText = true };
        GUI.Box(new Rect(10, Screen.height - 40, 560, 30),
            $"F3 碰撞可视化 [{L2Floors.Current}]  <color=#ff4040>空气墙</color>  <color=#ffd81a>家具</color>  <color=#33f2ff>门</color>  <color=#40ff59>角色</color>", style);
    }
}
