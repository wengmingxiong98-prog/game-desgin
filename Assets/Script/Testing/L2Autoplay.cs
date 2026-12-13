#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Tilemaps;

// Editor-only play test: walks the player through a route by sending real WASD/E key
// presses, then writes Logs/L2Autoplay.txt and stops Play mode.
public sealed class L2Autoplay : MonoBehaviour
{
    public const string PrefKey = "HouseArrest.L2Autoplay";
    static readonly Dictionary<string, string[]> Scenarios = new Dictionary<string, string[]>
    {
        // Window route only.
        ["window"] = new[] { "Screwdriver", "Bedsheet", "Craft", "StudyWindow:pry", "StudyWindow:escape" },
        // Shared screwdriver: craft the kit first, the same screwdriver must still open the window bars.
        ["shared"] = new[] { "Hanger", "Screwdriver", "Bedsheet", "Craft", "StudyWindow:pry", "StudyWindow:escape" },
        // Front door route.
        ["front"] = new[] { "Hanger", "Screwdriver", "Craft", "Stairs:GF", "FrontDoor", "Exit" },
        // Backyard route: snack -> bribe at the back door -> key appears -> unlock -> fence.
        ["yard"] = new[] { "Stairs:GF", "Snack", "BackDoor:bribe", "YardKey", "BackDoor:unlock", "YardExit" },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string scenario = UnityEditor.EditorPrefs.GetString(PrefKey, "");
        if (scenario == "") return;
        UnityEditor.EditorPrefs.DeleteKey(PrefKey);
        var route = FindFirstObjectByType<L2FrontDoorRoute>();
        if (route == null) return;
        var auto = route.gameObject.AddComponent<L2Autoplay>();
        auto.scenarioName = scenario;
    }

    string scenarioName;
    readonly StringBuilder log = new StringBuilder();
    L2FrontDoorRoute route;
    Collider2D player;
    Keyboard keyboard;
    Queue<string> steps;
    string step;
    List<Vector2> path = new List<Vector2>();
    float stepStarted, lastProgress, lastEPress;
    Vector2 lastPos;
    bool pressE;
    int failures;

    void Start()
    {
        route = GetComponent<L2FrontDoorRoute>();
        player = GetComponent<Collider2D>();
        keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        steps = new Queue<string>(Scenarios[scenarioName]);
        Log($"SCENARIO {scenarioName}: {string.Join(" > ", Scenarios[scenarioName])}");
        Next();
    }

    void Log(string line) => log.AppendLine($"[{Time.time,6:0.0}s] {line}");

    void Next()
    {
        if (steps.Count == 0) { Finish(route.IsEscaped ? "PASS" : "FAIL (not escaped)"); return; }
        step = steps.Dequeue();
        stepStarted = lastProgress = Time.time;
        lastPos = player.bounds.center;
        var target = Target();
        path = target == null ? new List<Vector2>() : FindPath(player.bounds.center, target.transform.position);
        Log($"STEP {step}: target {(target ? target.name + " " + (Vector2)target.transform.position : "NONE")}, path {path.Count} nodes, floor {route.CurrentFloor}");
        if (target == null) Fail("no target");
    }

    L2RoutePoint Target()
    {
        string kind = step.Split(':')[0];
        var all = FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).Where(p => p.Kind.ToString() == kind);
        if (kind == "Stairs") all = all.Where(p => p.Landing != null && p.Landing.root.name != route.CurrentFloor);
        Vector2 me = player.bounds.center;
        return all.OrderBy(p => ((Vector2)p.transform.position - me).sqrMagnitude).FirstOrDefault();
    }

    void Update()
    {
        if (steps == null || step == null) return;
        if (step == "waiting") { Send(Vector2.zero); return; }
        if (route.IsEscaped) { Log("ESCAPED: " + route.EscapeText); Release(); step = null; Finish("PASS"); return; }
        if (Time.time - stepStarted > 40) { Fail("timeout"); return; }
        var target = Target();
        Vector2 me = player.bounds.center;
        while (path.Count > 0 && (path[0] - me).sqrMagnitude < .04f) path.RemoveAt(0);
        bool inRange = target != null && target.IsInRange(player) && !step.Split(':')[0].EndsWith("Exit");
        if (inRange && path.Count < 6)
        {
            if (Time.time - lastEPress > .6f)
            {
                string before = route.LastFeedback; string itemsBefore = route.ItemsText;
                pressE = true; lastEPress = Time.time;
                StartCoroutine(After(() =>
                {
                    Log($"  E at {target.name}: \"{route.LastFeedback}\"  items: {itemsBefore} -> {route.ItemsText}");
                    Next();
                }));
                step = "waiting";
            }
            Send(Vector2.zero);
            return;
        }
        Vector2 goal = path.Count > 0 ? path[0] : (target ? (Vector2)target.transform.position : me);
        Send(goal - me);
        if ((me - lastPos).sqrMagnitude > .01f) { lastPos = me; lastProgress = Time.time; }
        else if (Time.time - lastProgress > .8f && Time.time - lastEPress > 1f)
        {
            // Stuck: probably a closed door. Press E once (opens the nearest door).
            Log($"  stuck at {me}, pressing E ({route.LastFeedback})");
            pressE = true; lastEPress = Time.time; lastProgress = Time.time;
            failures++;
            if (failures > 12) Fail("stuck");
        }
    }

    System.Collections.IEnumerator After(System.Action action)
    {
        yield return null; yield return null; yield return null;
        action();
    }

    void Send(Vector2 direction)
    {
        var keys = new List<Key>();
        if (direction.x > .08f) keys.Add(Key.D); else if (direction.x < -.08f) keys.Add(Key.A);
        if (direction.y > .08f) keys.Add(Key.W); else if (direction.y < -.08f) keys.Add(Key.S);
        if (pressE) { keys.Add(Key.E); pressE = false; }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));
    }

    void Release() => InputSystem.QueueStateEvent(keyboard, new KeyboardState());

    void Fail(string why)
    {
        Log($"FAIL at step {step}: {why}; position {(Vector2)player.bounds.center}; feedback \"{route.LastFeedback}\"; items {route.ItemsText}");
        step = null; Release();
        Finish("FAIL");
    }

    void Finish(string result)
    {
        Log("RESULT " + result);
        var file = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2Autoplay.txt"));
        File.AppendAllText(file, log.ToString() + "\n");
        log.Clear();
        steps = null;
        UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.isPlaying = false;
    }

    // Grid search over the current floor's Ground tiles; closed unlocked doors count as passable.
    List<Vector2> FindPath(Vector2 from, Vector2 to)
    {
        var floor = GameObject.Find(route.CurrentFloor);
        var ground = floor.transform.Find("Ground").GetComponent<Tilemap>();
        const float cell = .25f;
        var probe = (Vector2)player.bounds.size * .95f;
        Vector2Int Key2(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / cell));
        Vector2 Pos(Vector2Int k) => new Vector2(k.x * cell, k.y * cell);
        bool Free(Vector2 p)
        {
            if (!ground.HasTile(ground.WorldToCell(p))) return false;
            foreach (var hit in Physics2D.OverlapBoxAll(p, probe, 0))
            {
                if (hit.isTrigger || hit == player) continue;
                var door = hit.GetComponentInParent<DoorController>();
                if (door != null && (!door.isLocked || step.StartsWith("Exit"))) continue;
                return false;
            }
            return true;
        }
        var start = Key2(from); var goal = Key2(to);
        var prev = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        Vector2Int found = start; float best = float.MaxValue;
        while (queue.Count > 0 && prev.Count < 120000)
        {
            var k = queue.Dequeue();
            float d = (k - goal).sqrMagnitude;
            if (d < best) { best = d; found = k; }
            if (d <= 4) break;
            foreach (var dir in dirs)
            {
                var n = k + dir;
                if (prev.ContainsKey(n) || !Free(Pos(n))) continue;
                prev[n] = k; queue.Enqueue(n);
            }
        }
        var result = new List<Vector2>();
        for (var k = found; ; k = prev[k]) { result.Add(Pos(k)); if (k == start) break; }
        result.Reverse();
        // keep corners only
        var simple = new List<Vector2>();
        for (int i = 0; i < result.Count; i++)
            if (i == 0 || i == result.Count - 1 || (result[i] - result[i - 1]).normalized != (result[i + 1] - result[i]).normalized)
                simple.Add(result[i]);
        if (simple.Count > 0) simple.RemoveAt(0);
        return simple;
    }
}
#endif
