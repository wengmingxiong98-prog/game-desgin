using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Level 2 completion / star-rating panel, styled like Level 1's: records the stars in
/// LevelProgress, then 继续 -> Level Selection, 重玩 -> reload L2_House, 退出 -> Main Menu.
/// Rating follows LevelRatingRules: collectibles / capture record / time (0–3 each) are
/// summed (0–9) and converted to the displayed 3-star rating.
/// </summary>
public sealed class L2LevelCompletePanel : MonoBehaviour
{
    public static bool Completed { get; private set; }
    /// <summary>Set time for L2 (05:00); the HUD countdown counts down from it and timeout opens Miss the Party.</summary>
    public static float TimeTargetSeconds { get; private set; } = LevelRatingRules.L2SetTimeSeconds;
    public static float EscapeSeconds => seconds;
    static string route; static float seconds; static int collectibles; static int captures;
    static LevelRatingRules.Result rating;

    [Header("UI Art")]
    [SerializeField] private Texture2D panelTexture;
    [SerializeField] private Texture2D normalButtonTexture;
    [SerializeField] private Texture2D selectedButtonTexture;
    [SerializeField] private Texture2D filledStarTexture;
    [SerializeField] private Texture2D emptyStarTexture;

    [Header("Social-Death Cutscene (shown before rating)")]
    [SerializeField] private Texture2D cutsceneTexture; // L2_Dad_Doge

    [Header("Rules")]
    [Tooltip("L2 设定时间（秒）；超过后按评星规则重开本关。")]
    [SerializeField] private float timeTargetSeconds = 300f;
    [SerializeField] private string titleText = "L2 Complete";
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);

    static readonly Color CreamText = new Color32(255, 232, 185, 255);
    static readonly Color DarkBrownText = new Color32(58, 37, 24, 255);
    static L2LevelCompletePanel instance;
    bool navigating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Completed = false; LevelCompleteCutscene.Reset(); }

    void Awake() { instance = this; Completed = false; SearchUIState.InteractionBlocked = false; TimeTargetSeconds = timeTargetSeconds > 0f ? timeTargetSeconds : LevelRatingRules.L2SetTimeSeconds; LevelCompleteCutscene.Reset(); }

    /// <summary>Called by L2FrontDoorRoute when the player gets out.</summary>
    public static void Complete(string how)
    {
        if (Completed) return;
        Completed = true;
        LevelSuccessAudio.Play();
        route = how;
        seconds = L2HUD.ElapsedSeconds;
        var bridge = LevelHUDBridge.Instance;
        captures = bridge != null ? Mathf.Max(0, bridge.MaximumChances - bridge.RemainingChances) : 0;
        collectibles = Mathf.Clamp(CollectibleTracker.Count(SearchItemType.Textbook), 0, LevelRatingRules.CollectibleGoal);
        rating = LevelRatingRules.Evaluate(2, collectibles, captures, seconds,
            TimeTargetSeconds > 0f ? TimeTargetSeconds : LevelRatingRules.L2SetTimeSeconds);
        GameSession.RecordLevelTime(2, seconds);
        LevelProgress.CompleteLevel(2, rating.Stars);
        LevelCompleteCutscene.Show(instance != null ? instance.cutsceneTexture : null);
    }

    void OnGUI()
    {
        GUI.depth = -100;
        GameUIFont.Apply(); if (!Completed) return;

        // Social-death cutscene first; the star-rating panel appears after it is dismissed.
        if (LevelCompleteCutscene.IsShowing)
        {
            LevelCompleteCutscene.Draw();
            return;
        }

        float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 3f);
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, .68f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = old;

        var panel = new Rect((Screen.width - 620 * s) / 2, (Screen.height - 355 * s) / 2, 620 * s, 355 * s);
        if (panelTexture) GUI.DrawTexture(panel, panelTexture, ScaleMode.StretchToFill, true); else GUI.Box(panel, GUIContent.none);

        GUI.Label(new Rect(panel.x + 30 * s, panel.y + 24 * s, panel.width - 60 * s, 46 * s), titleText, Style(30, s, titleColor, true));

        var ratingView = rating;
        int stars = ratingView.Stars;
        float star = 40 * s, gap = 14 * s, x0 = panel.x + (panel.width - (3 * star + 2 * gap)) / 2;
        for (int i = 0; i < 3; i++)
        {
            var tex = i < stars ? filledStarTexture : emptyStarTexture;
            if (tex) GUI.DrawTexture(new Rect(x0 + i * (star + gap), panel.y + 78 * s, star, star), tex, ScaleMode.ScaleToFit, true);
        }

        var stats = Style(20, s, DarkBrownText, true);
        GUI.Label(new Rect(panel.x + 62 * s, panel.y + 134 * s, 220 * s, 32 * s), "Time  " + Clock(seconds), stats);
        GUI.Label(new Rect(panel.x + 338 * s, panel.y + 134 * s, 220 * s, 32 * s), "Collectibles  " + collectibles + "/3", stats);
        var note = Style(14, s, new Color(.36f, .28f, .21f, .95f), false);
        GUI.Label(new Rect(panel.x + 30 * s, panel.y + 170 * s, panel.width - 60 * s, 24 * s),
            (captures == 1 ? "Caught 1 time · " : "Caught " + captures + " times · ") + route, note);
        GUI.Label(new Rect(panel.x + 20 * s, panel.y + 194 * s, panel.width - 40 * s, 24 * s),
            LevelRatingRules.FormatBreakdown(ratingView), note);

        float w = 150 * s, h = 46 * s, g = 20 * s, bx = panel.x + (panel.width - (3 * w + 2 * g)) / 2, by = panel.y + panel.height - (28 * s + h);
        Button(new Rect(bx, by, w, h), "Continue", s, () => Go(() => LoadingScreenController.OpenLoadingScene("LevelSelection")));
        Button(new Rect(bx + w + g, by, w, h), "Replay", s, () => Go(() =>
        {
            if (MenuSceneNavigation.LoadSceneAsync(gameObject.scene.name) == null) SceneManager.LoadScene(gameObject.scene.name);
        }));
        Button(new Rect(bx + 2 * (w + g), by, w, h), "Exit", s, () => Go(MenuSceneNavigation.OpenMainMenu));
    }

    void Go(System.Action open)
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        // Keep the rating visible and input blocked until the old scene is unloaded.
        Time.timeScale = 1f;
        open();
    }

    void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        Completed = false;
        SearchUIState.InteractionBlocked = false;
    }

    void Button(Rect r, string label, float s, System.Action click)
    {
        bool hover = r.Contains(Event.current.mousePosition) && !navigating;
        var bg = hover && selectedButtonTexture ? selectedButtonTexture : normalButtonTexture;
        if (bg) GUI.DrawTexture(r, bg, ScaleMode.StretchToFill, true); else GUI.Box(r, GUIContent.none);
        GUI.Label(r, label, Style(20, s, CreamText, true));
        if (!navigating && GUI.Button(r, GUIContent.none, GUIStyle.none)) click();
    }

    static GUIStyle Style(int size, float s, Color c, bool bold) => GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
    {
        fontSize = Mathf.Max(1, Mathf.RoundToInt(size * s)), fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
        alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip, normal = { textColor = c }
    });

    static string Clock(float t) { int v = Mathf.Max(0, Mathf.RoundToInt(t)); return (v / 60).ToString("00") + ":" + (v % 60).ToString("00"); }
}
