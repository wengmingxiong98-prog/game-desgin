using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>F enters or leaves the nearest hiding spot. E stays with the existing SearchContainer.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(InteractablePromptEffect), typeof(SearchContainer))]
[DefaultExecutionOrder(180)]
public sealed class L4BushHiding : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float duration = 0.32f;
    [Tooltip("Optional lid for a bin. Leave empty for a bush.")]
    [SerializeField] private L4PropController lid;
    private float lidDelay;
    private InteractablePromptEffect prompt;
    private PlayerMovement occupant;
    private Vector3 entrance;
    private float progress;
    private bool leaving;

    public bool IsOccupied => occupant != null;

    private void Awake() => prompt = GetComponent<InteractablePromptEffect>();

    private void Update()
    {
        if (IsOccupied && (!occupant.isActiveAndEnabled || !occupant.IsHiding))
        {
            Release();
            return;
        }

        if (IsOccupied && (leaving || !occupant.IsHidden))
        {
            Animate();
            return;
        }

        if (Keyboard.current?.fKey.wasPressedThisFrame != true || Time.timeScale <= 0f ||
            SearchUIState.InteractionBlocked || SearchUIState.HasOpenModal ||
            SearchUIState.IsInteractionUsedThisFrame || !SearchUIState.Allows(this)) return;

        if (IsOccupied)
        {
            SearchUIState.MarkInteractionUsed();
            leaving = true;
            prompt.HiddenOccupant = null;
            prompt.SetPromptOverride(false);
            OpenLid();
            return;
        }

        if (!prompt.isActiveAndEnabled || !prompt.IsPlayerInRange) return;
        var player = prompt.NearbyPlayer;
        if (!player || player.MovementLocked || player.IsHiding || player.IsStudying) return;
        Vector2 pos = player.transform.position;
        float distance = (pos - (Vector2)prompt.WorldRangePosition).sqrMagnitude;
        foreach (var bush in FindObjectsByType<L4BushHiding>(FindObjectsSortMode.None))
        {
            if (bush == this || !bush.prompt.isActiveAndEnabled || !bush.prompt.IsPlayerInRange ||
                bush.gameObject.scene != gameObject.scene || !SearchUIState.Allows(bush)) continue;
            if ((pos - (Vector2)bush.prompt.WorldRangePosition).sqrMagnitude < distance) return;
        }

        if (!player.BeginHiding(transform.position)) return;
        SearchUIState.MarkInteractionUsed();
        entrance = player.transform.position;
        occupant = player;
        occupant.SetMovementLocked(true);
        OpenLid();
        Animate();
    }

    private void OpenLid()
    {
        // Give the open tilemap a short beat before the character moves.
        lidDelay = lid && lid.TrySetState(L4PropState.Open) ? 0.14f : 0f;
        if (leaving && lidDelay == 0f) occupant.SetHidden(false);
    }

    private void Animate()
    {
        if (lidDelay > 0f)
        {
            lidDelay -= Time.deltaTime;
            if (lidDelay > 0f) return;
            if (leaving) occupant.SetHidden(false);
        }
        progress = Mathf.MoveTowards(progress, leaving ? 0f : 1f, Time.deltaTime / Mathf.Max(0.05f, duration));
        float t = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 position = Vector3.Lerp(entrance, transform.position, t);
        if (lid) position.y += 0.45f * 4f * t * (1f - t);
        occupant.transform.position = position;
        occupant.SetHidePose(progress);
        if (leaving && progress <= 0f)
            Release();
        else if (!leaving && progress >= 1f)
        {
            occupant.SetHidden(true);
            if (lid) lid.TrySetState(L4PropState.Closed);
            prompt.HiddenOccupant = occupant;
            prompt.SetPromptOverride(true, "F  Leave");
        }
    }

    private void OnDisable() => Release();

    private void Release()
    {
        if (occupant && occupant.IsHiding)
        {
            occupant.transform.position = entrance;
            occupant.EndHiding();
        }
        if (prompt)
        {
            prompt.HiddenOccupant = null;
            prompt.SetPromptOverride(false);
        }
        if (lid && IsOccupied) lid.TrySetState(L4PropState.Closed);
        lidDelay = 0f;
        occupant = null;
        progress = 0f;
        leaving = false;
    }
}
