using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Kitchen toolbox: E opens/closes when unlocked. A locked toolbox rejects interaction
/// until a lockpick (or Alex's free-lock ability) calls TryUnlock().
/// Attach to Interactable_KitchenToolbox.
/// </summary>
public sealed class KitchenToolbox : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;

    [Header("Interaction")]
    [SerializeField] private Transform interactPoint;
    [SerializeField] private bool startsLocked = true;
    [SerializeField, Min(0.1f)] private float interactRadius = 1.6f;

    public bool IsLocked { get; private set; }
    public bool IsOpen { get; private set; }
    public Vector3 InteractionPosition => interactPoint != null ? interactPoint.position : transform.position;
    public AlexMovement NearbyPlayer { get; private set; }

    public string Prompt
    {
        get
        {
            if (NearbyPlayer == null) return null;
            if (IsLocked) return "F  解锁（测试）";
            return IsOpen ? "E  关闭工具箱" : "E  打开工具箱";
        }
    }

    private void Awake()
    {
        if (interactRadius <= 0.01f) interactRadius = 1.6f;
        IsLocked = startsLocked;
        UpdateVisual();
    }

    private void Update()
    {
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
        {
            NearbyPlayer = null;
            return;
        }
        NearbyPlayer = FindNearbyPlayer();

        var keyboard = Keyboard.current;
        if (keyboard == null || NearbyPlayer == null)
            return;

        if (IsLocked && keyboard.fKey.wasPressedThisFrame)
        {
            TryUnlock();
            NearbyPlayer.PlayInteract();
            return;
        }

        if (keyboard.eKey.wasPressedThisFrame)
            TryInteract(NearbyPlayer);
    }

    /// <summary>Can be called by a central interaction demo as well as by this component's Update.</summary>
    public bool TryInteract(AlexMovement player)
    {
        if (!isActiveAndEnabled || player == null)
            return false;

        if (IsLocked)
            return false;

        if (!IsPlayerInRange(player))
            return false;

        IsOpen = !IsOpen;
        UpdateVisual();
        player.PlayInteract();
        return true;
    }

    /// <summary>Legacy toggle used by the old interaction demo. No player animation.</summary>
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

    public bool IsPlayerInRange(AlexMovement player)
    {
        if (player == null || !player.isActiveAndEnabled)
            return false;

        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;
        Vector2 playerPoint = player.transform.position;

        Collider2D[] hits = Physics2D.OverlapCircleAll(point, interactRadius);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            var found = hits[i].GetComponentInParent<AlexMovement>();
            if (found == player)
                return true;
        }

        return Vector2.Distance(point, playerPoint) <= interactRadius;
    }

    private AlexMovement FindNearbyPlayer()
    {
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

    private void UpdateVisual()
    {
        if (visual == null) return;
        visual.sprite = IsLocked ? lockedSprite : IsOpen ? openSprite : closedSprite;
    }

    private void OnDisable()
    {
        IsOpen = false;
        UpdateVisual();
        NearbyPlayer = null;
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply();
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        string text = Prompt;
        if (string.IsNullOrEmpty(text))
            return;

        const float width = 260f;
        const float height = 30f;
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 132f, width, height);
        GUI.Box(rect, text);
    }
}
