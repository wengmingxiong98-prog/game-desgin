using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// L1 completion / star-rating panel. Shown after interacting with the already-unlocked door
/// (and after the social-death cutscene). Continue -> Level Selection (L2 unlocked through
/// LevelProgress); Replay -> reload Level1; Exit -> Main Menu.
/// Rating follows LevelRatingRules: collectibles / capture record / time (0–3 each) are summed
/// (0–9) and converted to the displayed 3-star rating.
/// Uses the imported MenuUI artwork (popup_panel, normal/selected button, star icons) and
/// exposes all layout values in the Inspector in 1280x720 reference coordinates.
/// </summary>
public sealed class L1LevelCompletePanel : MonoBehaviour
{
    public static bool Completed { get; private set; }

    [Header("UI Art")]
    [SerializeField] private Texture2D panelTexture;          // popup_panel
    [SerializeField] private Texture2D normalButtonTexture;   // normal_button
    [SerializeField] private Texture2D selectedButtonTexture; // selected_button
    [SerializeField] private Texture2D filledStarTexture;     // 13_Filled_Star
    [SerializeField] private Texture2D emptyStarTexture;      // 14_Empty_Star

    [Header("Social-Death Cutscene (shown before rating)")]
    [SerializeField] private Texture2D cutsceneTexture;       // L1_Mom_Milk

    [Header("Texts")]
    [SerializeField] private string titleText = "L1 Complete";
    [Tooltip("标题文字颜色。")]
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);
    [SerializeField] private string continueLabel = "Continue";
    [SerializeField] private string replayLabel = "Replay";
    [SerializeField] private string exitLabel = "Exit";

    [Header("Layout — Completion Rating Panel (reference 1280x720 px)")]
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [SerializeField] private float panelWidth = 620f;
    [SerializeField] private float panelHeight = 355f;
    [SerializeField] private float titleTop = 24f;
    [SerializeField] private int titleFontSize = 30;
    [SerializeField] private float starRowTop = 78f;
    [SerializeField] private float starSize = 40f;
    [SerializeField] private float starGap = 14f;
    [SerializeField] private float statsRowTop = 134f;
    [SerializeField] private int statsFontSize = 20;
    [SerializeField] private float noteTop = 170f;
    [SerializeField] private int noteFontSize = 14;
    [SerializeField] private float buttonWidth = 150f;
    [SerializeField] private float buttonHeight = 46f;
    [SerializeField] private float buttonGap = 20f;
    [SerializeField] private float buttonBottomMargin = 28f;
    [SerializeField] private int buttonFontSize = 20;

    private static readonly Color CreamText = new Color32(255, 232, 185, 255);
    private static readonly Color DarkBrownText = new Color32(58, 37, 24, 255);

    private bool navigating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ResetForNewLevel();
    }

    public static void ResetForNewLevel()
    {
        Completed = false;
        SearchUIState.InteractionBlocked = false;
        LevelCompleteCutscene.Reset();
    }

    private void Awake()
    {
        // Also handles replay/re-entry with domain reload disabled.
        ResetForNewLevel();
    }

    public static void Complete()
    {
        if (Completed) return;

        var backpack = FindActiveBackpack();
        L1LevelStats.Tick(backpack);
        L1LevelStats.Stop(backpack);

        Completed = true;
        LevelSuccessAudio.Play();
        SearchUIState.InteractionBlocked = true;

        if (SearchContainerUI.Instance != null)
            SearchContainerUI.Instance.Close();

        var players = Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                players[i].SetMovementLocked(true);

        // Rating: collectibles / capture record / time → 0–9 points → 3-star rating; unlocks L2.
        GameSession.RecordLevelTime(1, L1LevelStats.ElapsedSeconds);
        LevelProgress.CompleteLevel(1, L1LevelStats.Stars);
        var panel = Object.FindFirstObjectByType<L1LevelCompletePanel>();
        LevelCompleteCutscene.Show(panel != null ? panel.cutsceneTexture : null);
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
        GUI.depth = -100;
        GameUIFont.Apply(); if (!Completed) return;

        // Social-death cutscene first; the star-rating panel appears after it is dismissed.
        if (LevelCompleteCutscene.IsShowing)
        {
            LevelCompleteCutscene.Draw();
            return;
        }

        float s = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);

        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.68f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;

        var panel = new Rect(
            (Screen.width - panelWidth * s) * 0.5f,
            (Screen.height - panelHeight * s) * 0.5f,
            panelWidth * s,
            panelHeight * s);

        if (panelTexture != null)
            GUI.DrawTexture(panel, panelTexture, ScaleMode.StretchToFill, true);
        else
            GUI.Box(panel, GUIContent.none);

        // Title
        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = titleColor }
        });
        GUI.Label(new Rect(panel.x + 30f * s, panel.y + titleTop * s, panel.width - 60f * s, 46f * s),
            titleText, titleStyle);

        // Converted 3-star rating (collectibles + capture record + time)
        var rating = L1LevelStats.Rating;
        int stars = rating.Stars;
        float starPx = starSize * s;
        float gapPx = starGap * s;
        float starsWidth = 3f * starPx + 2f * gapPx;
        float starX = panel.x + (panel.width - starsWidth) * 0.5f;
        float starY = panel.y + starRowTop * s;
        for (int i = 0; i < 3; i++)
        {
            Texture2D starTex = i < stars ? filledStarTexture : emptyStarTexture;
            if (starTex != null)
                GUI.DrawTexture(new Rect(starX + i * (starPx + gapPx), starY, starPx, starPx),
                    starTex, ScaleMode.ScaleToFit, true);
        }

        // Stats row: elapsed time + collectibles
        var statsStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(statsFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = DarkBrownText }
        });
        float statsY = panel.y + statsRowTop * s;
        float statsH = 32f * s;
        GUI.Label(new Rect(panel.x + 62f * s, statsY, 220f * s, statsH),
            "Time  " + L1LevelStats.FormattedTime(), statsStyle);
        GUI.Label(new Rect(panel.x + 338f * s, statsY, 220f * s, statsH),
            "Collectibles  " + L1LevelStats.Collectibles + "/" + L1LevelStats.CollectibleGoal, statsStyle);

        // Rating breakdown: collectibles / capture record / time → total / 9 → stars
        var noteStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(noteFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(0.36f, 0.28f, 0.21f, 0.95f) }
        });
        GUI.Label(new Rect(panel.x + 20f * s, panel.y + noteTop * s, panel.width - 40f * s, 24f * s),
            LevelRatingRules.FormatBreakdown(rating), noteStyle);

        // Buttons: Continue / Replay / Exit
        float btnW = buttonWidth * s;
        float btnH = buttonHeight * s;
        float btnGap = buttonGap * s;
        float totalW = 3f * btnW + 2f * btnGap;
        float startX = panel.x + (panel.width - totalW) * 0.5f;
        float btnY = panel.y + panel.height - (buttonBottomMargin * s + btnH);

        DrawActionButton(new Rect(startX, btnY, btnW, btnH), continueLabel, ContinueToLevelSelect);
        DrawActionButton(new Rect(startX + btnW + btnGap, btnY, btnW, btnH), replayLabel, ReplayLevel);
        DrawActionButton(new Rect(startX + 2f * (btnW + btnGap), btnY, btnW, btnH), exitLabel, ExitToMainMenu);
    }

    private void DrawActionButton(Rect rect, string label, System.Action onClick)
    {
        float s = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        bool hover = rect.Contains(Event.current.mousePosition) && !navigating;
        Texture2D bg = hover && selectedButtonTexture != null ? selectedButtonTexture : normalButtonTexture;

        Color oldColor = GUI.color;
        if (bg != null)
            GUI.DrawTexture(rect, bg, ScaleMode.StretchToFill, true);
        else
            GUI.Box(rect, GUIContent.none);
        GUI.color = oldColor;

        var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(buttonFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = CreamText }
        });
        GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height), label, style);

        if (!navigating && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            onClick();
    }

    private void ContinueToLevelSelect()
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        ResetForNewLevel();
        LoadingScreenController.OpenLoadingScene("LevelSelection");
    }

    private void ReplayLevel()
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        ResetForNewLevel();
        var operation = MenuSceneNavigation.LoadSceneAsync("Level1");
        if (operation == null)
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void ExitToMainMenu()
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        ResetForNewLevel();
        MenuSceneNavigation.OpenMainMenu();
    }
}
