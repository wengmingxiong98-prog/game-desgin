using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Drives the team's NPC_Dad (art + animator from the character branch) in Level 2.
// Design (08-L2 §3/§8): Dad is the VISION patrol: wide view, weak hearing. He watches TV on the
// sofa (blind spot behind the sofa), dozes off (blind, snoring), then patrols the living room and
// goes back to the sofa. Loud noises (study window bars) and Doge's barking wake him up.
public sealed class L2DadAI : MonoBehaviour, IL2Parent
{
    public enum State { WatchTV, Doze, Patrol, Investigate, Alert, Chase, Catch }

    [Header("Route")]
    public Transform[] waypoints;
    public Transform sofaSpot;
    public Transform tv;
    public Collider2D tvBlindSpot;
    [Header("Routine (seconds)")]
    public float tvTime = 12f;
    public float dozeTime = 8f;
    public float waitAtWaypoint = .8f;
    [Header("Speed (player: 3 walking, 1.4 sneaking)")]
    public float walkSpeed = 1.4f;
    public float chaseSpeed = 2.5f;
    [Header("Senses: wide view, weak hearing")]
    public float viewDistance = 5f;
    public float viewAngle = 100f;
    public float loudNoiseRadius = 10f;   // only noises at least this loud reach him (bars: 14)
    public float catchDistance = .8f;
    public float alertTime = .5f;
    public float loseSightTime = 2f;
    public float investigateTime = 4f;
    public bool showViewCone = true;
    [Header("Feedback (optional)")]
    public AudioClip snoreClip, tvClip, stepClip;

    public static bool DisabledForTests;
    public State Current => state;

    // IL2Parent
    public string Floor => floor;
    public Vector2 Position => transform.position;
    public void Summon(Vector2 point)
    {
        if (GameTestMode.NpcAggroDisabled) return;
        if (state == State.Chase || state == State.Catch || state == State.Alert) return;
        Wake();
        EnterInvestigate(point);
    }

    State state;
    float stateUntil, nextLook, doorPauseUntil, nextStep;
    bool arrived, returning;
    int waypoint;
    List<Vector2> path = new List<Vector2>();
    readonly ParentPursuit pursuit = new ParentPursuit();
    Vector2 investigatePoint, facing = Vector2.up;
    string floor;
    L2FrontDoorRoute player;
    Collider2D playerCollider;
    Animator animator;
    SpriteRenderer body;
    Vector3 standingVisualScale, standingVisualPosition;
    Quaternion standingVisualRotation;
    LineRenderer cone;
    Tilemap ground;
    L2Emote emote;
    L2Sound sound;
    SpriteRenderer tvGlow;
    Sprite shownEmote;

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
        body = GetComponentInChildren<SpriteRenderer>();
        if (body != null)
        {
            standingVisualScale = body.transform.localScale;
            standingVisualPosition = body.transform.localPosition;
            standingVisualRotation = body.transform.localRotation;
        }
        emote = GetComponent<L2Emote>();
        sound = GetComponent<L2Sound>();
        var anchor = sofaSpot != null ? sofaSpot : waypoints != null && waypoints.Length > 0 ? waypoints[0] : transform;
        floor = anchor.root.name;
        var floorMember = GetComponent<L2FloorMember>();
        if (floorMember == null) floorMember = gameObject.AddComponent<L2FloorMember>();
        floorMember.floor = floor;
        ground = GameObject.Find(floor).transform.Find("Ground").GetComponent<Tilemap>();
        if (showViewCone)
        {
            cone = gameObject.AddComponent<LineRenderer>();
            cone.useWorldSpace = true; cone.loop = true; cone.widthMultiplier = .05f;
            cone.material = new Material(Shader.Find("Sprites/Default"));
            cone.sortingOrder = 31000;
        }
        MakeTvGlow();
        ResetRoutine();
    }

    void ResetRoutine()
    {
        if (sofaSpot != null) transform.position = sofaSpot.position;
        path.Clear();
        waypoint = 0;
        pursuit.Reset();
        animator.ResetTrigger("Investigate");
        animator.ResetTrigger("Alert");
        animator.ResetTrigger("Catch");
        animator.SetBool("IsChasing", false);
        SetSpeed(0);
        // Begin each attempt with the patrol; returning from it starts TV -> doze -> patrol.
        StartPatrol();
        ApplySeatedPose();
    }

    void Update()
    {
        if (player == null || player.IsEscaped || DisabledForTests)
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
            case State.WatchTV:
                SetSpeed(0);
                if (sees) { Wake(); EnterAlert(); }
                else if (Time.time >= stateUntil) EnterDoze();
                break;
            case State.Doze:
                SetSpeed(0);
                if (Time.time >= stateUntil) StartPatrol();
                break;
            case State.Patrol:
                if (sees) { EnterAlert(); break; }
                if (Time.time < stateUntil) { SetSpeed(0); break; }
                if (Follow(walkSpeed))
                {
                    if (returning) { EnterWatchTV(); break; }
                    waypoint++;
                    if (waypoints == null || waypoint >= waypoints.Length) { returning = true; path = L2Grid.FindPath(ground, transform.position, sofaSpot.position); }
                    else { path = L2Grid.FindPath(ground, transform.position, waypoints[waypoint].position); stateUntil = Time.time + waitAtWaypoint; }
                }
                break;
            case State.Investigate:
                if (sees) { EnterAlert(); break; }
                if (!arrived)
                {
                    if (Follow(walkSpeed * 1.3f)) { arrived = true; stateUntil = Time.time + investigateTime; nextLook = 0; }
                }
                else
                {
                    SetSpeed(0);
                    if (Time.time >= nextLook) { facing = new Vector2(-facing.x, facing.y); if (facing.sqrMagnitude < .01f) facing = Vector2.left; nextLook = Time.time + 1f; Face(facing); }
                    if (Time.time >= stateUntil) GoBackToSofa();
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
                if (decision == ParentPursuit.Action.Chase &&
                    !FirstObstacle(me, (pursuit.Target - me).normalized, Vector2.Distance(me, pursuit.Target), out _))
                {
                    path.Clear();
                    Move(pursuit.Target, chaseSpeed);
                }
                else if (decision == ParentPursuit.Action.Investigate) { animator.SetBool("IsChasing", false); EnterInvestigate(pursuit.Target); }
                else
                {
                    if (path.Count == 0) path = L2Grid.FindPath(ground, me, pursuit.Target);
                    Follow(chaseSpeed);
                }
                break;
            case State.Catch:
                SetSpeed(0);
                if (aggroOff) { StartPatrol(); break; }
                if (Time.time >= stateUntil) player.Caught("Dad");
                break;
        }
        // Match the sofa seat using the existing seated clips; preserve walking proportions.
        ApplySeatedPose();
        DrawCone(sees);
        Feedback();
    }

    void ApplySeatedPose()
    {
        if (body == null) return;
        bool sitting = state == State.WatchTV || state == State.Doze;
        var scale = standingVisualScale;
        var lean = Quaternion.Euler(0, 0, sitting ? (body.flipX ? 7f : -7f) : 0f);
        // Rotate about the hip, keeping contact with the cushion instead of orbiting the sprite centre.
        var hip = Vector3.Scale(new Vector3(.45f, -.55f, 0), scale);
        body.transform.localScale = scale;
        body.transform.localRotation = standingVisualRotation * lean;
        body.transform.localPosition = standingVisualPosition + standingVisualRotation * (hip - lean * hip)
            + (sitting ? new Vector3(.14f, 1.19f, 0f) : Vector3.zero);
    }

    // Editor tests only.
    public void PlaceForTest(Vector2 position, State resting, float seconds)
    {
        transform.position = position;
        path.Clear();
        if (resting == State.Doze) { EnterDoze(); stateUntil = Time.time + seconds; }
        else { EnterWatchTV(); stateUntil = Time.time + seconds; }
    }

    // ---- states ----
    void EnterWatchTV()
    {
        state = State.WatchTV;
        returning = false;
        waypoint = 0;
        stateUntil = Time.time + tvTime;
        SetSpeed(0);
        if (sofaSpot != null && ((Vector2)transform.position - (Vector2)sofaSpot.position).sqrMagnitude < 1f) transform.position = sofaSpot.position;
        if (tv != null) Face((Vector2)tv.position - (Vector2)transform.position);
        animator.SetBool("IsChasing", false);
        animator.SetBool("IsDozing", false);
        animator.SetBool("IsWatchingTV", true);
    }

    void EnterDoze()
    {
        state = State.Doze;
        stateUntil = Time.time + dozeTime;
        SetSpeed(0);
        // The character controller enters doze from WatchTV. Clearing this flag
        // first makes its earlier WatchTV -> Idle transition win instead.
        animator.SetBool("IsWatchingTV", true);
        animator.SetBool("IsDozing", true);
    }

    void Wake()
    {
        animator.SetBool("IsWatchingTV", false);
        animator.SetBool("IsDozing", false);
    }

    void StartPatrol()
    {
        Wake();
        state = State.Patrol;
        returning = false;
        waypoint = FirstWaypoint();
        stateUntil = 0;
        path = waypoints != null && waypoints.Length > 0 ? L2Grid.FindPath(ground, transform.position, waypoints[waypoint].position) : new List<Vector2>();
        if (path.Count == 0 && (waypoints == null || waypoints.Length == 0)) GoBackToSofa();
    }

    // The first waypoint sits on the sofa itself; start the walk at the next one.
    int FirstWaypoint() => waypoints != null && waypoints.Length > 1 && sofaSpot != null &&
        Vector2.Distance(waypoints[0].position, sofaSpot.position) < 1.5f ? 1 : 0;

    void GoBackToSofa()
    {
        animator.SetBool("IsChasing", false);
        state = State.Patrol;
        returning = true;
        stateUntil = 0;
        path = sofaSpot != null ? L2Grid.FindPath(ground, transform.position, sofaSpot.position) : new List<Vector2>();
    }

    void EnterInvestigate(Vector2 point)
    {
        Wake();
        animator.SetBool("IsChasing", false);
        if (state != State.Investigate) animator.SetTrigger("Investigate");
        state = State.Investigate;
        investigatePoint = point;
        arrived = false;
        path = L2Grid.FindPath(ground, transform.position, point);
    }

    void EnterAlert()
    {
        Wake();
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

    void OnPlayerCaught() => ResetRoutine();

    void OnNoise(Vector2 position, string noiseFloor, float radius)
    {
        if (GameTestMode.NpcAggroDisabled) return;
        if (noiseFloor != floor || radius < loudNoiseRadius || state == State.Chase || state == State.Catch) return;
        if (Vector2.Distance(transform.position, position) <= radius) { Wake(); EnterInvestigate(position); }
    }

    // ---- senses ----
    float ViewRange => ParentPursuit.Range(viewDistance, state == State.Chase);

    // The seated sprite is translated and rotated independently of the pathfinding root.
    Vector2 SightOrigin => body != null ? (Vector2)body.bounds.center : (Vector2)transform.position;
    Vector2 SightDirection => state == State.WatchTV && tv != null
        ? ((Vector2)tv.position - SightOrigin).normalized : facing;

    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
    bool FirstObstacle(Vector2 origin, Vector2 direction, float range, out float distance)
    {
        distance = range;
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.Raycast(origin, direction, filter, hits, range);
        foreach (var hit in hits)
        {
            if (hit.collider == playerCollider || hit.transform.IsChildOf(transform)) continue;
            if (!L2Floors.CountsOn(hit.collider, floor)) continue;
            // Allow leaving a seat or furniture footprint that contains the starting point.
            if (hit.fraction == 0 && hit.collider.OverlapPoint(origin)) continue;
            distance = hit.distance;
            return true;
        }
        return false;
    }

    bool CanSeePlayer()
    {
        if (GameTestMode.NpcAggroDisabled) return false;
        if (playerCollider == null || player.CurrentFloor != floor || player.IsHiddenAway) return false;
        if (state == State.Doze) return false;                                         // asleep
        Vector2 target = playerCollider.bounds.center;
        if (state == State.WatchTV && tvBlindSpot != null && tvBlindSpot.OverlapPoint(target)) return false;   // behind the sofa
        Vector2 origin = SightOrigin;
        Vector2 offset = target - origin;
        float distance = offset.magnitude;
        if (!ParentPursuit.InView(SightDirection, offset, ViewRange, viewAngle * .5f, catchDistance)) return false;
        return distance < .001f || !FirstObstacle(origin, offset / distance, distance, out _);
    }

    // ---- movement / animation (same rules as Mom: opens unlocked doors, never locked ones) ----
    bool Follow(float speed)
    {
        while (path.Count > 0 && ((Vector2)transform.position - path[0]).sqrMagnitude < .0025f) path.RemoveAt(0);
        if (path.Count == 0) { SetSpeed(0); return true; }
        if (Time.time < doorPauseUntil) { SetSpeed(0); return false; }
        var door = ClosedDoorBetween(transform.position, path[0], floor);
        if (door != null && Vector2.Distance(door.solidCollider.ClosestPoint(transform.position), transform.position) > .9f)
        {
            Move(door.solidCollider.ClosestPoint(transform.position), Mathf.Max(walkSpeed, .1f));
            return false;
        }
        if (door != null)
        {
            if (door.isLocked) { path.Clear(); SetSpeed(0); return true; }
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
        if (offset.sqrMagnitude < 1e-6f) return null;
        foreach (var hit in Physics2D.RaycastAll(from, offset.normalized, offset.magnitude + .4f))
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
        Vector2 step = next - position;
        if (step.sqrMagnitude > 0)
        {
            Face(step);
            if (FirstObstacle(position, step.normalized, step.magnitude + .01f, out _))
            {
                path.Clear();
                SetSpeed(0);
                return;
            }
        }
        transform.position = new Vector3(next.x, next.y, transform.position.z);
        SetSpeed(speed);
    }

    void Face(Vector2 direction)
    {
        if (direction.sqrMagnitude < 1e-6f) return;
        facing = direction.normalized;
        if (body != null && Mathf.Abs(facing.x) > .05f) body.flipX = facing.x > 0; // the art faces left
    }

    void SetSpeed(float speed) { if (animator != null) animator.SetFloat("Speed", speed); }

    // ---- feedback ----
    void Feedback()
    {
        if (emote != null)
        {
            var want = state == State.Alert || state == State.Chase || state == State.Catch ? emote.alert
                : state == State.Investigate ? emote.question : state == State.Doze ? emote.sleep : null;
            if (want != shownEmote) { shownEmote = want; emote.Show(want); }
        }
        if (sound != null)
        {
            if (state == State.Doze) sound.Loop(snoreClip, .8f);
            else if (state == State.WatchTV) sound.Loop(tvClip, .25f);
            else sound.Stop();
            if (stepClip != null && animator.GetFloat("Speed") > .1f && Time.time >= nextStep)
            {
                sound.Once(stepClip, state == State.Chase ? .9f : .6f);
                nextStep = Time.time + (state == State.Chase ? .3f : .5f);
            }
        }
        if (tvGlow != null)
        {
            tvGlow.enabled = state == State.WatchTV || state == State.Doze;   // the TV stays on while he naps
            if (tv != null) tvGlow.transform.position = tv.position + Vector3.down * 1.2f;
            var c = tvGlow.color; c.a = .18f + .06f * Mathf.Sin(Time.time * 7f) * Mathf.Sin(Time.time * 2.3f); tvGlow.color = c;
        }
    }

    // TV light: a soft blue-white glow drawn in code (no art asset needed).
    void MakeTvGlow()
    {
        if (tv == null) return;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - size / 2f) / (size / 2f), dy = (y - size / 2f) / (size / 2f);
                float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
        tex.Apply();
        var go = new GameObject("TV Light");
        go.transform.SetParent(transform, true);
        tvGlow = go.AddComponent<SpriteRenderer>();
        tvGlow.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size / 4f);
        tvGlow.color = new Color(.6f, .8f, 1f, .2f);
        tvGlow.sortingOrder = 30000;
        go.transform.localScale = new Vector3(1.4f, 1f, 1f) / Mathf.Max(.01f, transform.lossyScale.x);
    }

    void DrawCone(bool sees)
    {
        if (cone == null) return;
        cone.enabled = player.CurrentFloor == floor && state != State.Doze;
        if (!cone.enabled) return;
        Vector3 origin = SightOrigin;
        origin.z = transform.position.z;
        ParentVisionCone.Draw(cone, origin, SightDirection, viewAngle * .5f, ViewRange);
        // Dad's cone is blue-ish (Mom's is yellow); red when he sees the player.
        var color = state == State.Chase || sees ? new Color(1, .25f, .2f, .9f)
            : state == State.Investigate || state == State.Alert ? new Color(1, .6f, .1f, .85f) : new Color(.4f, .75f, 1f, .6f);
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
        string mark = state == State.Chase || state == State.Catch ? "Dad !" : state == State.Investigate || state == State.Alert ? "Dad ?"
            : state == State.Doze ? "Dad Zzz" : state == State.WatchTV ? "Dad (TV)" : "Dad";
        GUI.Label(new Rect(pixel.x - 40, Screen.height - pixel.y - 10, 80, 20), mark);
    }
}
