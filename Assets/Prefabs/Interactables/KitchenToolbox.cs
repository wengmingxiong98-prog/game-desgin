using UnityEngine;

public sealed class KitchenToolbox : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Transform interactPoint;
    [SerializeField] private bool startsLocked = true;

    public bool IsLocked { get; private set; }
    public bool IsOpen { get; private set; }
    public Vector3 InteractionPosition => interactPoint.position;

    private void Awake()
    {
        IsLocked = startsLocked;
        UpdateVisual();
    }

    public bool TryToggle()
    {
        if (!isActiveAndEnabled || IsLocked)
            return false;

        IsOpen = !IsOpen;
        UpdateVisual();
        return true;
    }

    // The caller validates the lockpick or consumes Alex's one-use ability.
    public bool TryUnlock()
    {
        if (!isActiveAndEnabled || !IsLocked)
            return false;

        IsLocked = false;
        UpdateVisual();
        return true;
    }

    private void UpdateVisual()
    {
        visual.sprite = IsLocked ? lockedSprite : IsOpen ? openSprite : closedSprite;
    }
}
