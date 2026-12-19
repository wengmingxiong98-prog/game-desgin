using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Drives the team's NPC_Mom (art + animator from the character branch) in Level 2:
// cooks in the kitchen, patrols the ground floor, hears running and loud noises,
// sees with a view cone, alerts, chases, and catches the player (back to the bedroom).
public sealed class L2MomAI : MonoBehaviour, IL2Parent
{
    public enum State { Cooking, Patrol, Investigate, Alert, Chase, Catch }

    [Header("Route")]
    public Transform[] waypoints;
    public Transform cookSpot;
    public float cookTime = 6f;
    public float waitAtWaypoint = 1f;
    [Header("Speed (player: 3 walking, 1.4 sneaking)")]
    public float walkSpeed = 1.5f;
    public float chaseSpeed = 2.6f;
    // Design (08-L2 §5.3/5.5): Mom is the HEARING patrol: narrow view, large hearing radius,
    // sensitive to running. Sneaking (Shift) only makes the player silent; it never changes her view.
    [Header("Senses")]
    public float viewDistance = 4f;
    public float viewAngle = 50f;
    public float hearRunningRadius = 7f;
    public float catchDistance = .8f;
    public float alertTime = .5f;
    public float loseSightTime = 2f;
    public float investigateTime = 4f;
    public bool showViewCone = true;
    [Header("Feedback (optional)")]
    public AudioClip stepClip;
    float nextStep;
    L2Emote emote;

    // IL2Parent (Doge's barking calls the nearest parent over)
    public string Floor => floor;
    public Vector2 Position => transform.position;
    public void Summon(Vector2 point)
    {
        if (GameTestMode.NpcAggroDisabled) return;
        if (state == State.Chase || state == State.Catch || state == State.Alert) return;
        EnterInvestigate(point);
    }

    // Autoplay tests for other routes switch Mom off.
    public static bool DisabledForTests;

    public State Current => state;

    State state;
    float stateUntil;
    bool arrived;
    int waypoint;
    List<Vector2> path = new List<Vector2>();
    readonly ParentPursuit pursuit = new ParentPursuit();
    Vector2 investigatePoint, facing = Vector2.left;
    float nextLook, doorPauseUntil;
    string floor;
    Vector3 home;
    L2FrontDoorRoute player;
    Collider2D playerCollider;
    Animator animator;
    SpriteRenderer body;
    LineRenderer cone;
    Tilemap ground;

    void OnEnable()
    {
        L2FrontDoorRoute.NoiseMade += OnNoise;
        L2FrontDoorRoute.PlayerWasCaught += OnPlayerCaught;
        L2Parents.Register(this);
    }

    void OnDisable()
    {
        L2FrontDoorRoute.NoiseMade -= OnNoise;
        L2FrontDoorRoute.PlayerWasCaught -= OnPlayerCaught;
        L2Parents.Unregister(this);
    }

    void Start()
    {
        player = FindFirstObjectByType<L2FrontDoorRoute>();
        playerCollider = player != null ? player.GetComponent<Collider2D>() : null;
        animator = GetComponentInChildren<Animator>();
        emote = GetComponent<L2Emote>();
        body = GetComponentInChildren<SpriteRenderer>();
        // Same draw layer as the player's body (not its shadow), so Mom and the player sort together.
        var playerBody = player == null ? null : player.GetComponentsInChildren<SpriteRenderer>(true)
            .Where(r => r.enabled && r.name != "Shadow").OrderByDescending(r => r.name == "visual").ThenByDescending(r => r.sortingOrder).FirstOrDefault();
        if (playerBody != null && body != null) { body.sortingLayerID = playerBody.sortingLayerID; body.sortingOrder = playerBody.sortingOrder; }
        var anchor = cookSpot != null ? cookSpot : waypoints != null && waypoints.Length > 0 ? waypoints[0] : transform;
        floor = anchor.root.name;
        // Stacked floors: Mom belongs to her floor (hidden while the player is on the other one).
        if (GetComponent<L2FloorMember>() == null) gameObject.AddComponent<L2FloorMember>().floor = floor;
        ground = GameObject.Find(floor).transform.Find("Ground").GetComponent<Tilemap>();
        home = cookSpot != null ? cookSpot.position : transform.position;
        transform.position = home;
        if (showViewCone)
        {
            cone = gameObject.AddComponent<LineRenderer>();
            cone.useWorldSpace = true; cone.loop = true; cone.widthMultiplier = .05f;
            cone.material = new Material(Shader.Find("Sprites/Default"));
            if (body != null) { cone.sortingLayerID = body.sortingLayerID; cone.sortingOrder = body.sortingOrder + 1; }
        }
        waypoint = FirstPatrolPoint();
        EnterCooking();
    }

    // The first waypoint is the kitchen (where she cooks), so the walk starts at the next one.
    int FirstPatrolPoint() => waypoints != null && waypoints.Length > 1 && cookSpot != null &&
        Vector2.Distance(waypoints[0].position, cookSpot.position) < .5f ? 1 : 0;

    void Update()
    {
        if (player == null || player.IsEscaped || DisabledForTests || waypoints == null || waypoints.Length == 0)
        {
            SetSpeed(0);
            if (cone != null) cone.enabled = false;
            return;
        }
        bool aggroOff = GameTestMode.NpcAggroDisabled;
        bool sees = !aggroOff && CanSeePlayer();
        if (sees) pursuit.Observe(playerCollider.bounds.center, Time.time);

        switch (state)
        {
            case State.Cooking:
                SetSpeed(0);
                if (sees) EnterAlert();
                else if (HearsRunning()) EnterInvestigate(playerCollider.bounds.center);
                else if (Time.time >= stateUntil) StartPatrol();
                break;
            case State.Patrol:
                if (sees) { EnterAlert(); break; }
                if (HearsRunning()) { EnterInvestigate(playerCollider.bounds.center); break; }
                if (Time.time < stateUntil) { SetSpeed(0); break; }
                if (Follow(walkSpeed))
                {
                    bool kitchen = waypoint == 0 && cookSpot != null;
                    waypoint = (waypoint + 1) % waypoints.Length;
                    path = L2Grid.FindPath(ground, transform.position, waypoints[waypoint].position);
                    if (kitchen) EnterCooking(); else stateUntil = Time.time + waitAtWaypoint;
                }
                break;
            case State.Investigate:
                if (sees) { EnterAlert(); break; }
                if (HearsRunning() && Vector2.Distance(investigatePoint, playerCollider.bounds.center) > 1.5f)
                    EnterInvestigate(playerCollider.bounds.center);
                if (!arrived)
                {
                    if (Follow(walkSpeed * 1.3f)) { arrived = true; stateUntil = Time.time + investigateTime; nextLook = 0; }
                }
                else
                {
                    SetSpeed(0);
                    if (Time.time >= nextLook) { facing = -facing.x != 0 ? new Vector2(-facing.x, facing.y) : -facing; nextLook = Time.time + 1f; Face(facing); }
                    if (Time.time >= stateUntil) ResumePatrol();
                }
                break;
            case State.Alert:
                SetSpeed(0);
                Face((Vector2)playerCollider.bounds.center - (Vector2)transform.position);
                if (Time.time >= stateUntil)
                {
                    if (pursuit.ConfirmAlert(Time.time)) EnterChase();
                    else EnterInvestigate(pursuit.Target);
                }
                break;
            case State.Chase:
                Vector2 me = transform.position;
                var decision = pursuit.Decide(sees, Vector2.Distance(me, pursuit.Target), catchDistance, Time.time, loseSightTime);
                if (decision == ParentPursuit.Action.Catch) { EnterCatch(); break; }
                if (decision == ParentPursuit.Action.Chase) { path.Clear(); Move(pursuit.Target, chaseSpeed); }
                else if (decision == ParentPursuit.Action.Investigate) { animator.SetBool("IsChasing", false); EnterInvestigate(pursuit.Target); }
                else
                {
                    if (path.Count == 0) path = L2Grid.FindPath(ground, me, pursuit.Target);
                    Follow(chaseSpeed);
                }
                break;
            case State.Catch:
                SetSpeed(0);
                if (aggroOff) { ResumePatrol(); break; }
                if (Time.time >= stateUntil) player.Caught("Mom");
                break;
        }
        DrawCone(sees);
        Feedback();
    }

    void Feedback()
    {
        if (emote != null)
        {
            var want = state == State.Alert || state == State.Chase || state == State.Catch ? emote.alert
                : state == State.Investigate ? emote.question : null;
            if (want != shownEmote) { shownEmote = want; emote.Show(want); }
        }
        var sound = GetComponent<L2Sound>();
        if (sound != null && stepClip != null && animator != null && animator.GetFloat("Speed") > .1f && Time.time >= nextStep)
        {
            sound.Once(stepClip, state == State.Chase ? .9f : .6f);
            nextStep = Time.time + (state == State.Chase ? .3f : .45f);
        }
    }
    Sprite shownEmote;

    // Editor tests only: put Mom somewhere and let her stand (still watching and listening) for a while.
    public void PlaceForTest(Vector2 position, Vector2 look, float standSeconds)
    {
        transform.position = position;
        path.Clear();
        animator.SetBool("IsCooking", false);
        animator.SetBool("IsChasing", false);
        state = State.Patrol;
        stateUntil = Time.time + standSeconds;
        Face(look);
    }

    // ---- states ----
    void EnterCooking()
    {
        state = State.Cooking;
        stateUntil = Time.time + cookTime;
        facing = Vector2.left; Face(facing);
        animator.SetBool("IsChasing", false);
        animator.SetBool("IsCooking", true);
    }

    void StartPatrol()
    {
        animator.SetBool("IsCooking", false);
        state = State.Patrol;
        stateUntil = 0;
        path = L2Grid.FindPath(ground, transform.position, waypoints[waypoint].position);
    }

    void ResumePatrol()
    {
        // Return to the nearest waypoint, then carry on.
        float best = float.MaxValue;
        for (int i = 0; i < waypoints.Length; i++)
        {
            float d = ((Vector2)waypoints[i].position - (Vector2)transform.position).sqrMagnitude;
            if (d < best) { best = d; waypoint = i; }
        }
        StartPatrol();
    }

    void EnterInvestigate(Vector2 point)
    {
        animator.SetBool("IsCooking", false);
        animator.SetBool("IsChasing", false);
        if (state != State.Investigate) animator.SetTrigger("Investigate");
        state = State.Investigate;
        investigatePoint = point;
        arrived = false;
        path = L2Grid.FindPath(ground, transform.position, point);
    }

    void EnterAlert()
    {
        animator.SetBool("IsCooking", false);
        animator.SetTrigger("Alert");
        state = State.Alert;
        stateUntil = Time.time + alertTime;
    }

    void EnterChase()
    {
        state = State.Chase;
        path.Clear();
        animator.SetBool("IsChasing", true);
    }

    void EnterCatch()
    {
        state = State.Catch;
        stateUntil = Time.time + .6f;
        animator.SetBool("IsChasing", false);
        animator.SetTrigger("Catch");
    }

    void OnPlayerCaught()
    {
        transform.position = home;
        path.Clear();
        waypoint = FirstPatrolPoint();
        pursuit.Reset();
        EnterCooking();
    }

    void OnNoise(Vector2 position, string noiseFloor, float radius)
    {
        if (GameTestMode.NpcAggroDisabled) return;
        if (noiseFloor != floor || state == State.Chase || state == State.Catch) return;
        if (Vector2.Distance(transform.position, position) <= radius) EnterInvestigate(position);
    }

    // ---- senses ----
    // Once she is chasing she keeps tracking a little further; the cone shows the real range.
    float ViewRange => ParentPursuit.Range(viewDistance, state == State.Chase);

    bool HearsRunning()
    {
        if (GameTestMode.NpcAggroDisabled) return false;
        return player.CurrentFloor == floor && !player.IsHiddenAway &&
               NpcHearing.Hears(player.IsMoving && !player.IsSneaking, Vector2.Distance(transform.position, playerCollider.bounds.center), hearRunningRadius);
    }

    bool CanSeePlayer()
    {
        if (GameTestMode.NpcAggroDisabled) return false;
        if (playerCollider == null || player.CurrentFloor != floor || player.IsHiddenAway) return false;
        Vector2 origin = transform.position;
        Vector2 offset = (Vector2)playerCollider.bounds.center - origin;
        float distance = offset.magnitude;
        if (!ParentPursuit.InView(facing, offset, ViewRange, viewAngle * .5f, catchDistance)) return false;
        if (distance < .001f) return true;
        foreach (var hit in Physics2D.RaycastAll(origin, offset / distance, distance))
        {
            if (hit.collider.isTrigger || hit.collider == playerCollider || hit.transform.IsChildOf(transform)) continue;
            if (!L2Floors.CountsOn(hit.collider, floor)) continue;   // walls of the other floor don't block her view
            return false;
        }
        return true;
    }

    // ---- movement / animation ----
    bool Follow(float speed)
    {
        while (path.Count > 0 && ((Vector2)transform.position - path[0]).sqrMagnitude < .0025f) path.RemoveAt(0);
        if (path.Count == 0) { SetSpeed(0); return true; }
        if (Time.time < doorPauseUntil) { SetSpeed(0); return false; }
        // A closed door on the way: stop, open it, then carry on (she can't see through it before).
        var door = ClosedDoorBetween(transform.position, path[0], floor);
        // Walk up to the door first; open it only when she is right in front of it.
        if (door != null && Vector2.Distance(door.solidCollider.ClosestPoint(transform.position), transform.position) > .9f)
        {
            Move(door.solidCollider.ClosestPoint(transform.position), Mathf.Max(walkSpeed, .1f));
            return false;
        }
        if (door != null)
        {
            if (door.isLocked) { path.Clear(); SetSpeed(0); return true; }   // never opens the player's locked exits
            Face((Vector2)door.transform.position - (Vector2)transform.position);
            door.isOpen = true;
            door.ApplyDoorState();
            doorPauseUntil = Time.time + .6f;
            SetSpeed(0);
            return false;
        }
        Move(path[0], speed);
        return false;
    }

    static DoorController ClosedDoorBetween(Vector2 from, Vector2 to, string floor)
    {
        Vector2 offset = to - from;
        float distance = offset.magnitude + .4f;
        if (offset.sqrMagnitude < 1e-6f) return null;
        foreach (var hit in Physics2D.RaycastAll(from, offset.normalized, distance))
        {
            if (hit.collider.isTrigger) continue;
            var door = hit.collider.GetComponentInParent<DoorController>();
            if (door != null && !door.isOpen && hit.collider == door.solidCollider && L2Floors.CountsOn(door, floor)) return door;
        }
        return null;
    }

    void Move(Vector2 target, float speed)
    {
        Vector2 position = transform.position;
        Vector2 next = Vector2.MoveTowards(position, target, speed * Time.deltaTime);
        if ((next - position).sqrMagnitude > 0) Face(next - position);
        transform.position = next;
        SetSpeed(speed);
    }

    void Face(Vector2 direction)
    {
        if (direction.sqrMagnitude < 1e-6f) return;
        facing = direction.normalized;
        if (body != null && Mathf.Abs(facing.x) > .05f) body.flipX = facing.x > 0; // the art faces left
    }

    void SetSpeed(float speed) { if (animator != null) animator.SetFloat("Speed", speed); }

    void DrawCone(bool sees)
    {
        if (cone == null) return;
        cone.enabled = player.CurrentFloor == floor;
        const int segments = 10;
        float range = ViewRange;
        cone.positionCount = segments + 2;
        Vector3 origin = transform.position;
        cone.SetPosition(0, origin);
        for (int i = 0; i <= segments; i++)
        {
            float angle = -viewAngle * .5f + viewAngle * i / segments;
            cone.SetPosition(i + 1, origin + (Vector3)((Vector2)(Quaternion.Euler(0, 0, angle) * facing) * range));
        }
        var color = state == State.Chase || sees ? new Color(1, .25f, .2f, .9f)
            : state == State.Investigate || state == State.Alert ? new Color(1, .6f, .1f, .85f) : new Color(1, .9f, .3f, .6f);
        cone.startColor = cone.endColor = color;
    }

    void OnGUI()
    {
        GameUIFont.Apply(); GUI.depth = 10;
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (player == null || player.CurrentFloor != floor || DisabledForTests) return;
        var camera = Camera.main;
        if (camera == null) return;
        var pixel = camera.WorldToScreenPoint(transform.position + Vector3.up * 1.2f);
        if (pixel.z <= 0) return;
        string mark = state == State.Chase || state == State.Catch ? "Mom !" : state == State.Investigate || state == State.Alert ? "Mom ?" : "Mom";
        GUI.Label(new Rect(pixel.x - 30, Screen.height - pixel.y - 10, 60, 20), mark);
    }
}
