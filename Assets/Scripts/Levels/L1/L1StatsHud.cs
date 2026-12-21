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
    [SerializeField] private string levelTitle = "L1 卧室突围";
    [SerializeField] private string objectiveText = "目标：逃出卧室";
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
        GUI.depth = 5;
        GameUIFont.Apply(); if (L1LevelCompletePanel.Completed || SearchUIState.InteractionBlocked ||
            SearchContainerUI.IsOpen || CraftingUI.IsOpen)
            return;

        L1LevelStats.Tick(FindActiveBackpack());
        if (LevelHUDBridge.IsActive) return;   // the shared HUD shows these stats; timing above keeps running

        float s = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        var panel = new Rect(leftMargin * s, topMargin * s, panelWidth * s, panelHeight * s);

        Color oldColor = GUI.color;

        // Dark panel with warm outline, matching the bottom-right backpack HUD bar.
        GUI.color = new Color(1f, 0.91f, 0.75f, 0.42f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        var inner = new Rect(panel.x + 2f * s, panel.y + 2f * s, panel.width - 4f * s, panel.height - 4f * s);
        GUI.color = new Color(0.12f, 0.08f, 0.05f, 0.72f);
        GUI.DrawTexture(inner, Texture2D.whiteTexture);
        GUI.color = oldColor;

        float x = panel.x + padding * s;
        float y = panel.y + padding * s;
        float contentWidth = panel.width - padding * 2f * s;

        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = titleColor }
        });
        float titleH = titleFontSize * 1.35f * s;
        GUI.Label(new Rect(x, y, contentWidth, titleH),
            levelTitle + "  ·  " + objectiveText, titleStyle);
        y += titleH + rowGap * s;

        var bodyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(bodyFontSize * s)),
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = CreamText }
        });
        float bodyH = bodyFontSize * 1.4f * s;

        // Row 1: elapsed time + remaining chances (placeholder hearts).
        GUI.Label(new Rect(x, y, 150f * s, bodyH),
            "用时 " + L1LevelStats.FormattedTime(), bodyStyle);

        GUI.Label(new Rect(x + 160f * s, y, 58f * s, bodyH), "机会", bodyStyle);
        int chances = Mathf.Max(1, L1LevelStats.MaxChances);
        float hSize = heartSize * s;
        for (int i = 0; i < chances; i++)
        {
            float hx = x + (220f + i * (heartSize + 3f)) * s;
            if (hx + hSize > panel.x + panel.width - padding * s) break;
            DrawIcon(heartTexture, new Rect(hx, y + (bodyH - hSize) * 0.5f, hSize, hSize));
        }
        y += bodyH + rowGap * s;

        // Row 2: collectibles + current star rating.
        GUI.Label(new Rect(x, y, 160f * s, bodyH),
            "收集物 " + L1LevelStats.Collectibles + "/" + L1LevelStats.CollectibleGoal, bodyStyle);
        GUI.Label(new Rect(x + 160f * s, y, 58f * s, bodyH), "评分", bodyStyle);
        int stars = L1LevelStats.Stars;
        float starS = starSize * s;
        for (int i = 0; i < 3; i++)
        {
            float sx = x + (220f + i * (starSize + 4f)) * s;
            DrawIcon(i < stars ? filledStarTexture : emptyStarTexture,
                new Rect(sx, y + (bodyH - starS) * 0.5f, starS, starS));
        }
        y += bodyH + rowGap * s;

        var smallStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(smallFontSize * s)),
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = MutedText }
        });
        float smallH = smallFontSize * 1.35f * s;
        var rating = L1LevelStats.Rating;
        GUI.Label(new Rect(x, y, contentWidth, smallH),
            "收集 " + rating.CollectiblePoints + "/3 · 潜行 " + rating.CapturePoints + "/3 · 时间 " +
            rating.TimePoints + "/3 → " + rating.TotalPoints + "/9 = " + rating.Stars + " 星", smallStyle);
    }

    private void DrawIcon(Texture2D tex, Rect rect)
    {
        if (tex == null) return;
        GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
    }
}
