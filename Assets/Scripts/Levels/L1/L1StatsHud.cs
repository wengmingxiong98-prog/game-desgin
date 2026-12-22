using UnityEngine;

/// <summary>
/// Top-left HUD stats panel for L1 (fallback when the shared HUD is absent): objective, elapsed
/// time, chances, collectibles and the star rating derived from LevelRatingRules.
/// Layout fields are in 1280x720 reference coordinates and exposed in the Inspector.
/// </summary>
public sealed class L1StatsHud : MonoBehaviour
{
    [Header("UI Art")]
    [SerializeField] private Texture2D filledStarTexture;  // 13_Filled_Star
    [SerializeField] private Texture2D emptyStarTexture;   // 14_Empty_Star
    [SerializeField] private Texture2D heartTexture;       // 16_Heart_Icon

    [Header("Text")]
    [SerializeField] private string levelTitle = "L1 The Bedroom Breakout";
    [SerializeField] private string objectiveText = "Goal: Escape the bedroom";
    [Tooltip("顶部标题文字颜色（关卡名 + 目标）。")]
    [SerializeField] private Color titleColor = new Color32(255, 232, 185, 255);

    [Header("Layout — Top-Left Stats HUD (reference 1280x720 px)")]
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [SerializeField] private float leftMargin = 24f;
    [SerializeField] private float topMargin = 18f;
    [SerializeField] private float panelWidth = 336f;
    [SerializeField] private float panelHeight = 138f;
    [SerializeField] private float padding = 10f;
    [SerializeField] private float rowGap = 6f;
    [SerializeField] private int titleFontSize = 16;
    [SerializeField] private int bodyFontSize = 15;
    [SerializeField] private int smallFontSize = 11;
    [SerializeField] private float starSize = 19f;
    [SerializeField] private float heartSize = 16f;

    private static readonly Color CreamText = new Color32(255, 232, 185, 255);
    private static readonly Color MutedText = new Color(255, 255, 255, 185);

    private void Awake()
    {
        L1LevelStats.BeginLevel();
    }

    private void Update()
    {
        if (L1LevelCompletePanel.Completed) return;
        L1LevelStats.Tick(FindActiveBackpack());
    }

    private static PlayerBackpack FindActiveBackpack()
    {
        PlayerBackpack backpack = PlayerBackpack.Instance;
        if (backpack != null && backpack.isActiveAndEnabled)
            return backpack;

        var all = Object.FindObjectsByType<PlayerBackpack>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].isActiveAndEnabled)
                return all[i];
        return null;
    }

    private void OnGUI()
    {
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }

    private void DrawIcon(Texture2D tex, Rect rect)
    {
        if (tex == null) return;
        GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
    }
}
