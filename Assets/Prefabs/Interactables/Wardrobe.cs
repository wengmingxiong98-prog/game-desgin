using System.Collections;
using UnityEngine;

public sealed class Wardrobe : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Transform interactPoint;
    [SerializeField] private Transform hidePoint;
    [SerializeField, Min(0.05f)] private float motionDuration = 0.36f;

    public bool IsOpen { get; private set; }
    public bool IsOccupied => occupant != null;
    public Vector3 InteractionPosition => interactPoint.position;

    private AlexMovement occupant;
    private Vector3 outsidePosition;
    private bool moving;

    public bool TryToggleDoors()
    {
        if (!isActiveAndEnabled || IsOccupied)
            return false;

        SetOpen(!IsOpen);
        return true;
    }

    public bool TryInteract(AlexMovement player)
    {
        if (!isActiveAndEnabled || player == null || moving)
            return false;

        if (IsOccupied)
        {
            if (occupant != player)
                return false;

            SetOpen(true);
            player.SetHidden(false);
            StartCoroutine(MoveOccupant(false));
            return true;
        }

        if (player.IsHiding)
            return false;

        if (!IsOpen)
        {
            SetOpen(true);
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
        moving = true;
        float elapsed = 0f;
        while (occupant != null && elapsed < motionDuration)
        {
            float fraction = Mathf.Clamp01(elapsed / motionDuration);
            ApplyPose(entering ? fraction : 1f - fraction);
            yield return null;
            elapsed += Time.deltaTime;
        }

        moving = false;
        if (occupant != null)
        {
            ApplyPose(entering ? 1f : 0f);
            if (entering)
                occupant.SetHidden(true);
            else
                ReleaseOccupant();
        }
        SetOpen(false);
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
        moving = false;
        ReleaseOccupant();
        SetOpen(false);
    }
}
