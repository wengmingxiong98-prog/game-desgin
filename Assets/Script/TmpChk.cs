#if UNITY_EDITOR
using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.SceneManagement; using UnityEngine.Tilemaps; using HouseArrest.L3;
public class TmpChk : MonoBehaviour
{
    const string F = "Logs/chk.txt";
    [MenuItem("HouseArrest/Tmp Check")] static void Go() { File.WriteAllText(F, "QUEUED\n"); SessionState.SetBool("TmpChk", true); EditorApplication.EnterPlaymode(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Boot()
    { if (!SessionState.GetBool("TmpChk", false)) return; SessionState.SetBool("TmpChk", false); Application.runInBackground = true; var g = new GameObject("TmpChk"); DontDestroyOnLoad(g); g.AddComponent<TmpChk>(); }
    static void Log(string s) => File.AppendAllText(F, s + "\n");
    static YieldInstruction W(float s) => null;
    static CustomYieldInstruction Wait(float s) => new WaitForSecondsRealtime(s);
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot($"Logs/chk/{n}.png"); yield return Wait(.35f); }
    static PlayerMovement P => FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None).First(x => x.isActiveAndEnabled);
    static void Put(Vector2 p) { var a = P; var b = a.GetComponent<Rigidbody2D>(); if (b) { b.linearVelocity = Vector2.zero; b.position = p; } a.transform.position = p; Physics2D.SyncTransforms(); }
    static GameObject Find(string n) => Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.name.StartsWith(n));
    IEnumerator Load(string s) { yield return SceneManager.LoadSceneAsync(s); yield return Wait(1.5f); }
    static string Books() => $"count {CollectibleTracker.Count(SearchItemType.Textbook)}, visible L3 {FindObjectsByType<L3_CollectibleInteractable>(FindObjectsSortMode.None).Length}, visible shared {FindObjectsByType<CollectibleInteractable>(FindObjectsSortMode.None).Length}";
    IEnumerator Safe(string name, IEnumerator r)
    {
        while (true) { object c; try { if (!r.MoveNext()) yield break; c = r.Current; } catch (Exception e) { Log($"ERR {name}: {e.Message} {e.StackTrace.Split('\n')[0]}"); yield break; } yield return c is IEnumerator i && !(c is CustomYieldInstruction) ? StartCoroutine(Safe(name, i)) : c; }
    }
    IEnumerator Start()
    {
        yield return Safe("l1", V1()); yield return Safe("l2", V2()); yield return Safe("l3", V3()); yield return Safe("w2", W2("L2_House")); yield return Safe("pad", Pad());
        yield return Load("MainMenu"); Log("DONE"); EditorApplication.ExitPlaymode();
    }
    IEnumerator L1()
    {
        yield return Load("Level1"); L1LevelStats.RestoreTime(L1LevelStats.TimeTargetSeconds - 1.5f); yield return Shot("L1_before"); yield return Wait(1.6f); yield return Shot("L1_timeup"); yield return Wait(2.5f);
        Log($"L1 timeout -> scene {SceneManager.GetActiveScene().name}, elapsed {L1LevelStats.ElapsedSeconds:F1}"); yield return Shot("L1_after");
    }
    IEnumerator L2()
    {
        yield return Load("L2_House"); L2HUD.RestoreTime(L2LevelCompletePanel.TimeTargetSeconds - 1.5f); yield return Wait(5f);
        Log($"L2 timeout -> scene {SceneManager.GetActiveScene().name}"); yield return Shot("L2_timeout");
        var b = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None); Log("L2 timeout buttons: " + string.Join(", ", b.Select(x => x.name + "=" + x.GetComponentInChildren<UnityEngine.UI.Text>()?.text)));
        var re = b.FirstOrDefault(x => x.GetComponentInChildren<UnityEngine.UI.Text>()?.text == "Replay"); if (re) { re.onClick.Invoke(); yield return Wait(4f); Log($"Replay -> {SceneManager.GetActiveScene().name}, elapsed {L2HUD.ElapsedSeconds:F1}, blocked {SearchUIState.InteractionBlocked}, locked {P.MovementLocked}"); }
    }
    IEnumerator L2Books()
    {
        yield return Load("L2_House"); L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = true; Log("L2 books start: " + Books());
        var bk = FindObjectsByType<CollectibleInteractable>(FindObjectsSortMode.None).First(); CollectibleTracker.Add(SearchItemType.Textbook); bk.gameObject.SetActive(false); Log("L2 after collecting one: " + Books());
        FindFirstObjectByType<L2FrontDoorRoute>().Caught("Dad"); yield return Wait(4f); Log("L2 after caught/reload: " + Books());
    }
    IEnumerator L3()
    {
        yield return Load("L3_Countermeasures"); var br = FindFirstObjectByType<L3_CoreBridge>(); var ag = FindFirstObjectByType<L3_PlayerAgent>();
        Log($"L3 countdown {br.RemainingPartySeconds:F0}; books " + Books()); yield return Shot("L3_start");
        var pm = FindFirstObjectByType<HouseArrest.HUDUI.HUDPauseMenu>(); 
        var cols = FindObjectsByType<L3_CollectibleInteractable>(FindObjectsSortMode.None); if (cols.Length > 0) cols[0].Interact(ag.gameObject, br); Log("L3 after collecting one: " + Books());
        br.TriggerCaught("Test"); yield return Wait(3f); Log("L3 after caught: " + Books());
        // sock in Alice's room
        var sock = Find("Pickup_Sock_AliceRoom"); var sr = sock.GetComponentInChildren<SpriteRenderer>(); var cat = sock.transform.position; Log($"Alice sock at {cat}, sorting {sr.sortingLayerName}/{sr.sortingOrder}");
        int reach = 0; for (float x = -3; x <= 3; x += .25f) for (float y = -3; y <= 3; y += .25f) { var q = (Vector2)cat + new Vector2(x, y); if (Free(q) && ag.CanReachInteractableFrom(sock.GetComponent<L3_ItemPickup>(), q)) reach++; } Log($"Alice sock reachable standing cells {reach}");
        Put((Vector2)cat + new Vector2(1.6f, .6f)); yield return Wait(.5f); yield return Shot("L3_alice_sock");
        var gs = Find("Pickup_Screwdriver_Garage"); int gr = 0; L3_FloorController.SetFloor(L3_FloorId.Downstairs); yield return Wait(.3f); for (float x = -4; x <= 4; x += .25f) for (float y = -4; y <= 4; y += .25f) { var q = (Vector2)gs.transform.position + new Vector2(x, y); if (Free(q) && ag.CanReachInteractableFrom(gs.GetComponent<L3_ItemPickup>(), q)) gr++; } Log($"Garage screwdriver active {gs.activeInHierarchy}, reachable standing cells {gr}");
        L3_FloorController.SetFloor(L3_FloorId.Upstairs); yield return Wait(.3f);
        Put(new Vector2(-57.6f, 45.5f)); yield return Wait(.4f); FindFirstObjectByType<L3_KeypadOverlay>().Open("Parents' Safe", "1203", "Code 1203", null); yield return Wait(.4f); yield return Shot("L3_keypad"); FindFirstObjectByType<L3_KeypadOverlay>().Close();
    }
    bool Free(Vector2 pos)
    {
        var a = P; var pc = a.GetComponents<Collider2D>().First(c => !c.isTrigger); var off = (Vector2)pc.bounds.center - (Vector2)a.transform.position;
        foreach (var h in Physics2D.OverlapBoxAll(pos + off, pc.bounds.size * .96f, 0)) if (!h.isTrigger && !h.transform.IsChildOf(a.transform) && !Physics2D.GetIgnoreCollision(pc, h)) return false; return true;
    }
    IEnumerator Hide()
    {
        foreach (var (n, fl) in new[] { ("Interactable_AliceRoom_Wardrobe", L3_FloorId.Upstairs), ("HidingSpot_Wardrobe_LivingRoom", L3_FloorId.Downstairs), ("HidingSpot_Wardrobe_Hall", L3_FloorId.Downstairs), ("Interactable_MainBedRoom_Wardrobe", L3_FloorId.Upstairs) })
        {
            yield return Load("L3_Countermeasures"); L3_FloorController.SetFloor(fl); yield return Wait(.3f); foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; foreach (var s in FindObjectsByType<L3_AliceBribeInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false;
            var g = Find(n); var w = g.GetComponent<Wardrobe>(); var ip = w.InteractionPosition; Vector2 best = ip; float bd = 99; for (float x = -3; x <= 3; x += .2f) for (float y = -3; y <= 1; y += .2f) { var q = (Vector2)ip + new Vector2(x, y); var d = Vector2.Distance(q, ip); if (d < bd && Free(q)) { bd = d; best = q; } }
            Put(best); yield return Wait(.5f); bool ok = w.TryInteract(P); Log($"{n}: at {g.transform.position}, interact point {ip}, nearest free spot dist {bd:F2}, entered {ok}");
            for (int i = 0; i < 6; i++) yield return Shot($"hide_{n.Substring(n.LastIndexOf('_', n.Length - 10) + 1)}_{n.Split('_')[1]}_{i}"); yield return Wait(.6f); Log($"  hidden {P.IsHiding}"); w.TryInteract(P); yield return Wait(2f); Log($"  after exit hiding {P.IsHiding}, at {P.transform.position}, spot free {Free(P.transform.position)}");
        }
    }
    IEnumerator Doge()
    {
        yield return Load("L3_Countermeasures"); L3_FloorController.SetFloor(L3_FloorId.Downstairs); foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false;
        var br = FindFirstObjectByType<L3_CoreBridge>(); var dg = FindFirstObjectByType<L3_DogeBribeInteractable>(); Vector2 home = dg.transform.position; Put(new Vector2(-14.5f, 18f)); yield return Wait(.5f); br.TryAddItem(L3_ItemId.PremiumSausage);
        var bd = Find("Door_Backyard"); dg.StartFetchYardKey(br, bd.transform.position); float t = Time.time; bool got = false; float gt = 0; Vector2 at = home;
        while (Time.time - t < 32) { if (!got && br.HasItem(L3_ItemId.YardKey)) { got = true; gt = Time.time - t; at = dg.transform.position; yield return Shot("doge_delivered"); } yield return null; }
        Log($"Doge: key delivered {got} at {gt:F1}s near {at}; home {home}; after 32s at {(Vector2)dg.transform.position}, distance to door {Vector2.Distance(dg.transform.position, bd.transform.position):F1}"); yield return Shot("doge_after");
    }
    IEnumerator Zero()
    {
        yield return Load("L3_Countermeasures"); var br = FindFirstObjectByType<L3_CoreBridge>(); typeof(L3_CoreBridge).GetField("_remainingPartySeconds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(br, .3f); yield return Wait(1.2f); yield return Shot("L3_zero");
        Log($"L3 at zero: scene {SceneManager.GetActiveScene().name}, locked {P.MovementLocked}");
    }
    IEnumerator Books3()
    {
        yield return Load("L3_Countermeasures"); var br = FindFirstObjectByType<L3_CoreBridge>(); foreach (var c in FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Log($"L3 book {c.name} at {c.FocusPosition}");
        foreach (var c in FindObjectsByType<CollectibleInteractable>(FindObjectsSortMode.None).Take(2)) { CollectibleTracker.Add(SearchItemType.Textbook); c.gameObject.SetActive(false); }
        Log("L3 after collecting two: " + Books()); br.TriggerCaught("Test"); yield return Wait(3f); Log("L3 after caught: " + Books());
    }
    IEnumerator Ward(string sc)
    {
        yield return Load(sc); bool l3 = sc.StartsWith("L3"); if (!l3) L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = true;
        foreach (var fl in new[] { "1F", "GF" })
        {
            if (l3) L3_FloorController.SetFloor(fl == "1F" ? L3_FloorId.Upstairs : L3_FloorId.Downstairs); else L2Floors.Set(fl); yield return Wait(.4f); Physics2D.SyncTransforms();
            foreach (var w in FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(w => w.transform.root.name == fl))
            {
                var sol = w.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).ToArray(); var sr = w.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.enabled && r.sprite).OrderByDescending(r => r.bounds.size.y).FirstOrDefault();
                var vb = sr ? sr.bounds : new Bounds(w.transform.position, Vector3.one); int inside = 0, tot = 0; var a = P; var pc = a.GetComponents<Collider2D>().First(c => !c.isTrigger); var off = (Vector2)pc.bounds.center - (Vector2)a.transform.position;
                for (float x = vb.min.x + .2f; x < vb.max.x - .2f; x += .1f) for (float y = vb.min.y + .1f; y < vb.min.y + 1.2f; y += .1f) { tot++; if (Free(new Vector2(x, y) - off)) inside++; }
                Log($"{sc} {w.transform.parent?.name}/{w.name} active {w.gameObject.activeInHierarchy}: sprite x {vb.min.x:F2}..{vb.max.x:F2} y {vb.min.y:F2}..{vb.max.y:F2}; solids " + (sol.Length == 0 ? "NONE" : string.Join(" | ", sol.Select(c => $"{c.name} en {c.enabled} x {c.bounds.min.x:F2}..{c.bounds.max.x:F2} y {c.bounds.min.y:F2}..{c.bounds.max.y:F2}"))) + $"; body centre can stand inside base {inside}/{tot}");
            }
        }
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = false;
    }
    IEnumerator Push(string sc)
    {
        yield return Load(sc); bool l3 = sc.StartsWith("L3"); if (!l3) L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = true; else { foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; foreach (var s in FindObjectsByType<L3_AliceBribeInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; }
        foreach (var fl in new[] { "1F", "GF" })
        {
            if (l3) L3_FloorController.SetFloor(fl == "1F" ? L3_FloorId.Upstairs : L3_FloorId.Downstairs); else L2Floors.Set(fl); yield return Wait(.4f);
            foreach (var w in FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(w => w.transform.root.name == fl).ToArray())
            {
                Vector2 ip = w.InteractionPosition; Vector2 q = ip; while (q.y < ip.y + 4 && Free(q + Vector2.up * .05f)) q.y += .05f;
                Put(q); yield return Wait(.7f); Log($"{sc} {w.name}: can walk up {q.y - ip.y:F2} from front"); yield return Shot("push_" + sc.Substring(0, 2) + "_" + w.name.Replace("Interactable_", "").Replace("HidingSpot_", "")); 
            }
        }
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = false;
    }
    IEnumerator W2(string sc)
    {
        yield return Load(sc); bool l3 = sc.StartsWith("L3"); if (!l3) { L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = true; L2Floors.Set("1F"); } else { L3_FloorController.SetFloor(L3_FloorId.Upstairs); foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; }
        yield return Wait(.4f); var w = FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.name == "Interactable_AliceRoom_Wardrobe");
        string t = sc.Substring(0, 2); Put(w.InteractionPosition); yield return Wait(.7f); yield return Shot("w_" + t + "_0");
        Log($"{sc} alice wardrobe interact {w.InteractionPosition} enter " + w.TryInteract(FindFirstObjectByType<PlayerMovement>())); yield return Wait(.15f); yield return Shot("w_" + t + "_1"); yield return Shot("w_" + t + "_2"); yield return Wait(1.5f); yield return Shot("w_" + t + "_3");
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = false;
    }
    IEnumerator Esc(bool doors)
    {
        yield return Load("L2_House"); L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = L2DogeAI.DisabledForTests = true; L2Floors.Set("1F"); yield return Wait(.5f);
        if (doors) foreach (var d in FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (d.name.StartsWith("Door_Front")) continue; d.isLocked = false; d.SetOpen(true); }
        yield return Wait(.6f); Physics2D.SyncTransforms(); Vector2 start = P.transform.position; if (!doors) start = new Vector2(-41, 40); else start = new Vector2(-41, 40);
        const float st = .2f; var par = new Dictionary<Vector2Int, Vector2Int>(); var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero); par[Vector2Int.zero] = Vector2Int.zero; Vector2Int hit = Vector2Int.zero; int n = 0;
        while (q.Count > 0 && par.Count < 60000)
        {
            var c = q.Dequeue(); var w = start + (Vector2)c * st; if (w.x < -62 || w.x > -3 || w.y < 2 || w.y > 53) { hit = c; break; }
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var k = c + d; if (par.ContainsKey(k)) continue; if (Free(start + (Vector2)k * st)) { par[k] = c; q.Enqueue(k); } }
            if (++n % 600 == 0) yield return null;
        }
        var path = new List<Vector2>(); for (var c = hit; c != Vector2Int.zero; c = par[c]) path.Add(start + (Vector2)c * st); path.Reverse();
        Log($"L2 1F doors open {doors}: start free {Free(start)} cells {par.Count} escaped {hit != Vector2Int.zero} path " + string.Join(" ", path.Where((v, i) => i % 8 == 0).Select(v => $"({v.x:F1},{v.y:F1})")));
        if (path.Count > 0) { int i = path.FindIndex(v => v.x < -60 || v.x > -25 || v.y < 25 || v.y > 51.5f); if (i >= 0) { Put(path[i]); yield return Wait(.7f); yield return Shot("esc" + doors); } }
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = L2DogeAI.DisabledForTests = false;
    }
    HashSet<Vector2Int> reach; Vector2 rs;
    IEnumerator Flood(Vector2 start, int cap)
    {
        rs = start; reach = new HashSet<Vector2Int>{Vector2Int.zero}; var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero); int n = 0;
        while (q.Count > 0 && reach.Count < cap) { var c = q.Dequeue(); foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var k = c + d; if (reach.Contains(k)) continue; if (Free(start + (Vector2)k * .2f)) { reach.Add(k); q.Enqueue(k); } } if (++n % 600 == 0) yield return null; }
    }
    void L3Quiet() { foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; foreach (var s in FindObjectsByType<L3_AliceBribeInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; foreach (var s in FindObjectsByType<L3_SecurityCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; }
    static string Prompt() { var g = P.GetComponent<L3_PlayerAgent>(); return (string)typeof(L3_PlayerAgent).GetField("_currentPrompt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(g); }
    IEnumerator Garage()
    {
        yield return Load("L3_Countermeasures"); L3Quiet(); L3_FloorController.SetFloor(L3_FloorId.Downstairs); foreach (var d in FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (d.name.StartsWith("Door_Front")) continue; d.isLocked = false; d.SetOpen(true); } yield return Wait(.6f); Physics2D.SyncTransforms();
        yield return Flood(new Vector2(-29f, 6f), 90000); var g = Find("Pickup_Screwdriver_Garage"); Vector2 p = g.transform.position; Log($"garage pickup world {p} active {g.activeInHierarchy} reach {reach.Count}");
        var off = (Vector2)P.GetComponents<Collider2D>().First(c => !c.isTrigger).bounds.center - (Vector2)P.transform.position; var near = reach.Select(k => rs + (Vector2)k * .2f).OrderBy(v => Vector2.Distance(v + off, p)).Take(4).ToArray(); Log("player collider offset " + off + " nearest " + string.Join(" ", near.Select(v => v + " d" + Vector2.Distance(v + off, p).ToString("F2"))));
        foreach (var v in near.Take(1)) { Put(v); yield return Wait(.8f); Log("prompt there: " + Prompt()); yield return Shot("garage"); }
        for (float y = p.y + 4; y > p.y - 5; y -= .4f) { string l = $"{y:F1} "; for (float x = p.x - 6; x < p.x + 8; x += .4f) { var k = new Vector2Int(Mathf.RoundToInt((x - rs.x) / .2f), Mathf.RoundToInt((y - rs.y) / .2f)); l += Mathf.Abs(x - p.x) < .21f && Mathf.Abs(y - p.y) < .21f ? "P" : reach.Contains(k) ? "." : "#"; } Log(l); }
        foreach (var c in Physics2D.OverlapCircleAll(p, 1.5f)) Log($" col {c.transform.parent?.name}/{c.name} trig {c.isTrigger} {c.bounds.min}..{c.bounds.max}");
        foreach (var r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.bounds.Contains(new Vector3(p.x, p.y, r.bounds.center.z)))) Log($" spr {r.name} order {r.sortingOrder} {r.bounds.min}..{r.bounds.max}");
    }
    static void Take(CollectibleInteractable c) { CollectibleTracker.Add(c.ItemType, c.Amount); c.MarkCollected(); }
    static CollectibleInteractable[] All => FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    static string St() => $"count {CollectibleTracker.Count(SearchItemType.Textbook)} visible {All.Count(c => c.gameObject.activeSelf)}/{All.Length}";
    static string Ui() => string.Join(" | ", FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Select(t => t.text));
    IEnumerator V1()
    {
        yield return Load("Level1"); Log("L1 start " + St()); Take(All.First(c => c.gameObject.activeSelf));
        var recs = All.Select(c => { var r = new ResumeRecord(); ((IResumePart)c).Transfer(r); return (c.name, r); }).ToArray(); Log("L1 one taken " + St());
        L1LevelStats.RestoreTime(L1LevelStats.TimeTargetSeconds + 1); yield return Wait(3f); Log("L1 timeout -> " + SceneManager.GetActiveScene().name + " : " + Ui()); yield return Shot("l1_timeout");
        FindFirstObjectByType<HouseArrest.HUDUI.MissThePartyScreen>().PlayAgain(); yield return Wait(4f); Log($"L1 replay -> {SceneManager.GetActiveScene().name} blocked {SearchUIState.InteractionBlocked} elapsed {L1LevelStats.ElapsedSeconds:F1} " + St());
        foreach (var (n, r) in recs) { r.reading = true; ((IResumePart)All.First(c => c.name == n)).Transfer(r); } Log("L1 resume restore " + St());
    }
    IEnumerator Caught2() { var f = typeof(L2FrontDoorRoute).GetField("PlayerWasCaught", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public); ((Delegate)f.GetValue(null)).DynamicInvoke(); yield return SceneManager.LoadSceneAsync("L2_House"); yield return Wait(1.5f); }
    IEnumerator V2()
    {
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = true; yield return Load("L2_House"); Log("L2 start " + St() + " names " + string.Join(",", All.Select(c => c.transform.root.name + "/" + c.name))); Take(All.First(c => c.gameObject.activeSelf)); Log("L2 one " + St());
        yield return Caught2(); Log("L2 caught1 " + St()); Take(All.First(c => c.gameObject.activeSelf)); Log("L2 two " + St()); yield return Caught2(); Log("L2 caught2 " + St()); yield return Load("L2_House"); Log("L2 fresh " + St());
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = false;
    }
    IEnumerator V3()
    {
        yield return Load("L3_Countermeasures"); L3Quiet(); Log("L3 start " + St()); foreach (var c in All.Where(c => c.gameObject.activeSelf).Take(2).ToArray()) Take(c); Log("L3 two " + St()); FindFirstObjectByType<L3_CoreBridge>().TriggerCaught("Test"); yield return Wait(2f); Log("L3 caught " + St()); L3Quiet();
        foreach (var (n, fl, from) in new[] { ("Pickup_Sock_AliceRoom", L3_FloorId.Upstairs, new Vector2(-32.2f, 45.6f)), ("Pickup_Screwdriver_Garage", L3_FloorId.Downstairs, new Vector2(-29f, 6f)) })
        {
            L3_FloorController.SetFloor(fl); foreach (var d in FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (d.name.StartsWith("Door_Front")) continue; d.isLocked = false; d.SetOpen(true); } yield return Wait(.6f); Physics2D.SyncTransforms();
            yield return Flood(from, 60000); var g = Find(n); Vector2 p = g.transform.position; var near = reach.Select(k => rs + (Vector2)k * .2f).OrderBy(v => Vector2.Distance(v, p + new Vector2(-1.2f, .3f))).First();
            Put(near); yield return Wait(.8f); Log($"{n} at {p} active {g.activeInHierarchy} player {near} prompt '{Prompt()}'"); yield return Shot(n);
            g.GetComponent<L3_ItemPickup>().Interact(P.gameObject, FindFirstObjectByType<L3_CoreBridge>()); Log("  picked, still active " + g.activeSelf);
        }
    }
    IEnumerator Pad()
    {
        yield return Load("L3_Countermeasures"); L3_FloorController.SetFloor(L3_FloorId.Upstairs); var k = FindFirstObjectByType<L3_KeypadOverlay>(); k.Open("Parents' Safe", "1203", "Code 1203", null); yield return Wait(.3f);
        foreach (var f in typeof(L3_KeypadOverlay).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Where(f => f.FieldType == typeof(string))) Log("pad field " + f.Name + "=" + f.GetValue(k));
        var inp = typeof(L3_KeypadOverlay).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(string) && (string)f.GetValue(k) == ""); if (inp != null) inp.SetValue(k, "120"); yield return Wait(.3f); yield return Shot("pad_digits"); k.Close(); yield return Wait(.3f);
        Put(new Vector2(-32.2f, 45.6f)); yield return Wait(.6f); yield return Shot("sock_view");
    }
    IEnumerator Leak(string sc, bool up, Vector2 start)
    {
        yield return Load(sc); bool l3 = sc.StartsWith("L3"); if (l3) { L3_FloorController.SetFloor(up ? L3_FloorId.Upstairs : L3_FloorId.Downstairs); foreach (var s in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false; } else { L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = L2DogeAI.DisabledForTests = true; L2Floors.Set(up ? "1F" : "GF"); }
        yield return Wait(.5f); foreach (var d in FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (d.name.StartsWith("Door_Front")) { d.SetOpen(false); continue; } d.isLocked = false; d.SetOpen(true); } yield return Wait(.6f); Physics2D.SyncTransforms();
        var gf = SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == "GF" || g.name == "ZStairs" || g.name == "StairCorridor").SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToArray();
        bool Floor(Vector2 p) => gf.Any(m => m.HasTile(m.WorldToCell(p)));
        const float st = .2f; Log($"{sc} up {up} leak start {start} free {Free(start)}");
        var seen = new HashSet<Vector2Int>(); var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero); seen.Add(Vector2Int.zero); var leak = new List<Vector2>(); int n = 0; Vector2 mn = start, mx = start;
        while (q.Count > 0 && seen.Count < 90000)
        {
            var c = q.Dequeue(); var w = start + (Vector2)c * st; mn = Vector2.Min(mn, w); mx = Vector2.Max(mx, w); var feet = w + new Vector2(0, -1f); if (!Floor(w) && !Floor(feet)) { leak.Add(w); if (leak.Count > 4000) break; }
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var k = c + d; if (seen.Contains(k)) continue; if (Free(start + (Vector2)k * st)) { seen.Add(k); q.Enqueue(k); } }
            if (++n % 600 == 0) yield return null;
        }
        Log($"{sc} up {up}: walkable cells {seen.Count}, x {mn.x:F1}..{mx.x:F1}, y {mn.y:F1}..{mx.y:F1}, cells with no floor {leak.Count}" + (leak.Count > 0 ? $" first {leak[0]} x {leak.Min(v => v.x):F1}..{leak.Max(v => v.x):F1} y {leak.Min(v => v.y):F1}..{leak.Max(v => v.y):F1}; groups " + string.Join(" ", leak.GroupBy(v => ((int)(v.x / 4) * 4, (int)(v.y / 4) * 4)).OrderByDescending(g => g.Count()).Take(12).Select(g => g.Key + "=" + g.Count())) : ""));
        if (leak.Count > 0) { Put(leak[0]); yield return Wait(.6f); yield return Shot("leak_" + sc + up); }
        L2DadAI.DisabledForTests = L2MomAI.DisabledForTests = L2DogeAI.DisabledForTests = false;
    }
}
#endif
