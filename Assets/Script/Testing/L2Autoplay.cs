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
        ["front"] = new[] { "Hanger", "Screwdriver", "Craft", "FrontDoor", "Exit" },
        // Backyard route: snack -> bribe at the back door -> key appears -> unlock -> fence.
        // Mom: run down into the kitchen; she should hear, see, chase and catch the player.
        ["mom"] = new[] { "Snack", "Wait" },
        // Hide in the 1F bathroom with the door shut: Mom must not see through the door; when the
        // player runs around inside she hears it, opens the door, sees and catches the player.
        ["door"] = new[] { "Goto:Room_Bathroom1F", "CloseDoor:Door_Bathroom1F", "Hide", "Jog" },
        // Doge fetches the key after the bribe, so wait for it to appear.
        ["yard"] = new[] { "Snack", "BackDoor:bribe", "WaitFor:YardKey", "YardKey", "BackDoor:unlock", "YardExit" },
        // Dad watching TV sees the player walk in front of him and catches the player.
        ["dad"] = new[] { "DadTV", "Goto:DadView", "Wait" },
        // Dad dozing: the player walks right in front of him and is not caught.
        ["dadnap"] = new[] { "DadNap", "Goto:DadView", "Stay" },
        // Running by the back door: Doge (outside) hears it, barks, and calls a parent over.
        ["doge"] = new[] { "DogeSetup", "Goto:BackDoorPoint", "JogDoge" },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        L2MomAI.DisabledForTests = false;
        L2DadAI.DisabledForTests = false;
        L2DogeAI.DisabledForTests = false;
        string scenario = UnityEditor.EditorPrefs.GetString(PrefKey, "");
        if (scenario == "") return;
        UnityEditor.EditorPrefs.DeleteKey(PrefKey);
        var route = FindFirstObjectByType<L2FrontDoorRoute>();
        if (route == null) return;
        L2MomAI.DisabledForTests = scenario != "mom" && scenario != "door";   // doge: parents frozen, but still answer the call
        L2DadAI.DisabledForTests = scenario != "dad" && scenario != "dadnap";
        L2DogeAI.DisabledForTests = scenario != "yard" && scenario != "doge";
        var auto = route.gameObject.AddComponent<L2Autoplay>();
        auto.scenarioName = scenario;
    }

    string scenarioName;
    string lastMomState = "", lastDadState = "", lastDogeState = "";
    bool dogeBarked;
    DoorController watchDoor; bool lastDoorOpen, momOpenedDoor; float shutAt = -1; float lastPlayerE = -9, phaseFlip;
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
        if (new[] { "mom", "door", "dad", "dadnap", "doge" }.Contains(scenarioName)) L2FrontDoorRoute.PlayerWasCaught += OnCaught;
        Log($"SCENARIO {scenarioName}: {string.Join(" > ", Scenarios[scenarioName])}");
        Next();
    }

    Transform Named(string prefix)
    {
        var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return all.FirstOrDefault(t => t.name == prefix) ?? all.FirstOrDefault(t => t.name.StartsWith(prefix));
    }

    Vector2 DoorCentre(DoorController d) { var b = (BoxCollider2D)d.solidCollider; return b.transform.TransformPoint(b.offset); }

    // Goto: a named transform. CloseDoor: a point just inside the room, 1.6 units from the doorway.
    Vector2 SpecialGoal()
    {
        string arg = step.Substring(step.IndexOf(':') + 1);
        if (arg == "DadView")
        {
            // Halfway between Dad's sofa and the TV: right in front of him.
            var dad = FindFirstObjectByType<L2DadAI>();
            Vector2 view = Vector2.Lerp(dad.sofaSpot.position, dad.tv.position, .5f);
            return Aim(view, dad.sofaSpot);
        }
        if (arg == "BackDoorPoint")
        {
            var bd = FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).First(p => p.Kind == L2RoutePoint.Action.BackDoor);
            return Aim(bd.transform.position, bd.transform);
        }
        if (step.StartsWith("Goto:")) { var t = Named(arg); return Aim(t.position, t); }
        if (watchDoor == null) { watchDoor = FindObjectsByType<DoorController>(FindObjectsSortMode.None).First(d => d.name.StartsWith(arg)); lastDoorOpen = watchDoor.isOpen; }
        Vector2 room = Named("Room_Bathroom1F").position, door = DoorCentre(watchDoor);
        return door + (room - door).normalized * 1.6f;
    }

        string pathFloor = "";

    // Target on the other floor: walk to that floor's stair landing trigger first.
    Vector2 Aim(Vector2 goal, Transform goalTransform)
    {
        string f = goalTransform != null ? L2Floors.FloorOf(goalTransform) : "";
        if (f == "" || f == route.CurrentFloor) return goal;
        // A platform point inside the target floor's trigger, reachable from the current floor.
        var landing = Named("Landing_" + f);
        return landing != null ? (Vector2)landing.position : goal;
    }

    void OnCaught()
    {
        if (steps == null && step == null) return;
        string by = route.LastFeedback.StartsWith("Dad") ? "Dad" : route.LastFeedback.StartsWith("Mom") ? "Mom" : "?";
        Log($"CAUGHT by {by} during step {step}; player back at {(Vector2)player.bounds.center} floor {route.CurrentFloor}; feedback \"{route.LastFeedback}\"");
        string result = scenarioName == "door" ? (step == "Jog" && momOpenedDoor ? "PASS (door blocked her view; she heard, opened the door and caught the player)"
            : $"FAIL (caught during {step}, Mom opened door: {momOpenedDoor})")
            : scenarioName == "dad" ? (by == "Dad" ? "PASS (Dad watching TV saw and caught the player)" : $"FAIL (caught by {by})")
            : scenarioName == "dadnap" ? $"FAIL (caught by {by} while Dad should be dozing)"
            : scenarioName == "doge" ? $"FAIL (caught by {by} before a parent was called over)"
            : "PASS (Mom caught the player)";
        Release(); step = null; Finish(result);
    }

    // Static events outlive this test object: always unsubscribe.
    void OnDestroy() => L2FrontDoorRoute.PlayerWasCaught -= OnCaught;

    void Log(string line) => log.AppendLine($"[{Time.time,6:0.0}s] {line}");

    void Next()
    {
        if (steps.Count == 0) { Finish(route.IsEscaped ? "PASS" : "FAIL (not escaped)"); return; }
        step = steps.Dequeue();
        stepStarted = lastProgress = Time.time;
        lastPos = player.bounds.center;
        if (step == "Wait") { Log("STEP Wait: stand still"); return; }
        if (step == "Hide" || step == "Jog" || step == "Stay" || step == "JogDoge" || step.StartsWith("WaitFor:")) { Log("STEP " + step); return; }
        if (step == "DadTV" || step == "DadNap")
        {
            var dad = FindFirstObjectByType<L2DadAI>();
            dad.PlaceForTest(dad.sofaSpot.position, step == "DadTV" ? L2DadAI.State.WatchTV : L2DadAI.State.Doze, 120f);
            Log($"STEP {step}: Dad on the sofa, {(step == "DadTV" ? "watching TV" : "dozing")} for the test");
            Next(); return;
        }
        if (step == "DogeSetup")
        {
            var doge = FindFirstObjectByType<L2DogeAI>();
            var spot = Named("Doge_KeyDrop");
            doge.PlaceForTest(spot.position);
            Log($"STEP DogeSetup: Doge waits outside the back door at {(Vector2)spot.position}");
            Next(); return;
        }
        if (step.StartsWith("Goto:") || step.StartsWith("CloseDoor:"))
        {
            var aim = SpecialGoal();
            path = FindPath(player.bounds.center, aim);
            Log($"STEP {step}: goal {aim}, path {path.Count} nodes");
            return;
        }
        var target = Target();
        pathFloor = route.CurrentFloor;
        path = target == null ? new List<Vector2>() : FindPath(player.bounds.center, Aim(target.transform.position, target.transform));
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
        var momAI = FindFirstObjectByType<L2MomAI>();
        if (momAI != null && momAI.Current.ToString() != lastMomState)
        {
            lastMomState = momAI.Current.ToString();
            Log($"  Mom -> {lastMomState} at {(Vector2)momAI.transform.position}");
        }
        var dadAI = FindFirstObjectByType<L2DadAI>();
        if (dadAI != null && dadAI.Current.ToString() != lastDadState) { lastDadState = dadAI.Current.ToString(); Log($"  Dad -> {lastDadState} at {(Vector2)dadAI.transform.position}"); }
        var dogeAI = FindFirstObjectByType<L2DogeAI>();
        if (dogeAI != null && dogeAI.Current.ToString() != lastDogeState) { lastDogeState = dogeAI.Current.ToString(); if (lastDogeState == "Bark") dogeBarked = true; Log($"  Doge -> {lastDogeState} at {(Vector2)dogeAI.transform.position}"); }
        if (watchDoor != null && watchDoor.isOpen != lastDoorOpen)
        {
            lastDoorOpen = watchDoor.isOpen;
            var momNow = FindFirstObjectByType<L2MomAI>();
            bool byPlayer = momNow == null || Vector2.Distance(momNow.transform.position, DoorCentre(watchDoor)) > Vector2.Distance(player.bounds.center, DoorCentre(watchDoor));
            if (lastDoorOpen && !byPlayer) momOpenedDoor = true;
            Log($"  {watchDoor.name.Split(' ')[0]} {(lastDoorOpen ? "OPENED" : "CLOSED")} by {(byPlayer ? "player" : "Mom")}");
        }
        if (step != null && (step.StartsWith("Goto:") || step.StartsWith("CloseDoor:")))
        {
            Vector2 here = player.bounds.center, aim = SpecialGoal();
            if (route.CurrentFloor != pathFloor) { pathFloor = route.CurrentFloor; path = FindPath(here, aim); Log($"  floor now {pathFloor}, re-planned"); }
            while (path.Count > 0 && (path[0] - here).sqrMagnitude < .04f) path.RemoveAt(0);
            string gotoArg = step.Substring(5);
            Transform gotoT = gotoArg == "DadView" ? FindFirstObjectByType<L2DadAI>().sofaSpot : gotoArg == "BackDoorPoint" ? FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).First(p => p.Kind == L2RoutePoint.Action.BackDoor).transform : Named(gotoArg);
            bool otherFloor = step.StartsWith("Goto:") && L2Floors.FloorOf(gotoT) is string gf && gf != "" && gf != route.CurrentFloor;
            if (!otherFloor && ((aim - here).sqrMagnitude < .09f || path.Count == 0))
            {
                if (step.StartsWith("CloseDoor:"))
                {
                    if (watchDoor.isOpen) { if (Time.time - lastEPress > .8f) { pressE = true; lastEPress = lastPlayerE = Time.time; } Send(Vector2.zero); if (Time.time - stepStarted > 15) Fail("could not close the door"); return; }
                    // Stand completely still for a second before the test setup (no footstep noise).
                    if (shutAt < 0) shutAt = Time.time;
                    if (Time.time - shutAt < 1f) { Send(Vector2.zero); return; }
                    Log($"  door shut, player inside at {here}");
                    // Test setup: Mom stands outside the shut door, facing it.
                    var mom = FindFirstObjectByType<L2MomAI>();
                    Vector2 door = DoorCentre(watchDoor), outside = door + (door - here).normalized * 3f;
                    mom.PlaceForTest(outside, door - outside, 12f);
                    Log($"  TEST SETUP: Mom placed outside the door at {outside}, facing it");
                }
                Send(Vector2.zero); Next(); return;
            }
            bool sneakNow = scenarioName == "door";
            Send(path[0] - here, sneakNow);
            if ((here - lastPos).sqrMagnitude > .01f) { lastPos = here; lastProgress = Time.time; }
            else if (Time.time - lastProgress > .8f && Time.time - lastEPress > 1f) { pressE = true; lastEPress = lastPlayerE = Time.time; lastProgress = Time.time; Log($"  stuck at {here}, pressing E"); }
            if (Time.time - stepStarted > 60) Fail("timeout");
            return;
        }
        if (step == "Hide")
        {
            Send(Vector2.zero);
            if (Time.time - stepStarted > 5) { Log($"  hid 5 s behind the shut door; Mom state {lastMomState}"); if (lastMomState == "Alert" || lastMomState == "Chase") { Fail("Mom saw through the door"); return; } Next(); }
            return;
        }
        if (step == "Jog")
        {
            if (Time.time > phaseFlip) phaseFlip = Time.time + .5f;
            Send(new Vector2(Mathf.Sin(Time.time * 6f) > 0 ? 1 : -1, 0));   // run back and forth inside the room
            if (Time.time - stepStarted > 30) Fail("Mom never came in");
            return;
        }
        if (step == "Stay")
        {
            Send(Vector2.zero);
            if (Time.time - stepStarted > 3) { Log($"  stood 3 s in front of Dad; Dad state {lastDadState}"); Release(); step = null; Finish(lastDadState == "Doze" ? "PASS (Dad dozing did not see the player)" : $"FAIL (Dad state {lastDadState})"); }
            return;
        }
        if (step.StartsWith("WaitFor:"))
        {
            Send(Vector2.zero);
            string kind = step.Substring(8);
            if (FindObjectsByType<L2RoutePoint>(FindObjectsSortMode.None).Any(p => p.Kind.ToString() == kind)) { Log($"  {kind} appeared"); Next(); return; }
            if (Time.time - stepStarted > 40) Fail(kind + " never appeared");
            return;
        }
        if (step == "JogDoge")
        {
            Send(new Vector2(Mathf.Sin(Time.time * 6f) > 0 ? 1 : -1, 0));
            var parentCalled = FindObjectsByType<L2MomAI>(FindObjectsSortMode.None).Any(m => m.Current == L2MomAI.State.Investigate)
                || FindObjectsByType<L2DadAI>(FindObjectsSortMode.None).Any(d => d.Current == L2DadAI.State.Investigate);
            if (dogeBarked && parentCalled) { Log("  Doge barked and a parent came to investigate"); Release(); step = null; Finish("PASS (Doge barked and called a parent over)"); return; }
            if (Time.time - stepStarted > 25) Fail($"doge barked {dogeBarked}, parent called {parentCalled}");
            return;
        }
        if (step == "Wait")
        {
            Send(Vector2.zero);
            if (Time.time - stepStarted > 20) Fail("nobody caught the player");
            return;
        }
        if (route.IsEscaped) { Log("ESCAPED: " + route.EscapeText); Release(); step = null; Finish("PASS"); return; }
        if (Time.time - stepStarted > 40) { Fail("timeout"); return; }
        var target = Target();
        Vector2 me = player.bounds.center;
        // Stacked floors: head for the stair landing of the target's floor, re-plan after switching.
        if (target != null && (route.CurrentFloor != pathFloor || (path.Count == 0 && L2Floors.FloorOf(target.transform) != route.CurrentFloor && L2Floors.FloorOf(target.transform) != "")))
        {
            pathFloor = route.CurrentFloor;
            path = FindPath(me, Aim(target.transform.position, target.transform));
            Log($"  floor now {route.CurrentFloor}, re-planned ({path.Count} nodes)");
        }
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

    void Send(Vector2 direction) => Send(direction, false);

    void Send(Vector2 direction, bool sneak)
    {
        var keys = new List<Key>();
        if (direction.x > .08f) keys.Add(Key.D); else if (direction.x < -.08f) keys.Add(Key.A);
        if (direction.y > .08f) keys.Add(Key.W); else if (direction.y < -.08f) keys.Add(Key.S);
        if (pressE) { keys.Add(Key.E); pressE = false; }
        if (sneak && direction.sqrMagnitude > 0) keys.Add(Key.LeftShift);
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
        // Walk across every floor plus the stair corridor.
        string ctx = route.CurrentFloor;
        var grounds = FindObjectsByType<Tilemap>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Ground") && L2Floors.CountsOn(m, ctx)).ToArray();
        bool OnFloor(Vector2 p) => grounds.Any(m => m.HasTile(m.WorldToCell(p)));
        const float cell = .25f;
        var probe = (Vector2)player.bounds.size * .95f;
        Vector2Int Key2(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / cell));
        Vector2 Pos(Vector2Int k) => new Vector2(k.x * cell, k.y * cell);
        bool Free(Vector2 p)
        {
            if (!OnFloor(p)) return false;
            foreach (var hit in Physics2D.OverlapBoxAll(p, probe, 0))
            {
                if (hit.isTrigger || hit == player || !L2Floors.CountsOn(hit, ctx)) continue;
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
