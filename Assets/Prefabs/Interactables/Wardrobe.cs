using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Front-facing wardrobe hiding spot with animated doors.
/// F near the wardrobe: doors open, the player shrinks into the cabinet, doors close.
/// F while hidden: doors open, the player steps back out, doors close.
/// </summary>
public sealed class Wardrobe : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Field(nameof(outsidePosition), ref outsidePosition);
        bool open = IsOpen, occupied = IsOccupied;
        d.Field("open", ref open);
        d.Field("occupied", ref occupied);
        if (!d.reading || !isActiveAndEnabled) return;
        SetOpen(open);
        if (!occupied) return;
        var player = FindFirstObjectByType<AlexMovement>();
        if (player == null) return;
        player.transform.position = outsidePosition;
        if (!player.BeginHiding(hidePoint != null ? hidePoint.position : transform.position)) return;
        occupant = player;
        SetSolidEnabled(false);
        ApplyPose(1f);
        player.SetHidden(true);
    }

    [Header("Visual")]
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Sprite[] doorFrames;
    [SerializeField, Min(0.05f)] private float doorDuration = 0.34f;

    [Header("Anchors")]
    [SerializeField] private Transform interactPoint;
    [SerializeField] private Transform hidePoint;

    [Header("Motion")]
    [SerializeField, Min(0.05f)] private float motionDuration = 0.55f;
    [SerializeField, Min(0.1f)] private float interactRadius = 1.6f;

    internal bool UsesExternalInput { get; set; }
    internal bool Contains(AlexMovement player) => player != null && occupant == player;
    internal void CancelHiding() => OnDisable();

    public bool IsOpen { get; private set; }
    public bool IsOccupied => occupant != null;
    public bool IsBusy { get; private set; }
    public float InteractionRadius => interactRadius;
    public Vector3 InteractionPosition => interactPoint != null ? interactPoint.position : transform.position;
    public AlexMovement NearbyPlayer { get; private set; }

    public string Prompt
    {
        get
        {
            if (IsBusy) return null;
            if (IsOccupied) return "F  离开衣柜";
            if (NearbyPlayer != null) return "F  躲进衣柜";
            return null;
        }
    }

    private AlexMovement occupant;
    private Vector3 outsidePosition;
    private Collider2D[] solidColliders;
    private bool[] initialSolidEnabled;

    private void Awake()
    {
        if (motionDuration <= 0.01f) motionDuration = 0.55f;
        if (doorDuration <= 0.01f) doorDuration = 0.34f;
        if (interactRadius <= 0.01f) interactRadius = 1.6f;

        var colliders = GetComponents<Collider2D>();
        var solids = new List<Collider2D>();
        var states = new List<bool>();
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i].isTrigger) continue;
            solids.Add(colliders[i]);
            states.Add(colliders[i].enabled);
        }
        solidColliders = solids.ToArray();
        initialSolidEnabled = states.ToArray();

        SetOpen(false);
    }

    private void Update()
    {
        if (UsesExternalInput || SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
            return;

        if (IsBusy)
        {
            NearbyPlayer = occupant;
            return;
        }

        if (occupant != null)
        {
            NearbyPlayer = occupant;
        }
        else
        {
            NearbyPlayer = FindNearbyPlayer();
        }

        var keyboard = Keyboard.current;
        if (keyboard == null || NearbyPlayer == null)
            return;

        if (keyboard.fKey.wasPressedThisFrame)
            TryInteract(NearbyPlayer);
    }

    /// <summary>One press enters and hides the player (or exits if already inside).</summary>
    public bool TryInteract(AlexMovement player)
    {
        if (!isActiveAndEnabled || player == null || IsBusy)
            return false;

        if (IsOccupied)
        {
            if (occupant != player)
                return false;

            StartCoroutine(ExitSequence());
            return true;
        }

        if (player.IsHiding)
            return false;

        if (!IsPlayerInRange(player))
            return false;

        StartCoroutine(EnterSequence(player));
        return true;
    }

    /// <summary>Debug helper: open/close doors when nobody is inside.</summary>
    public bool TryToggleDoors()
    {
        if (!isActiveAndEnabled || IsOccupied || IsBusy)
            return false;

        StartCoroutine(ToggleDoors(!IsOpen));
        return true;
    }

    public bool IsPlayerInRange(AlexMovement player)
    {
        if (player == null || !player.isActiveAndEnabled)
            return false;

        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;
        if (Vector2.SqrMagnitude((Vector2)player.transform.position - point) <= interactRadius * interactRadius)
            return true;

        Collider2D[] hits = Physics2D.OverlapCircleAll(point, interactRadius);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            var found = hits[i].GetComponentInParent<AlexMovement>();
            if (found == player)
                return true;
        }
        return false;
    }

    private AlexMovement FindNearbyPlayer()
    {
        if (occupant != null)
            return occupant;

        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(point, interactRadius);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            var player = hits[i].GetComponentInParent<AlexMovement>();
            if (player == null || !player.isActiveAndEnabled || player.IsHiding)
                continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        if (best != null)
            return best;

        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            var player = players[i];
            if (player == null || !player.isActiveAndEnabled || player.IsHiding)
                continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance <= interactRadius * interactRadius && distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        return best;
    }

    private IEnumerator EnterSequence(AlexMovement player)
    {
        IsBusy = true;
        occupant = player;
        outsidePosition = player.transform.position;
        player.SetMovementLocked(true);
        SetSolidEnabled(false);
        player.PlayInteract();

        yield return AnimateDoors(true);

        if (!player.BeginHiding(hidePoint != null ? hidePoint.position : transform.position))
        {
            occupant = null;
            player.SetMovementLocked(false);
            RestoreSolidColliders();
            yield return AnimateDoors(false);
            IsBusy = false;
            yield break;
        }

        yield return MoveOccupant(true);

        if (occupant != null)
            occupant.SetHidden(true);

        yield return AnimateDoors(false);
        IsBusy = false;
    }

    private IEnumerator ExitSequence()
    {
        IsBusy = true;
        yield return AnimateDoors(true);

        if (occupant != null)
            occupant.SetHidden(false);

        yield return MoveOccupant(false);
        ReleaseOccupant();

        yield return AnimateDoors(false);
        RestoreSolidColliders();
        IsBusy = false;
    }

    private IEnumerator ToggleDoors(bool open)
    {
        IsBusy = true;
        yield return AnimateDoors(open);
        IsBusy = false;
    }

    private IEnumerator MoveOccupant(bool entering)
    {
        float elapsed = 0f;
        while (occupant != null && elapsed < motionDuration)
        {
            float fraction = Mathf.Clamp01(elapsed / motionDuration);
            ApplyPose(entering ? fraction : 1f - fraction);
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (occupant != null)
            ApplyPose(entering ? 1f : 0f);
    }

    private IEnumerator AnimateDoors(bool open)
    {
        if (IsOpen == open)
            yield break;

        if (visual != null && doorFrames != null && doorFrames.Length > 1)
        {
            int lastFrame = doorFrames.Length - 1;
            for (float elapsed = 0f; elapsed < doorDuration; elapsed += Time.deltaTime)
            {
                int frame = Mathf.FloorToInt(Mathf.SmoothStep(0f, lastFrame, elapsed / doorDuration));
                visual.sprite = doorFrames[open ? frame : lastFrame - frame];
                yield return null;
            }
        }

        SetOpen(open);
    }

    private void ApplyPose(float progress)
    {
        if (occupant == null)
            return;

        float eased = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 target = hidePoint != null ? hidePoint.position : transform.position;
        occupant.transform.position = Vector3.Lerp(outsidePosition, target, eased);
        occupant.SetHidePose(progress);
    }

    private void SetOpen(bool open)
    {
        IsOpen = open;
        if (visual == null)
            return;

        if (open)
            visual.sprite = openSprite != null ? openSprite : LastDoorFrame();
        else
            visual.sprite = closedSprite != null ? closedSprite : doorFrames != null && doorFrames.Length > 0 ? doorFrames[0] : null;
    }

    private Sprite LastDoorFrame()
    {
        if (doorFrames == null || doorFrames.Length == 0)
            return null;

        for (int i = doorFrames.Length - 1; i >= 0; i--)
            if (doorFrames[i] != null)
                return doorFrames[i];

        return null;
    }

    private void SetSolidEnabled(bool enabled)
    {
        if (solidColliders == null) return;
        for (int i = 0; i < solidColliders.Length; i++)
            if (solidColliders[i] != null)
                solidColliders[i].enabled = enabled;
    }

    private void RestoreSolidColliders()
    {
        if (solidColliders == null) return;
        for (int i = 0; i < solidColliders.Length; i++)
        {
            if (solidColliders[i] == null) continue;
            bool initial = initialSolidEnabled != null && i < initialSolidEnabled.Length
                ? initialSolidEnabled[i]
                : true;
            solidColliders[i].enabled = initial;
        }
    }

    private void ReleaseOccupant()
    {
        if (occupant != null)
        {
            occupant.transform.position = outsidePosition;
            occupant.EndHiding();
        }
        occupant = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        IsBusy = false;
        ReleaseOccupant();
        SetOpen(false);
        RestoreSolidColliders();
        NearbyPlayer = null;
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply(); if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
            return;
        // When a world prompt effect exists the shared HUD interaction prompt is used instead of this legacy box.
        if (GetComponent<InteractablePromptEffect>() != null)
            return;

        string text = Prompt;
        if (string.IsNullOrEmpty(text))
            return;

        const float width = 230f;
        const float height = 30f;
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 144f, width, height);
        GUI.Box(rect, text);
    }
}
