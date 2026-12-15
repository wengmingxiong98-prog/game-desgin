using System.Collections;
using UnityEngine;

public sealed class Wardrobe : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Sprite[] doorFrames;
    [SerializeField, Min(0.05f)] private float doorDuration = 0.32f;
    [SerializeField] private Transform interactPoint;
    [SerializeField] private Transform hidePoint;
    [SerializeField, Min(0.05f)] private float motionDuration = 0.36f;

    public bool IsOpen { get; private set; }
    public bool IsOccupied => occupant != null;
    public bool IsBusy { get; private set; }
    public Vector3 InteractionPosition => interactPoint.position;

    private AlexMovement occupant;
    private Vector3 outsidePosition;
    public bool TryToggleDoors()
    {
        if (!isActiveAndEnabled || IsOccupied || IsBusy)
            return false;

        StartCoroutine(ToggleDoors(!IsOpen));
        return true;
    }

    public bool TryInteract(AlexMovement player)
    {
        if (!isActiveAndEnabled || player == null || IsBusy)
            return false;

        if (IsOccupied)
        {
            if (occupant != player)
                return false;

            StartCoroutine(MoveOccupant(false));
            return true;
        }

        if (player.IsHiding)
            return false;

        if (!IsOpen)
        {
            StartCoroutine(ToggleDoors(true));
            player.PlayInteract();
            return true;
        }

        if (!player.BeginHiding(hidePoint.position))
            return false;

        occupant = player;
        outsidePosition = player.transform.position;
        StartCoroutine(MoveOccupant(true));
        return true;
    }

    private IEnumerator MoveOccupant(bool entering)
    {
        IsBusy = true;
        if (!entering)
        {
            yield return AnimateDoors(true);
            if (occupant != null)
                occupant.SetHidden(false);
        }

        float elapsed = 0f;
        while (occupant != null && elapsed < motionDuration)
        {
            float fraction = Mathf.Clamp01(elapsed / motionDuration);
            ApplyPose(entering ? fraction : 1f - fraction);
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (occupant != null)
        {
            ApplyPose(entering ? 1f : 0f);
            if (entering)
                occupant.SetHidden(true);
            else
                ReleaseOccupant();
        }
        yield return AnimateDoors(false);
        IsBusy = false;
    }

    private IEnumerator ToggleDoors(bool open)
    {
        IsBusy = true;
        yield return AnimateDoors(open);
        IsBusy = false;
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
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        occupant.transform.position = Vector3.Lerp(outsidePosition, hidePoint.position, eased);
        occupant.SetHidePose(progress);
    }

    private void SetOpen(bool open)
    {
        IsOpen = open;
        if (visual != null)
            visual.sprite = open ? openSprite : closedSprite;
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
    }
}
