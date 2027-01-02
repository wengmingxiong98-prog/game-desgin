using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;

/// <summary>
/// Reusable world-space interactable hint effect: shows a pulsing sparkle (and optional
/// key prompt) when the active player is inside the detection range. It uses OnGUI so no
/// scene Canvas is required and works for any level.
/// </summary>
[DisallowMultipleComponent]
public sealed class InteractablePromptEffect : MonoBehaviour
{
    [Header("Trigger / Range Base")]
    [Tooltip("Optional anchor; when empty this object's transform is used.")]
    [SerializeField] private Transform anchor;
    [Tooltip("For Tilemap objects (e.g. Collectibles): use the centre of all painted cells as the base point.")]
    [SerializeField] private bool useTilemapCenter = true;
    [Tooltip("If this object has an enabled Trigger Collider2D (Is Trigger), use its bounds center as the base point.")]
    [SerializeField] private bool useTriggerColliderCenter = true;

    [Header("Glow Point Offset")]
    [Tooltip("发光点相对触发位置（Trigger Collider 中心 / Tilemap 中心 / 物体位置）的偏移。默认规则：交互范围中心向左上偏移范围宽度/高度的 1/10。")]
    [FormerlySerializedAs("focusOffset")]
    [SerializeField] private Vector3 glowOffset = Vector3.zero;
    [Tooltip("范围判定点相对同一触发位置的偏移。")]
    [SerializeField] private Vector3 rangeOffset = Vector3.zero;
    [SerializeField, Min(0.1f)] private float detectRange = 1.8f;

    [Header("Sparkle Visual")]
    [Tooltip("Fallback single texture used when no 4-frame sheet is assigned.")]
    [SerializeField] private Texture2D sparkleTexture; // 21_Sparkle
    [Tooltip("Optional 4-frame horizontal sheet (4 equal columns, 1024x1024 per frame). Overrides sparkleTexture.")]
    [SerializeField] private Texture2D sparkleSheet;
    [SerializeField, Range(2, 16)] private int sheetFrameCount = 4;
    [Tooltip("Frames per second for the 4-frame sheet.")]
    [SerializeField, Min(0.1f)] private float frameRate = 8f;
    [SerializeField] private Color sparkleColor = Color.white;
    [Tooltip("Reference size in 720p pixels (size of one sheet frame when a sheet is assigned).")]
    [SerializeField] private float sparkleSize = 34f;
    [SerializeField] private float pulseSpeed = 3.2f;
    [SerializeField] private float bobAmplitude = 2.5f;
    [Tooltip("Screen-space offset from the projected world point (reference pixels).")]
    [SerializeField] private Vector2 screenOffset = new Vector2(0f, -30f);

    [Header("Prompt Text")]
    [Tooltip("是否显示 E 按键提示（默认开启；关闭时只显示闪光点，仍保留交互范围判定）。")]
    [FormerlySerializedAs("showPromptText")]
    [SerializeField] private bool showE = true;
    [SerializeField] private string promptText = "E";
    [SerializeField] private int promptFontSize = 15;
    [Tooltip("Screen-space offset of the prompt label from the projected world point (reference pixels).")]
    [SerializeField] private Vector2 promptLabelOffset = new Vector2(0f, -64f);

    [Header("Gating")]
    [SerializeField] private bool hideWhenUIBlocked = true;

    private Camera worldCamera;
    private PlayerMovement nearbyPlayer;
    private float appearTime;
    private bool wasInRange;
    private bool promptOverrideActive;
    private string promptOverrideText;

    public bool IsPlayerInRange { get; private set; }
    public float DetectRange => detectRange;
    internal PlayerMovement NearbyPlayer => IsPlayerInRange ? nearbyPlayer : null;
    // Only the occupied hiding spot may show its exit key while the player is hidden.
    internal PlayerMovement HiddenOccupant { get; set; }
    public Vector3 WorldBasePosition => BasePosition;

    /// <summary>Test mode: draw every active prompt regardless of player distance.</summary>
    public static bool ForceShowAllForTesting;

#if UNITY_EDITOR
    /// <summary>Editor-only tuner hooks: force the prompt to draw regardless of player range.</summary>
    public static InteractablePromptEffect EditorPreviewTarget;
    public static bool EditorPreviewAll;
    public static void ClearEditorPreview()
    {
        EditorPreviewAll = false;
        EditorPreviewTarget = null;
    }
    private bool IsEditorPreviewForced => !Application.isPlaying && (EditorPreviewAll || (EditorPreviewTarget != null && EditorPreviewTarget == this));
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEditorPreviewOnPlay() { EditorPreviewAll = false; EditorPreviewTarget = null; }
#endif
    private bool IsPreviewForced
    {
        get
        {
            if (ForceShowAllForTesting) return true;
#if UNITY_EDITOR
            return IsEditorPreviewForced;
#else
            return false;
#endif
        }
    }

    /// <summary>
    /// Temporarily replaces/forces the prompt text while the player is in range
    /// (e.g. L1 desk shows "Q 学习" once all textbooks are collected).
    /// </summary>
    public void SetPromptOverride(bool active, string text = null)
    {
        promptOverrideActive = active;
        if (!string.IsNullOrEmpty(text))
            promptOverrideText = text;
    }

    private Vector3 BasePosition
    {
        get
        {
            Transform t = anchor != null ? anchor : transform;
            if (useTilemapCenter)
            {
                var tm = t.GetComponent<Tilemap>();
                if (tm != null)
                    return InteractableFocusUtility.GetTilemapCenterWorld(tm);
            }
            if (useTriggerColliderCenter)
            {
                var colliders = t.GetComponents<Collider2D>();
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null && colliders[i].isTrigger && colliders[i].enabled)
                        return colliders[i].bounds.center;
                }
            }
            return t.position;
        }
    }

    /// <summary>World position where the sparkle/prompt is drawn (trigger base + glow offset).</summary>
    public Vector3 WorldFocusPosition => BasePosition + glowOffset;

    /// <summary>World position used for the player-distance range check.</summary>
    public Vector3 WorldRangePosition => BasePosition + rangeOffset;

    private void Update()
    {
        bool nowInRange = false;
        if (IsPreviewForced && isActiveAndEnabled)
        {
            if (!wasInRange || !IsPlayerInRange)
                appearTime = Time.unscaledTime;
            wasInRange = true;
            IsPlayerInRange = true;
            return;
        }
        if (!SearchUIState.Allows(this)) { IsPlayerInRange = false; wasInRange = false; return; }

        if (!SearchUIState.InteractionBlocked && !(hideWhenUIBlocked && (SearchContainerUI.IsOpen || CraftingUI.IsOpen)))
        {
            var levelPromptKey = SearchUIState.LevelPromptKey;
            if (levelPromptKey != null)
            {
                nowInRange = !string.IsNullOrEmpty(levelPromptKey(this));
            }
            else
            {
                nearbyPlayer = FindActivePlayer();
                if (nearbyPlayer != null && (!nearbyPlayer.IsHiding || nearbyPlayer == HiddenOccupant))
                {
                    Vector3 focus = WorldRangePosition;
                    Vector2 delta = (Vector2)nearbyPlayer.transform.position - (Vector2)focus;
                    nowInRange = delta.sqrMagnitude <= detectRange * detectRange;
                }
            }
        }
        else
        {
            nearbyPlayer = null;
        }

        if (nowInRange && !wasInRange)
            appearTime = Time.unscaledTime;
        wasInRange = nowInRange;
        IsPlayerInRange = nowInRange;
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply();
        var levelPromptKey = SearchUIState.LevelPromptKey;
        string activeKey = levelPromptKey?.Invoke(this);
        if (!IsPreviewForced)
        {
            if (levelPromptKey != null && string.IsNullOrEmpty(activeKey)) return;
            if (!SearchUIState.Allows(this)) return;
            if (SearchUIState.InteractionBlocked) return;
            if (levelPromptKey == null && !IsPlayerInRange) return;
            if (hideWhenUIBlocked && (SearchContainerUI.IsOpen || CraftingUI.IsOpen))
                return;
        }

        if (worldCamera == null)
        {
            worldCamera = Camera.main;
            if (worldCamera == null)
                worldCamera = Object.FindFirstObjectByType<Camera>();
        }
        if (worldCamera == null) return;

        Vector3 world = WorldFocusPosition;
        Vector3 screen = worldCamera.WorldToScreenPoint(world);
        if (screen.z < 0f) return;

        float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 3f);
        float animTime = Mathf.Max(0f, Time.unscaledTime - appearTime);
        float bob = Mathf.Sin(animTime * pulseSpeed) * bobAmplitude * s;

        float x = screen.x + screenOffset.x * s;
        float y = (Screen.height - screen.y) + screenOffset.y * s + bob;
        float baseSize = sparkleSize * s;

        Color oldColor = GUI.color;
        if (sparkleSheet != null && sheetFrameCount > 1)
        {
            // Frames are ordered left -> right (frame 0 = leftmost ... frame 3 = rightmost).
            // Every frame is drawn into the same centered rect, so the 4 frames stay aligned.
            int totalFrames = sheetFrameCount;
            int frame = Mathf.FloorToInt(animTime * frameRate) % totalFrames;
            if (frame < 0) frame += totalFrames;
            float frameUvWidth = 1f / totalFrames;
            var uv = new Rect(frame * frameUvWidth, 0f, frameUvWidth, 1f);
            GUI.color = sparkleColor;
            GUI.DrawTextureWithTexCoords(
                new Rect(x - baseSize * 0.5f, y - baseSize * 0.5f, baseSize, baseSize),
                sparkleSheet, uv, true);
        }
        else if (sparkleTexture != null)
        {
            float pulse = 0.72f + 0.28f * Mathf.Sin(animTime * pulseSpeed * 1.7f);
            float size = baseSize * (0.88f + 0.18f * pulse);
            GUI.color = new Color(sparkleColor.r, sparkleColor.g, sparkleColor.b, sparkleColor.a * pulse);
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size),
                sparkleTexture, ScaleMode.ScaleToFit, true);
        }

        bool overridePrompt = promptOverrideActive && !string.IsNullOrEmpty(promptOverrideText);
        string shownPrompt = activeKey ?? (overridePrompt ? promptOverrideText : promptText);
        bool showPrompt = overridePrompt || (showE && !string.IsNullOrEmpty(shownPrompt));
        if (showPrompt)
        {
            GUI.color = oldColor;
            var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(promptFontSize * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = new Color32(58, 37, 24, 255) }
            });
            float contentW = Mathf.Max(36f, shownPrompt.Length * promptFontSize * 0.78f + 18f);
            float labelW = contentW * s;
            float labelH = 24f * s;
            float labelY = (Screen.height - screen.y) + promptLabelOffset.y * s + bob;
            var labelRect = new Rect(x - labelW * 0.5f, labelY - labelH * 0.5f, labelW, labelH);

            // Custom pixel keycap (cream fill + dark-brown border), matching the bottom blue prompt's keycap.
            DrawPixelKeycap(labelRect, s);
            GUI.Label(labelRect, shownPrompt, style);
        }
        GUI.color = oldColor;
    }

    private static void DrawPixelKeycap(Rect rect, float s)
    {
        Color old = GUI.color;
        float border = Mathf.Max(2f, 2f * s);
        GUI.color = new Color32(58, 37, 24, 255);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color32(255, 236, 196, 255);
        GUI.DrawTexture(new Rect(rect.x + border, rect.y + border, rect.width - 2f * border, rect.height - 2f * border), Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static PlayerMovement FindActivePlayer()
    {
        var players = Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                return players[i];
        return null;
    }
}

/// <summary>Shared helper for finding the world-space centre of a collectible Tilemap.</summary>
public static class InteractableFocusUtility
{
    public static Vector3 GetTilemapCenterWorld(Tilemap tm)
    {
        if (tm == null) return Vector3.zero;

        var bounds = tm.cellBounds;
        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int x = bounds.xMin; x < bounds.xMax; x++)
        {
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (tm.GetTile(cell) == null) continue;
                sum += tm.GetCellCenterWorld(cell);
                count++;
            }
        }

        if (count == 0) return tm.transform.position;
        return sum / count;
    }
}
