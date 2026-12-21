using System.Collections.Generic;
using UnityEngine;

// Drives the team's NPC_Dad (art + animator from the character branch) in Level 2.
// Design (08-L2 §3/§8): Dad is the VISION patrol: wide view, weak hearing. He watches TV on the
// sofa (blind spot behind the sofa), dozes off (blind, snoring), then patrols the living room and
// goes back to the sofa. Loud noises (study window bars) and Doge's barking wake him up.
public sealed class L2DadAI : MonoBehaviour, IL2Parent, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Position(this);
        d.Field(nameof(state), ref state);
        d.Clock(nameof(stateUntil), ref stateUntil);
        d.Clock(nameof(nextLook), ref nextLook);
        d.Field(nameof(arrived), ref arrived);
        d.Field(nameof(waypoint), ref waypoint);
        d.Clock(nameof(searchDeadline), ref searchDeadline);
        d.Clock(nameof(stalledSince), ref stalledSince);
        d.Field(nameof(searchAnchor), ref searchAnchor);
        d.Field(nameof(investigatePoint), ref investigatePoint);
        d.Field(nameof(facing), ref facing);
        d.Point(nameof(destination), ref destination);
        d.Field(nameof(returning), ref returning);
        pursuit.Transfer(d);
        if (!d.reading || animator == null) return;
        if (state == State.WatchTV || state == State.Doze) TrySitOnSofa();
        Face(facing);
        animator.SetBool("IsChasing", state == State.Chase);
        animator.SetBool("IsWatchingTV", state == State.WatchTV || state == State.Doze);
        animator.SetBool("IsDozing", state == State.Doze);
        ApplySeatedPose();
    }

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
    public float chaseSpeed = 2.2f;
    [Header("Senses: wide view, weak hearing")]
    public float viewDistance = 5f;
    public float viewAngle = 100f;
    public float loudNoiseRadius = 10f;   // only noises at least this loud reach him (bars: 14)
    public float catchDistance = .8f;
    public float alertTime = .5f;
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
    float stateUntil, nextLook, nextStep;
    bool arrived, returning;
    int waypoint;
    Vector2? destination;
    float searchDeadline, stalledSince;
    Vector2 searchAnchor;
    Transform tvWalls;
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
    ParentMotor2D motor;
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
        motor?.Stop();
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
        tvWalls = anchor.root.Find("DadTVRoom/AirWall_DadTVRoom");
        var floorMember = GetComponent<L2FloorMember>();
        if (floorMember == null) floorMember = gameObject.AddComponent<L2FloorMember>();
        floorMember.floor = floor;
        // Player-width body on the player's feet line (L2ParentBody), on the capsule authored on the root like the player's.
        motor = new ParentMotor2D(gameObject, floor, L2ParentBody.Size, L2ParentBody.Offset, GetComponent<CapsuleCollider2D>());
        motor.SearchBudget = 6000;   // whole-floor routes (noise / chase outside the home room)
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
        if (sofaSpot != null) motor.Reset(sofaSpot.position, false);   // sit on the sofa itself
        destination = null;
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

    void FixedUpdate()
    {
        if (motor != null && !DisabledForTests) motor.Tick();
    }

    void Update()
    {
        motor.Stop();
        if (player == null || player.IsEscaped || DisabledForTests)
        {
            ParentDetectionWarning.Report(this, false);
            SetSpeed(0);
            if (cone != null) cone.enabled = false;
            return;
        }
        bool aggroOff = GameTestMode.NpcAggroDisabled;
        bool sees = !aggroOff && CanSeePlayer();
        ParentDetectionWarning.Report(this, sees && player.CanShowParentWarning);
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
                    if (waypoints == null || waypoint >= waypoints.Length) GoBackToSofa();
                    else { destination = waypoints[waypoint].position; stateUntil = Time.time + waitAtWaypoint; }
                }
                break;
            case State.Investigate:
                if (sees) { EnterAlert(); break; }
                if (Vector2.Distance(transform.position, searchAnchor) > .25f)
                {
                    searchAnchor = transform.position;
                    stalledSince = Time.time;
                }
                if (Time.time >= searchDeadline || (!arrived && Time.time - stalledSince >= 2.5f))
                {
                    pursuit.Reset();
                    GoBackToSofa();
                    break;
                }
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
                if (!sees) { ResumeRoute(); break; }
                SetSpeed(0);
                Face((Vector2)playerCollider.bounds.center - (Vector2)transform.position);
                if (Time.time >= stateUntil) EnterChase();
                break;
            case State.Chase:
                if (!sees) { ResumeRoute(); break; }
                if (Vector2.Distance(transform.position, pursuit.Target) < catchDistance ||
                    motor.Touching(playerCollider, .2f))
                {
                    EnterCatch();
                    break;
                }
                destination = pursuit.Target;
                Follow(chaseSpeed);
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
            + (sitting ? new Vector3(-.19f, .23f, 0f) : Vector3.zero);
    }

    // Editor tests only.
    public void PlaceForTest(Vector2 position, State resting, float seconds)
    {
        motor.Reset(position);
        destination = null;
        if (resting == State.Doze) { EnterDoze(); stateUntil = Time.time + seconds; }
        else { EnterWatchTV(); stateUntil = Time.time + seconds; }
    }

    // ---- states ----
    bool NearSofa => sofaSpot != null &&
        ((Vector2)(transform.position - sofaSpot.position)).sqrMagnitude < 4f;

    bool TrySitOnSofa()
    {
        // The seat is inside the furniture footprint. Only snap from beside it.
        if (!NearSofa)
        {
            GoBackToSofa();
            return false;
        }
        motor.Reset(sofaSpot.position, false);
        destination = null;
        return true;
    }

    void EnterWatchTV()
    {
        if (!TrySitOnSofa()) return;
        state = State.WatchTV;
        returning = false;
        waypoint = 0;
        stateUntil = Time.time + tvTime;
        SetSpeed(0);
        if (tv != null) Face((Vector2)tv.position - (Vector2)transform.position);
        animator.SetBool("IsChasing", false);
        animator.SetBool("IsDozing", false);
        animator.SetBool("IsWatchingTV", true);
    }

    void EnterDoze()
    {
        if (!TrySitOnSofa()) return;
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

    // Losing sight ends a pursuit immediately. Noise investigations are separate.
    void ResumeRoute()
    {
        pursuit.Reset();
        animator.ResetTrigger("Alert");
        animator.SetBool("IsChasing", false);
        if (!returning && waypoints != null)
        {
            waypoint = Mathf.Max(FirstWaypoint(), waypoint);
            while (waypoint < waypoints.Length &&
                   (waypoints[waypoint] == null ||
                    Vector2.Distance(transform.position, waypoints[waypoint].position) < 1f))
                waypoint++;
            if (waypoint < waypoints.Length)
            {
                state = State.Patrol;
                stateUntil = 0;
                destination = waypoints[waypoint].position;
                Follow(walkSpeed);
                return;
            }
        }
        GoBackToSofa();
        Follow(walkSpeed);
    }

    void StartPatrol()
    {
        Wake();
        state = State.Patrol;
        returning = false;
        waypoint = FirstWaypoint();
        stateUntil = 0;
        destination = waypoints != null && waypoints.Length > 0 ? waypoints[waypoint].position : (Vector2?)null;
        if (waypoints == null || waypoints.Length == 0) GoBackToSofa();
    }

    // The first waypoint sits on the sofa itself; start the walk at the next one.
    int FirstWaypoint() => waypoints != null && waypoints.Length > 1 && sofaSpot != null &&
        Vector2.Distance(waypoints[0].position, sofaSpot.position) < 1.5f ? 1 : 0;

    void GoBackToSofa()
    {
        Wake();
        animator.SetBool("IsChasing", false);
        state = State.Patrol;
        returning = true;
        stateUntil = 0;
        destination = sofaSpot != null ? sofaSpot.position : (Vector2?)null;
    }

    void EnterInvestigate(Vector2 point)
    {
        // A blocked destination or repeated noise must not extend the same search indefinitely.
        if (state != State.Investigate)
        {
            searchAnchor = transform.position;
            stalledSince = Time.time;
            searchDeadline = Time.time + investigateTime + Mathf.Clamp(
                Vector2.Distance(searchAnchor, point) / Mathf.Max(.1f, walkSpeed), 2f, 10f);
        }
        else if ((point - investigatePoint).sqrMagnitude < .25f) return;
        Wake();
        animator.SetBool("IsChasing", false);
        if (state != State.Investigate) animator.SetTrigger("Investigate");
        state = State.Investigate;
        investigatePoint = point;
        arrived = false;
        destination = point;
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
        destination = null;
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
    bool SightBlocked(Vector2 origin, Vector2 direction, float range)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.Raycast(origin, direction, filter, hits, range);
        foreach (var hit in hits)
        {
            if (hit.collider == playerCollider || hit.transform.IsChildOf(transform)) continue;
            if (!L2Floors.CountsOn(hit.collider, floor)) continue;
            // Allow leaving a seat or furniture footprint that contains the starting point.
            if (hit.fraction == 0 && hit.collider.OverlapPoint(origin)) continue;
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
        return distance < .001f || !SightBlocked(origin, offset / distance, distance);
    }

    // ---- movement / animation (same rules as Mom: opens unlocked doors, never locked ones) ----
    bool Follow(float speed)
    {
        Vector2 here = transform.position;
        Vector2 target = destination ?? here;
        bool crossing = false;
        if (tvWalls != null && destination.HasValue)
        {
            // AirWall_DadTVRoom has a single opening at local x=-6, y=0..3.
            Vector2 centre = (Vector2)tvWalls.TransformPoint(new Vector3(-6f, 1.5f)) - L2ParentBody.Offset;
            float side = target.x < centre.x ? -1f : 1f;
            float progress = (here.x - centre.x) * side;
            Vector2 inside = tvWalls.InverseTransformPoint(here);
            Vector2 goal = tvWalls.InverseTransformPoint(target);
            bool InRoom(Vector2 p) => p.x >= -14 && p.x < -6 && p.y >= -2 && p.y <= 5;
            if ((InRoom(inside) || InRoom(goal) || (progress >= 0 && Mathf.Abs(here.y - centre.y) < .35f)) && progress < .65f &&
                (progress < 0 || Mathf.Abs(here.y - centre.y) < .35f) &&
                (target.x - centre.x) * side > .65f)
            {
                // Align on the approach side, then clear the jamb before turning.
                bool approach = progress < -.65f && Mathf.Abs(here.y - centre.y) > .14f;
                target = centre + Vector2.right * side * (approach ? -.85f : .85f);
                crossing = true;
            }
        }
        bool reached = motor.Seek(target, speed, .1f);
        // A blocked patrol point can be skipped, but a blocked return must keep retrying.
        bool headingHome = state == State.Patrol && returning;
        bool skipBlocked = motor.Blocked && state != State.Chase;
        if ((!headingHome || NearSofa) && (!destination.HasValue || (!crossing && (reached || skipBlocked))))
        {
            motor.Stop();
            SetSpeed(0);
            return true;
        }
        if (motor.Direction != Vector2.zero) Face(motor.Direction);
        SetSpeed(motor.Direction == Vector2.zero ? 0 : speed);
        return false;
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
