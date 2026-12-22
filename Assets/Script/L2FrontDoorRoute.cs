using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Level 2 escape routes: front door (Lockpick Kit), study window (Bedsheet Rope),
// backyard (snack -> Doge -> Yard Key -> back door -> fence).
[DefaultExecutionOrder(100)] // Apply door steering after PlayerMovement sets this tick's normal velocity.
[RequireComponent(typeof(PlayerMovement), typeof(Rigidbody2D), typeof(Collider2D))]
public sealed class L2FrontDoorRoute : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Position(this);
        d.Field(nameof(frontUnlocked), ref frontUnlocked);
        d.Field(nameof(grilleRemoved), ref grilleRemoved);
        d.Field(nameof(dogeBribed), ref dogeBribed);
        d.Field(nameof(backUnlocked), ref backUnlocked);
        d.Field(nameof(wardrobeHangers), ref wardrobeHangers);
        d.Field(nameof(lockTrickUsed), ref lockTrickUsed);
        if (d.reading) CurrentFloor = L2Floors.Current;
    }

    // Alex's passive Lock Trick: one basic lock per level opens without a Lockpick (same rule as Level 3).
    // A catch reloads the scene, so a used trick is carried into that reload; a fresh start gets it back.
    private bool lockTrickUsed;
    private static bool carryLockTrickUsed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCarriedLockTrick() { carryLockTrickUsed = false; }
    public bool LockTrickUsed => lockTrickUsed;
    private bool CanUseLockTrick => CharacterRules.HasPranksterTrait && !lockTrickUsed;
    private bool HasBasicLockpick => Inventory != null && Inventory.HasLockpick;

    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float grilleNoiseRadius = 14f;
    [SerializeField] private float doorAssistSpeed = 5f;

    private PlayerMovement movement;
    private Rigidbody2D body;
    private Collider2D playerCollider;
    private L2RoutePoint[] points;
    private DoorController[] doors;
    private L2RoutePoint nearby;
    private SearchContainer[] containers;
    private L2BedroomWardrobeInput[] wardrobes;
    internal string HudAction { get; private set; }
    internal string HudKey { get; private set; }
    private int wardrobeHangers;
    private PlayerBackpack inventory;
    private PlayerBackpack Inventory => inventory != null ? inventory : inventory = GetComponent<PlayerBackpack>();
    private bool Has(SearchItemType t) => GameTestMode.AllConditionsTrue || (Inventory != null && Inventory.HasItem(t));
    private void SetItem(SearchItemType t, bool value) { if(value) { if(!Has(t)) Inventory.TryAddItem(t); } else Inventory.ConsumeItem(t); }
    private bool hanger { get => Has(SearchItemType.Hanger); set => SetItem(SearchItemType.Hanger, value); }
    private bool screwdriver { get => Has(SearchItemType.Screwdriver); set => SetItem(SearchItemType.Screwdriver, value); }
    private bool kit { get => Has(SearchItemType.LockpickKit); set => SetItem(SearchItemType.LockpickKit, value); }
    private bool bedsheet { get => Has(SearchItemType.Bedsheet); set => SetItem(SearchItemType.Bedsheet, value); }
    private bool rope { get => Has(SearchItemType.BedsheetRope); set => SetItem(SearchItemType.BedsheetRope, value); }
    private bool snack { get => Has(SearchItemType.Snack); set => SetItem(SearchItemType.Snack, value); }
    private bool yardKey { get => Has(SearchItemType.YardKey); set => SetItem(SearchItemType.YardKey, value); }
    private bool frontUnlocked, grilleRemoved, dogeBribed, backUnlocked;
    private bool escaped;
    private string escapeRoute;
    private string feedback;
    private float frozenUntil;
    private string spawnFloor;
    private readonly List<UnityEngine.Tilemaps.Tilemap> floorGrounds = new List<UnityEngine.Tilemaps.Tilemap>();

    // Hooks for the characters (imported from a teammate's branch). The route never needs them.
    public static event Action<Vector2, string, float> NoiseMade;   // position, floor name, radius
    public static event Action PlayerWasCaught;                      // characters reset their patrols
    public static event Action<Action> DogeBribed;                   // call the Action when the key is handed over

    public bool IsEscaped => escaped;
    internal bool CanShowParentWarning => movement != null && movement.isActiveAndEnabled;
    public bool FrontDoorUnlocked => frontUnlocked;
    public bool BackDoorUnlocked => backUnlocked;
    public void SetRouteDoorsForTest(bool front, bool back) { frontUnlocked = front; backUnlocked = back; }
    // Hidden in a wardrobe (team's PlayerMovement): nobody can see, hear or catch the player.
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


    public List<L2BedroomItem> BackpackItems() {
        var result = new List<L2BedroomItem>();
        for(int i=0;i<Inventory.Capacity;i++) { var t=L2SharedItems.FromShared(Inventory.GetSlot(i)); if(t!=L2BedroomItem.None) result.Add(t); }
        return result;
    }
    public bool TryStoreBackpackItem(L2BedroomItem item) => Inventory.TryAddItem(L2SharedItems.ToShared(item));
    public bool RemoveBackpackItem(L2BedroomItem item) => Inventory.ConsumeItem(L2SharedItems.ToShared(item));

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        lockTrickUsed = carryLockTrickUsed;
        carryLockTrickUsed = false;
        inventory = GetComponent<PlayerBackpack>();
        if(inventory == null) inventory = gameObject.AddComponent<PlayerBackpack>();
        SearchUIState.InteractionBlocked = false;
        body = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();
        // Include inactive points: the Yard Key only appears after Doge is bribed.
        points = FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        doors = FindObjectsByType<DoorController>(FindObjectsSortMode.None);
        containers = FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        wardrobes = FindObjectsByType<L2BedroomWardrobeInput>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        // One E handler for the whole level: route points first, then the nearest door.
        foreach (var door in doors) door.interactionHandledExternally = true;
        spawnFloor = spawnPoint != null ? spawnPoint.root.name : "1F";
        CurrentFloor = spawnFloor;
        // Floors are the scene's root objects with a "Ground" tilemap (1F, GF). Anywhere else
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
        HudAction = null;
        HudKey = "E";
        if (escaped || SearchUIState.HasOpenModal || SearchUIState.InteractionBlocked || L2LevelCompletePanel.Completed) return;
        if (movement.IsHiding)
        {
            foreach (var input in wardrobes)
                if (input != null && input.isActiveAndEnabled && input.GetComponent<Wardrobe>().IsOccupied)
                {
                    HudKey = "F";
                    HudAction = "Leave wardrobe";
                    break;
                }
            return;
        }
        var keyboard = Keyboard.current;
        if (Time.time < frozenUntil || movement.MovementLocked) return;
        if (!movement.enabled) movement.enabled = true;
        UpdateFloor();

        nearby = null;
        float closest = float.PositiveInfinity;
        foreach (var point in points)
        {
            if (point.GetComponent<SearchContainer>() != null || !point.IsInRange(playerCollider) || !L2Floors.CountsOn(point, CurrentFloor)) continue;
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
            float distance = ((Vector2)point.transform.position - body.position).sqrMagnitude;
            if (distance >= closest || !CanReach(point)) continue;
            closest = distance;
            nearby = point;
        }

        // SearchContainer handles E before this route runs. Mirror its range and floor filter.
        var door = nearby == null ? NearestDoor() : null;
        HudAction = NearbySearch();
        if (HudAction == null && nearby != null) HudAction = RouteAction(nearby.Kind);
        if (HudAction == null && door != null)
            HudAction = door.UnavailableInLevel2 ? "Not open in this level" :
                !GameTestMode.AllConditionsTrue && door.isLocked ? "Door locked" :
                !GameTestMode.AllConditionsTrue && door.needsLockpick ? (!HasBasicLockpick && CanUseLockTrick ? "Use Lock Trick" : "Pick lock") : door.isOpen ? "Close door" : "Open door";
        if (!SearchUIState.InteractPressed || SearchUIState.IsInteractionUsedThisFrame) return;
        SearchUIState.MarkInteractionUsed();
        if (nearby != null) Interact(nearby);
        else ToggleNearestDoor(door);
    }

    private string NearbySearch()
    {
        SearchContainer best = null;
        float nearest = float.PositiveInfinity;
        foreach (var box in containers)
        {
            if (box == null || !box.isActiveAndEnabled || !SearchUIState.Allows(box) || !L2Floors.CountsOn(box, CurrentFloor)) continue;
            float distance = ((Vector2)transform.position - box.InteractionPoint).sqrMagnitude;
            if (distance > box.InteractionRange * box.InteractionRange || distance >= nearest) continue;
            nearest = distance;
            best = box;
        }
        if (best == null) return null;
        if (best.TryGetComponent<L2BedroomWardrobeInput>(out var input) && input.isActiveAndEnabled && input.CanUseWardrobe())
            return best.GetComponent<Wardrobe>().IsOpen ? "Search / F Hide" : "Search / F Open";
        return "Search " + best.ContainerName;
    }

    private string RouteAction(L2RoutePoint.Action action) => action switch
    {
        L2RoutePoint.Action.Hanger => "Pick up Hanger",
        L2RoutePoint.Action.Screwdriver => "Pick up Screwdriver",
        L2RoutePoint.Action.Bedsheet => "Take Bedsheet",
        L2RoutePoint.Action.Snack => "Take Snack",
        L2RoutePoint.Action.YardKey => "Pick up Yard Key",
        L2RoutePoint.Action.Craft => "Craft",
        L2RoutePoint.Action.Stairs => "Use stairs",
        L2RoutePoint.Action.FrontDoor => frontUnlocked ? null : "Unlock front door",
        L2RoutePoint.Action.StudyWindow => grilleRemoved ? "Escape with rope" : "Remove window bars",
        L2RoutePoint.Action.BackDoor => backUnlocked ? null : yardKey ? "Unlock back door" : dogeBribed ? "Check the key" : "Feed Doge",
        L2RoutePoint.Action.YardExit => "Open garden gate",
        _ => null
    };

    private DoorController NearestDoor()
    {
        DoorController best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var door in doors)
        {
            if (door == null || !door.isActiveAndEnabled || !L2Floors.CountsOn(door, CurrentFloor)) continue;
            bool inRange = false;
            foreach (var trigger in door.GetComponents<Collider2D>())
                if (trigger.isTrigger && trigger.enabled && trigger.Distance(playerCollider).isOverlapped) inRange = true;
            if (!inRange) continue;
            float distance = ((Vector2)door.transform.position - body.position).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = door; }
        }
        return best;
    }

    private void ToggleNearestDoor(DoorController best)
    {
        if (best == null) return;
        movement.PlayInteract();
        if (best.UnavailableInLevel2) { Notify("Not open in this level."); return; }
        if (!GameTestMode.AllConditionsTrue)
        {
            if (best.isLocked) { Notify("This door is locked."); return; }
            if (best.needsLockpick)
            {
                // Player-only lock: one Simple Lockpick (hanger, crafted) opens it for good and is used up.
                // Without one, Alex's Lock Trick opens a single basic lock for free.
                if (HasBasicLockpick)
                {
                    Inventory.ConsumeLockpick();
                    Notify("Door unlocked! The Lockpick was used up. This door stays unlocked.");
                }
                else if (CanUseLockTrick)
                {
                    lockTrickUsed = true;
                    Notify("Lock Trick used: basic lock opened for free! (0 left)");
                }
                else { Notify("Door locked. Craft a Lockpick from a Hanger."); return; }
                best.needsLockpick = false;
            }
        }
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
    // Never add a Transform/Rigidbody position jump on top of PlayerMovement's velocity.
    private void FixedUpdate()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || escaped || !movement.enabled || movement.MovementLocked || movement.IsHiding) return;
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
        if (GameTestMode.AllConditionsTrue) return true;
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
        movement.PlayInteract();
        bool pickup=point.Kind==L2RoutePoint.Action.Hanger||point.Kind==L2RoutePoint.Action.Screwdriver||point.Kind==L2RoutePoint.Action.Bedsheet||point.Kind==L2RoutePoint.Action.Snack||point.Kind==L2RoutePoint.Action.YardKey;
        if(pickup && !GameTestMode.AllConditionsTrue && Inventory.IsFull){Notify("Backpack full. Store something first.");return;}

        switch (point.Kind)
        {
            case L2RoutePoint.Action.YardExit:
                if (!backUnlocked && !GameTestMode.AllConditionsTrue) { Notify("Unlock the back door first."); return; }
                StartCoroutine(LeaveThroughGate(point.GetComponent<L2WoodenGate>()));
                return;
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
                if (snack && !GameTestMode.AllConditionsTrue) { Notify("You already have a snack."); return; }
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
        if(CraftingUI.Instance != null) CraftingUI.Instance.Open(movement, Inventory);
    }

    private void StudyWindow(L2RoutePoint point)
    {
        if (!grilleRemoved)
        {
            if (!screwdriver) { Notify("The window has metal bars. A screwdriver could loosen them."); return; }
            grilleRemoved = true;
            PlayWindowBreak(point);
            if (point.StateVisual != null) point.StateVisual.SetActive(false);
            NoiseMade?.Invoke(point.transform.position, CurrentFloor, grilleNoiseRadius);
            Notify("CLANG! The bars are off, but someone may have heard that.");
            return;
        }
        if (!rope) { Notify("Too high to jump. Craft a Bedsheet Rope at your desk."); return; }
        rope = false;
        Escape("Climbed down the bedsheet rope from the study window.");
    }

    private static void PlayWindowBreak(L2RoutePoint point)
    {
        float volume = HouseArrest.MenuUI.SettingsScreen.SfxVolume;
        if (volume <= 0) return;
        var clip = Resources.Load<AudioClip>("GameplaySfx/window_break");
        if (clip == null) return;

        var source = point.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.clip = clip;
        source.volume = volume;
        source.Play();
        Destroy(source, clip.length);
    }

    private void BackDoor(L2RoutePoint point)
    {
        if (backUnlocked) return;
        if (yardKey)
        {
            yardKey = false;
            backUnlocked = true;
            OpenDoor(point.Door);
            Notify("Back door unlocked. Open the southeast garden gate!");
            return;
        }
        if (dogeBribed) { Notify("The Yard Key is on the floor by the door."); return; }
        if (!snack) { Notify("Locked. Doge has the Yard Key outside. Maybe a snack would help?"); return; }
        snack = false;
        dogeBribed = true;
        Notify("You slide a snack under the back door. Doge runs off...");
        if (DogeBribed != null) DogeBribed(DeliverKey); else DeliverKey();
    }

    internal void DeliverKey()
    {
        var key = System.Array.Find(points, p => p != null && p.Kind == L2RoutePoint.Action.YardKey);
        if (key != null) key.gameObject.SetActive(true); else yardKey = true;
        Notify("Doge pushed the Yard Key under the back door!");
    }

    private static void OpenDoor(DoorController door)
    {
        if (door == null) return;
        door.isLocked = false;
        door.SetOpen(true);
    }

    private System.Collections.IEnumerator LeaveThroughGate(L2WoodenGate gate)
    {
        SearchUIState.InteractionBlocked = true;
        frozenUntil = float.PositiveInfinity;
        movement.enabled = false;
        body.linearVelocity = Vector2.zero;
        yield return gate.SwingOpen();
        Escape("Escaped through the wooden garden gate.");
    }

    public void Caught(string by)
    {
        if (escaped || Time.time < frozenUntil) return;

        SearchContainerUI.Instance?.Close();
        CraftingUI.Instance?.Close();
        SearchUIState.InteractionBlocked = true;
        movement.enabled = false;
        body.linearVelocity = Vector2.zero;
        frozenUntil = float.PositiveInfinity;
        Notify(by + " caught you! Restarting Level 2...");
        PlayerWasCaught?.Invoke();
        if (LevelHUDBridge.Instance != null && LevelHUDBridge.Instance.IsGameOver) return;   // last chance: Game Over screen instead
        StartCoroutine(RestartAfterCatch());
    }

    private System.Collections.IEnumerator RestartAfterCatch()
    {
        yield return new WaitForSecondsRealtime(1.5f);
        carryLockTrickUsed = lockTrickUsed;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    private void Escape(string how)
    {
        SearchContainerUI.Instance?.Close(); CraftingUI.Instance?.Close();
        SearchUIState.InteractionBlocked = true;
        escaped = true;
        escapeRoute = how;
        movement.enabled = false;
        body.linearVelocity = Vector2.zero;
        L2LevelCompletePanel.Complete(how);   // stars + 继续 / 重玩 / 退出, like Level 1
    }

    private void Notify(string message)
    {
        feedback = message;
        LevelHUDBridge.Instance?.Notify(message, 3f);
    }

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
}
