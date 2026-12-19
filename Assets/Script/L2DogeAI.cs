using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Drives the team's NPC_Doge (art + animator from the character branch) in Level 2.
// Design (08-L2 §3/§8): Doge is the NOISE ALARM and the bribe helper. He wanders in the yard;
// running nearby makes him spot the player and bark, which calls the nearest parent over.
// A snack at the back door bribes him: he fetches the Yard Key from his dog house (Walk + key at
// the mouth, no extra animation) and slides it under the back door. Once bribed he stays quiet.
public sealed class L2DogeAI : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Position(this);
        d.Field(nameof(state), ref state);
        d.Clock(nameof(stateUntil), ref stateUntil);
        d.Clock(nameof(lastHeard), ref lastHeard);
        d.Clock(nameof(nextSummon), ref nextSummon);
        d.Clock(nameof(nextBark), ref nextBark);
        d.Field(nameof(bribed), ref bribed);
        d.Field(nameof(path), ref path);
        if (d.reading && (state == State.Fetch || state == State.Bring))
        {
            var route = FindFirstObjectByType<L2FrontDoorRoute>();
            if (route != null) deliver = route.DeliverKey;
            if (keyInMouth != null) keyInMouth.enabled = state == State.Bring && carriedKey != null;
        }
    }

    public enum State { Wander, Spot, Bark, Fetch, Bring, Happy }

    [Header("Places")]
    public Collider2D dogZone;
    public Transform dogHouse;
    public Transform bribeSpot;
    [Header("Behaviour")]
    public float walkSpeed = 1.1f;
    public float runSpeed = 2.4f;
    public float hearRunningRadius = 6f;
    public float spotTime = DogeReaction.SpotSeconds;
    readonly DogeReaction reaction = new DogeReaction();
    public float barkQuietTime = 2.5f;     // stops barking after this long without running nearby
    public float summonEvery = 4f;
    [Header("Feedback (optional)")]
    public Sprite carriedKey;
    public AudioClip barkClip;

    public static bool DisabledForTests;
    public State Current => state;
    public bool Bribed => bribed;

    State state;
    float stateUntil, lastHeard, nextSummon, nextBark;
    bool bribed;
    Action deliver;
    List<Vector2> path = new List<Vector2>();
    string floor;
    L2FrontDoorRoute player;
    Collider2D playerCollider;
    Animator animator;
    SpriteRenderer body, keyInMouth;
    Tilemap ground;
    L2Emote emote;
    L2Sound sound;

    void OnEnable() { L2FrontDoorRoute.DogeBribed += OnBribed; L2FrontDoorRoute.PlayerWasCaught += OnCaught; }
    void OnDisable() { L2FrontDoorRoute.DogeBribed -= OnBribed; L2FrontDoorRoute.PlayerWasCaught -= OnCaught; }

    void Start()
    {
        player = FindFirstObjectByType<L2FrontDoorRoute>();
        playerCollider = player != null ? player.GetComponent<Collider2D>() : null;
        animator = GetComponentInChildren<Animator>();
        body = GetComponentInChildren<SpriteRenderer>();
        emote = GetComponent<L2Emote>();
        sound = GetComponent<L2Sound>();
        if (emote == null) emote = null;   // Unity's "missing component" is not a real null; ?. needs a real one
        if (sound == null) sound = null;
        var anchor = dogHouse != null ? dogHouse : transform;
        floor = anchor.root.name;
        if (GetComponent<L2FloorMember>() == null) gameObject.AddComponent<L2FloorMember>().floor = floor;
        ground = GameObject.Find(floor).transform.Find("Ground").GetComponent<Tilemap>();
        // The Yard Key at his mouth while he brings it (team key art; Walk + prop anchor, per design).
        var mouth = new GameObject("Mouth Key");
        mouth.transform.SetParent(transform, false);
        mouth.transform.localPosition = new Vector3(-.45f, .05f, 0);
        keyInMouth = mouth.AddComponent<SpriteRenderer>();
        keyInMouth.sprite = carriedKey;
        keyInMouth.sortingLayerName = L2Floors.CharacterLayer;
        keyInMouth.sortingOrder = 31500;
        keyInMouth.enabled = false;
        if (carriedKey != null)
        {
            float size = Mathf.Max(carriedKey.bounds.size.x, carriedKey.bounds.size.y);
            mouth.transform.localScale = Vector3.one * (.45f / Mathf.Max(.01f, size) / Mathf.Max(.01f, transform.lossyScale.x));
        }
        EnterWander();
    }

    void Update()
    {
        if (player == null || DisabledForTests) { path.Clear(); return; }
        if (GameTestMode.NpcAggroDisabled && (state == State.Spot || state == State.Bark)) EnterWander();
        bool hears = !GameTestMode.NpcAggroDisabled && !bribed && HearsRunning();
        if (hears) lastHeard = Time.time;

        switch (state)
        {
            case State.Wander:
                if (hears) { EnterSpot(); break; }
                if (Follow(walkSpeed)) { if (Time.time >= stateUntil) PickWanderTarget(); }
                break;
            case State.Spot:
                FacePlayer();
                if (reaction.TryBark(Time.time)) EnterBark();
                break;
            case State.Bark:
                FacePlayer();
                if (Time.time >= nextBark) { animator.SetTrigger("Bark"); sound?.Once(barkClip, 1f); nextBark = Time.time + .8f; }
                if (Time.time >= nextSummon)
                {
                    // Calls the nearest parent to where the noise came from.
                    var parent = L2Parents.Nearest(transform.position, floor);
                    parent?.Summon(playerCollider.bounds.center);
                    nextSummon = Time.time + summonEvery;
                }
                if (Time.time - lastHeard > barkQuietTime) EnterWander();
                break;
            case State.Fetch:
                if (Follow(runSpeed))
                {
                    keyInMouth.enabled = carriedKey != null;
                    state = State.Bring;
                    path = L2Grid.FindPath(ground, transform.position, bribeSpot != null ? (Vector2)bribeSpot.position : (Vector2)transform.position);
                }
                break;
            case State.Bring:
                if (Follow(runSpeed))
                {
                    keyInMouth.enabled = false;
                    deliver?.Invoke();
                    deliver = null;
                    state = State.Happy;
                    stateUntil = Time.time + 3f;
                    emote?.Show(emote.heart, 3f);
                }
                break;
            case State.Happy:
                if (Time.time >= stateUntil) EnterWander();
                break;
        }
    }

    // ---- bribe ----
    void OnBribed(Action handOver)
    {
        bribed = true;
        deliver = handOver;
        emote?.Show(emote.heart, 2f);
        state = State.Fetch;
        Vector2 house = dogHouse != null ? (Vector2)dogHouse.position : (Vector2)transform.position;
        path = L2Grid.FindPath(ground, transform.position, house);
    }

    // Editor tests only: put Doge somewhere and let him stand there.
    public void PlaceForTest(Vector2 position)
    {
        transform.position = position;
        path.Clear();
        EnterWander();
        stateUntil = Time.time + 999;
    }

    void OnCaught()
    {
        if (state == State.Spot || state == State.Bark) EnterWander();
    }

    // ---- states ----
    void EnterWander()
    {
        state = State.Wander;
        emote?.Hide();
        path.Clear();
        stateUntil = Time.time + UnityEngine.Random.Range(1.5f, 3.5f);
    }

    void EnterSpot()
    {
        state = State.Spot;
        path.Clear();
        reaction.Spot(Time.time, spotTime);
        animator.SetTrigger("Spot");
        emote?.Show(emote.alert);
    }

    void EnterBark()
    {
        state = State.Bark;
        nextBark = 0;
        nextSummon = 0;
        emote?.Show(emote.bark != null ? emote.bark : emote.alert);
    }

    void PickWanderTarget()
    {
        if (dogZone == null) return;
        var b = dogZone.bounds;
        for (int i = 0; i < 12; i++)
        {
            var p = new Vector2(UnityEngine.Random.Range(b.min.x, b.max.x), UnityEngine.Random.Range(b.min.y, b.max.y));
            if (!L2Grid.Walkable(ground, p)) continue;
            path = L2Grid.FindPath(ground, transform.position, p);
            stateUntil = Time.time + UnityEngine.Random.Range(1.5f, 3.5f);
            return;
        }
    }

    bool HearsRunning()
    {
        if (GameTestMode.NpcAggroDisabled) return false;
        return playerCollider != null && player.CurrentFloor == floor && !player.IsHiddenAway &&
               NpcHearing.Hears(player.IsMoving && !player.IsSneaking, Vector2.Distance(transform.position, playerCollider.bounds.center), hearRunningRadius);
    }

    // ---- movement ----
    bool Follow(float speed)
    {
        while (path.Count > 0 && ((Vector2)transform.position - path[0]).sqrMagnitude < .0025f) path.RemoveAt(0);
        if (path.Count == 0) return true;
        Vector2 position = transform.position;
        Vector2 next = Vector2.MoveTowards(position, path[0], speed * Time.deltaTime);
        Face(next - position);
        transform.position = next;
        return false;
    }

    void FacePlayer() { if (playerCollider != null) Face((Vector2)playerCollider.bounds.center - (Vector2)transform.position); }

    void Face(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) < 1e-4f) return;
        bool right = direction.x > 0;
        if (body != null) body.flipX = right;   // the art faces left
        if (keyInMouth != null)
        {
            var p = keyInMouth.transform.localPosition;
            p.x = Mathf.Abs(p.x) * (right ? 1 : -1);
            keyInMouth.transform.localPosition = p;
        }
    }

    void OnGUI()
    {
        GameUIFont.Apply(); GUI.depth = 10;
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (player == null || player.CurrentFloor != floor || DisabledForTests) return;
        var camera = Camera.main;
        if (camera == null) return;
        var pixel = camera.WorldToScreenPoint(transform.position + Vector3.up * .9f);
        if (pixel.z <= 0) return;
        string mark = state == State.Bark ? "Doge: Woof!" : state == State.Spot ? "Doge !" : state == State.Fetch || state == State.Bring ? "Doge (fetching)" : "Doge";
        GUI.Label(new Rect(pixel.x - 50, Screen.height - pixel.y - 10, 100, 20), mark);
    }
}
