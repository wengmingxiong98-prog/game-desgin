using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Level 2 escape routes: front door (Lockpick Kit), study window (Bedsheet Rope),
// backyard (snack -> Doge -> Yard Key -> back door -> fence).
[DefaultExecutionOrder(100)] // Apply door steering after AlexMovement sets this tick's normal velocity.
[RequireComponent(typeof(AlexMovement), typeof(Rigidbody2D), typeof(Collider2D))]
public sealed class L2FrontDoorRoute : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private bool keepItemsWhenCaught = true;
    [SerializeField] private float grilleNoiseRadius = 14f;
    [SerializeField] private float doorAssistSpeed = 5f;

    private AlexMovement movement;
    private Rigidbody2D body;
    private Collider2D playerCollider;
    private L2RoutePoint[] points;
    private DoorController[] doors;
    private L2RoutePoint nearby;
    private int wardrobeHangers;
    private bool hanger, screwdriver, kit, bedsheet, rope, snack, yardKey;
    private bool frontUnlocked, grilleRemoved, dogeBribed, backUnlocked;
    private bool escaped;
    private string escapeRoute;
    private string feedback;
    private float feedbackUntil;
    private float frozenUntil;
    private Vector2 spawn;
    private string spawnFloor;
    private readonly List<UnityEngine.Tilemaps.Tilemap> floorGrounds = new List<UnityEngine.Tilemaps.Tilemap>();

    // Hooks for the characters (imported from a teammate's branch). The route never needs them.
    public static event Action<Vector2, string, float> NoiseMade;   // position, floor name, radius
    public static event Action PlayerWasCaught;                      // characters reset their patrols
    public static event Action<Action> DogeBribed;                   // call the Action when the key is handed over

    public bool IsEscaped => escaped;
    // Hidden in a wardrobe (team's AlexMovement): nobody can see, hear or catch the player.
    public bool IsHiddenAway => movement != null && movement.IsHidden;
    public string LastFeedback => feedback;
    public string ItemsText => Items();
    public string EscapeText => escapeRoute;
    public string CurrentFloor { get; private set; }
    public bool IsMoving => body != null && body.linearVelocity.sqrMagnitude > .04f;
    public bool IsSneaking
    {
        get
        {
            var keyboard = Keyboard.current;
            return keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        }
    }


    public List<L2BedroomItem> BackpackItems(){
        var result=new List<L2BedroomItem>();for(int i=0;i<(hanger?Mathf.Max(1,wardrobeHangers):0);i++)result.Add(L2BedroomItem.Hanger);
        if(kit)result.Add(L2BedroomItem.Lockpick);if(screwdriver)result.Add(L2BedroomItem.Screwdriver);if(bedsheet)result.Add(L2BedroomItem.Bedsheet);if(rope)result.Add(L2BedroomItem.Rope);if(snack)result.Add(L2BedroomItem.Snack);if(yardKey)result.Add(L2BedroomItem.YardKey);return result;
    }
    public bool TryStoreBackpackItem(L2BedroomItem item){if(item==L2BedroomItem.None||BackpackItems().Count>=4)return false;if(item!=L2BedroomItem.Hanger&&BackpackItems().Contains(item))return false;
        switch(item){case L2BedroomItem.Hanger:wardrobeHangers=(hanger?Mathf.Max(1,wardrobeHangers):0)+1;hanger=true;break;case L2BedroomItem.Lockpick:kit=true;break;case L2BedroomItem.Screwdriver:screwdriver=true;break;case L2BedroomItem.Bedsheet:bedsheet=true;break;case L2BedroomItem.Rope:rope=true;break;case L2BedroomItem.Snack:snack=true;break;case L2BedroomItem.YardKey:yardKey=true;break;default:return false;}return true;
    }
    public bool RemoveBackpackItem(L2BedroomItem item){if(!BackpackItems().Contains(item))return false;switch(item){case L2BedroomItem.Hanger:wardrobeHangers=Mathf.Max(1,wardrobeHangers)-1;hanger=wardrobeHangers>0;break;case L2BedroomItem.Lockpick:kit=false;break;case L2BedroomItem.Screwdriver:screwdriver=false;break;case L2BedroomItem.Bedsheet:bedsheet=false;break;case L2BedroomItem.Rope:rope=false;break;case L2BedroomItem.Snack:snack=false;break;case L2BedroomItem.YardKey:yardKey=false;break;}return true;}

    private void Awake()
    {
        movement = GetComponent<AlexMovement>();
        body = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();
        // Include inactive points: the Yard Key only appears after Doge is bribed.
        points = FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        doors = FindObjectsByType<DoorController>(FindObjectsSortMode.None);
        // One E handler for the whole level: route points first, then the nearest door.
        foreach (var door in doors) door.interactionHandledExternally = true;
        spawn = spawnPoint != null ? (Vector2)spawnPoint.position : body.position;
        spawnFloor = spawnPoint != null ? spawnPoint.root.name : "GF";
        CurrentFloor = spawnFloor;
        // Floors are the scene's root objects with a "Ground" tilemap (GF, 1F). Anywhere else
        // (the stair corridor) counts as "Corridor".
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            var g = root.transform.Find("Ground");
            if (g != null && root.name != "StairCorridor" && g.GetComponent<UnityEngine.Tilemaps.Tilemap>() is UnityEngine.Tilemaps.Tilemap map) floorGrounds.Add(map);
        }
    }

    private void UpdateFloor()
    {
        // Stacked floors: the stair landing triggers decide the floor.
        if (L2Floors.Current != "") { CurrentFloor = L2Floors.Current; return; }
        Vector2 p = playerCollider.bounds.center;
        foreach (var map in floorGrounds)
            if (map.HasTile(map.WorldToCell(p))) { CurrentFloor = map.transform.root.name; return; }
        if (floorGrounds.Count > 0) CurrentFloor = "Corridor";
    }

    private void Update()
    {
        if (L2WardrobeLootUI.IsOpen) return;
        var keyboard = Keyboard.current;
        if (escaped)
        {
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(gameObject.scene.name);
            return;
        }
        if (Time.time < frozenUntil) return;
        if (!movement.enabled) movement.enabled = true;
        UpdateFloor();

        nearby = null;
        float closest = float.PositiveInfinity;
        foreach (var point in points)
        {
            if (!point.IsInRange(playerCollider) || !L2Floors.CountsOn(point, CurrentFloor)) continue;
            if (point.Kind == L2RoutePoint.Action.Exit)
            {
                if (frontUnlocked && point.Door.isOpen && body.position.y > point.Door.solidCollider.transform.TransformPoint(
                    ((BoxCollider2D)point.Door.solidCollider).offset).y + .15f)
                {
                    Escape("Escaped through the front door.");
                    return;
                }
                continue;
            }
            if (point.Kind == L2RoutePoint.Action.YardExit)
            {
                Escape("Climbed over the backyard fence.");
                return;
            }
            float distance = ((Vector2)point.transform.position - body.position).sqrMagnitude;
            if (distance >= closest || !CanReach(point)) continue;
            closest = distance;
            nearby = point;
        }

        if (keyboard == null || !keyboard.eKey.wasPressedThisFrame) return;
        if (nearby != null) Interact(nearby);
        else ToggleNearestDoor();
    }

    private void ToggleNearestDoor()
    {
        DoorController best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var door in doors)
        {
            if (door == null || !L2Floors.CountsOn(door, CurrentFloor)) continue;
            bool inRange = false;
            foreach (var trigger in door.GetComponents<Collider2D>())
                if (trigger.isTrigger && trigger.enabled && trigger.Distance(playerCollider).isOverlapped) inRange = true;
            if (!inRange) continue;
            float distance = ((Vector2)door.transform.position - body.position).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = door; }
        }
        if (best == null) return;
        if (best.isLocked) { Notify("This door is locked."); return; }
        if (best.isOpen && best.solidCollider is BoxCollider2D box)
        {
            Vector2 centre = box.transform.TransformPoint(box.offset);
            Vector3 size = box.transform.TransformVector(box.size);
            var doorway = new Bounds(centre, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1));
            var player = playerCollider.bounds;
            player.extents = new Vector3(player.extents.x, player.extents.y, 1);
            if (doorway.Intersects(player)) { Notify("Step out of the doorway first."); return; }
        }
        best.TryToggleDoor();
    }

    // Steer toward an open doorway within the normal movement-speed budget.
    // Never add a Transform/Rigidbody position jump on top of AlexMovement's velocity.
    private void FixedUpdate()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || escaped || !movement.enabled) return;
        float h = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
        float v = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
        Vector2 velocity = body.linearVelocity;
        float speed = velocity.magnitude;
        if (speed < .01f) return;
        Vector2 centre = playerCollider.bounds.center;
        foreach (var door in doors)
        {
            if (door == null || !door.isOpen || !(door.solidCollider is BoxCollider2D box) || !L2Floors.CountsOn(door, CurrentFloor)) continue;
            Vector2 doorCentre = box.transform.TransformPoint(box.offset);
            Vector3 size = box.transform.TransformVector(box.size);
            bool vertical = Mathf.Abs(size.y) > Mathf.Abs(size.x);
            float cap = Mathf.Min(doorAssistSpeed, speed * .35f);
            if (vertical && h != 0 && v == 0 && Mathf.Abs(centre.x - doorCentre.x) < 1.6f && Mathf.Abs(centre.y - doorCentre.y) < 1.2f)
            {
                float correction = Mathf.Clamp((doorCentre.y - centre.y) / Time.fixedDeltaTime, -cap, cap);
                body.linearVelocity = new Vector2(velocity.x, correction).normalized * speed;
                break;
            }
            if (!vertical && v != 0 && h == 0 && Mathf.Abs(centre.y - doorCentre.y) < 1.6f && Mathf.Abs(centre.x - doorCentre.x) < Mathf.Abs(size.x) * .5f + .6f)
            {
                float correction = Mathf.Clamp((doorCentre.x - centre.x) / Time.fixedDeltaTime, -cap, cap);
                body.linearVelocity = new Vector2(correction, velocity.y).normalized * speed;
                break;
            }
        }
    }

    private bool CanReach(L2RoutePoint point)
    {
        var origin = (Vector2)playerCollider.bounds.center;
        var direction = (Vector2)point.transform.position - origin;
        foreach (var hit in Physics2D.RaycastAll(origin, direction.normalized, direction.magnitude))
        {
            if (hit.collider == playerCollider || hit.collider.isTrigger) continue;
            if (!L2Floors.CountsOn(hit.collider, CurrentFloor)) continue;   // the other (hidden) floor
            if (point.Door != null && hit.collider == point.Door.solidCollider) continue;
            return false;
        }
        return true;
    }

    private void Interact(L2RoutePoint point)
    {
        bool pickup=point.Kind==L2RoutePoint.Action.Hanger||point.Kind==L2RoutePoint.Action.Screwdriver||point.Kind==L2RoutePoint.Action.Bedsheet||point.Kind==L2RoutePoint.Action.Snack||point.Kind==L2RoutePoint.Action.YardKey;
        if(pickup && BackpackItems().Count>=4){Notify("Backpack full (4/4). Store items in the wardrobe first.");return;}

        switch (point.Kind)
        {
            case L2RoutePoint.Action.Hanger:
                hanger = true;
                point.gameObject.SetActive(false);
                Notify("Picked up the hanger.");
                break;
            case L2RoutePoint.Action.Screwdriver:
                screwdriver = true;
                point.gameObject.SetActive(false);
                Notify("Picked up the screwdriver.");
                break;
            case L2RoutePoint.Action.Bedsheet:
                bedsheet = true;
                point.gameObject.SetActive(false);
                Notify("Pulled the bedsheet off the bed.");
                break;
            case L2RoutePoint.Action.Snack:
                if (snack) { Notify("You already have a snack."); return; }
                snack = true;
                point.gameObject.SetActive(false);
                Notify("Took a snack. Doge loves these.");
                break;
            case L2RoutePoint.Action.YardKey:
                yardKey = true;
                point.gameObject.SetActive(false);
                Notify("Got the Yard Key!");
                break;
            case L2RoutePoint.Action.Craft:
                Craft();
                break;
            case L2RoutePoint.Action.Stairs:
                body.linearVelocity = Vector2.zero;
                body.position = point.Landing.position;
                transform.position = point.Landing.position;
                Physics2D.SyncTransforms();
                CurrentFloor = point.Landing.root.name;
                Notify("Changed floors.");
                break;
            case L2RoutePoint.Action.FrontDoor:
                if (frontUnlocked) return;
                if (!kit) { Notify("Front door locked. Craft a Lockpick Kit first."); return; }
                kit = false;
                frontUnlocked = true;
                OpenDoor(point.Door);
                Notify("Front door open. Walk through to escape.");
                break;
            case L2RoutePoint.Action.StudyWindow:
                StudyWindow(point);
                break;
            case L2RoutePoint.Action.BackDoor:
                BackDoor(point);
                break;
        }
    }

    private void Craft()
    {
        var made = new List<string>();
        if (bedsheet && !rope) { bedsheet = false; rope = true; made.Add("Bedsheet Rope"); }
        // The screwdriver is a tool: the kit uses the hanger, the screwdriver is kept for the window bars.
        if (hanger && screwdriver && !kit && !frontUnlocked) { RemoveBackpackItem(L2BedroomItem.Hanger); kit = true; made.Add("Lockpick Kit (screwdriver kept)"); }
        Notify(made.Count > 0 ? "Crafted: " + string.Join(" + ", made) + "."
            : "Recipes: hanger + screwdriver = Lockpick Kit,  bedsheet = Bedsheet Rope.");
    }

    private void StudyWindow(L2RoutePoint point)
    {
        if (!grilleRemoved)
        {
            if (!screwdriver) { Notify("The window has metal bars. A screwdriver could loosen them."); return; }
            grilleRemoved = true;
            if (point.StateVisual != null) point.StateVisual.SetActive(false);
            NoiseMade?.Invoke(point.transform.position, CurrentFloor, grilleNoiseRadius);
            Notify("CLANG! The bars are off, but someone may have heard that.");
            return;
        }
        if (!rope) { Notify("Too high to jump. Craft a Bedsheet Rope at your desk."); return; }
        rope = false;
        Escape("Climbed down the bedsheet rope from the study window.");
    }

    private void BackDoor(L2RoutePoint point)
    {
        if (backUnlocked) return;
        if (yardKey)
        {
            yardKey = false;
            backUnlocked = true;
            OpenDoor(point.Door);
            Notify("Back door unlocked. Climb the yard fence!");
            return;
        }
        if (dogeBribed) { Notify("The Yard Key is on the floor by the door."); return; }
        if (!snack) { Notify("Locked. Doge has the Yard Key outside. Maybe a snack would help?"); return; }
        snack = false;
        dogeBribed = true;
        Notify("You slide a snack under the back door. Doge runs off...");
        void Deliver()
        {
            var key = System.Array.Find(points, p => p != null && p.Kind == L2RoutePoint.Action.YardKey);
            if (key != null) key.gameObject.SetActive(true); else yardKey = true;
            Notify("Doge pushed the Yard Key under the back door!");
        }
        // The key is only handed over after a successful bribe. Without a Doge character yet, it arrives at once.
        if (DogeBribed != null) DogeBribed(Deliver); else Deliver();
    }

    private static void OpenDoor(DoorController door)
    {
        if (door == null) return;
        door.isLocked = false;
        door.isOpen = true;
        door.ApplyDoorState();
    }

    public void Caught(string by)
    {
        if (escaped || Time.time < frozenUntil) return;
        if (!keepItemsWhenCaught) hanger = screwdriver = kit = bedsheet = rope = snack = yardKey = false;
        body.linearVelocity = Vector2.zero;
        body.position = spawn;
        transform.position = spawn;
        Physics2D.SyncTransforms();
        CurrentFloor = spawnFloor;
        L2Floors.Set(spawnFloor);
        movement.enabled = false;
        frozenUntil = Time.time + 1.5f;
        Notify(by + " caught you! Back to your room.");
        PlayerWasCaught?.Invoke();
    }

    private void Escape(string how)
    {
        escaped = true;
        escapeRoute = how;
        movement.enabled = false;
        body.linearVelocity = Vector2.zero;
    }

    private void Notify(string message)
    {
        feedback = message;
        feedbackUntil = Time.unscaledTime + 4;
    }

    private string Prompt(L2RoutePoint.Action action) => action switch
    {
        L2RoutePoint.Action.Hanger => "E  Pick up hanger",
        L2RoutePoint.Action.Screwdriver => "E  Pick up screwdriver",
        L2RoutePoint.Action.Bedsheet => "E  Take bedsheet",
        L2RoutePoint.Action.Snack => "E  Take snack",
        L2RoutePoint.Action.YardKey => "E  Pick up Yard Key",
        L2RoutePoint.Action.Craft => "E  Craft at desk",
        L2RoutePoint.Action.Stairs => "E  Use stairs",
        L2RoutePoint.Action.FrontDoor => "E  Unlock front door",
        L2RoutePoint.Action.StudyWindow => grilleRemoved ? "E  Climb out with rope" : "E  Loosen window bars",
        L2RoutePoint.Action.BackDoor => yardKey ? "E  Unlock back door" : "E  Back door (give Doge a snack)",
        _ => ""
    };

    private static string Caption(L2RoutePoint.Action action) => action switch
    {
        L2RoutePoint.Action.Craft => "Crafting desk",
        L2RoutePoint.Action.FrontDoor => "Front door",
        L2RoutePoint.Action.StudyWindow => "Study window",
        L2RoutePoint.Action.BackDoor => "Back door",
        L2RoutePoint.Action.YardKey => "Yard Key",
        _ => action.ToString()
    };

    private string Items()
    {
        var held = new List<string>();
        if (hanger) held.Add("Hanger");
        if (screwdriver) held.Add("Screwdriver");
        if (kit) held.Add("Lockpick Kit");
        if (bedsheet) held.Add("Bedsheet");
        if (rope) held.Add("Rope");
        if (snack) held.Add("Snack");
        if (yardKey) held.Add("Yard Key");
        return held.Count == 0 ? "-" : string.Join(", ", held);
    }

    private void OnGUI()
    {
        if (L2WardrobeLootUI.IsOpen) return;
        if (escaped)
        {
            GUI.Box(new Rect(Screen.width / 2f - 170, Screen.height / 2f - 48, 340, 96),
                "LEVEL 2 COMPLETE\n" + escapeRoute + "\n\nR  Restart Level 2");
            return;
        }
        string front = frontUnlocked ? "walk out the front door" : kit ? "unlock the front door" : "hanger + screwdriver > Lockpick Kit";
        string window = grilleRemoved ? (rope ? "climb out the study window" : "craft a Bedsheet Rope") : "loosen the study window bars";
        string yard = backUnlocked ? "climb the yard fence" : yardKey ? "unlock the back door" : dogeBribed ? "pick up the Yard Key" : snack ? "bribe Doge at the back door" : "find a snack for Doge";
        GUI.Box(new Rect(12, 12, 440, 112), "LEVEL 2  /  ESCAPE THE HOUSE\nFront: " + front + "\nWindow: " + window +
            "\nYard: " + yard + "\nItems: " + Items() + "\nWASD Move   Shift Sneak   E Interact / open doors");
        var camera = Camera.main;
        foreach (var point in points)
        {
            if (camera == null || point == null || !point.isActiveAndEnabled || !L2Floors.CountsOn(point, CurrentFloor)) continue;
            if (point.Kind == L2RoutePoint.Action.Exit || point.Kind == L2RoutePoint.Action.YardExit) continue;
            if ((point.transform.position - transform.position).sqrMagnitude > 49) continue;
            var pixel = camera.WorldToScreenPoint(point.transform.position + Vector3.up * .7f);
            if (pixel.z <= 0) continue;
            string caption = point == nearby ? Prompt(point.Kind) : Caption(point.Kind);
            GUI.Box(new Rect(pixel.x - 90, Screen.height - pixel.y - 12, 180, 24), caption);
        }
        if (Time.unscaledTime < feedbackUntil)
            GUI.Box(new Rect(Screen.width / 2f - 230, Screen.height - 65, 460, 30), feedback);
    }
}
