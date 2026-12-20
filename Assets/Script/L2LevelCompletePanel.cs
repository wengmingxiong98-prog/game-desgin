using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Level 2 completion panel, styled like Level 1's: records the stars in LevelProgress, then
/// 继续 -> Level Selection, 重玩 -> reload L2_House, 退出 -> Main Menu.
/// Stars (placeholder rule): escaped ★ / never caught ★ / escaped within the time target ★.
/// </summary>
public sealed class L2LevelCompletePanel : MonoBehaviour
{
    public static bool Completed { get; private set; }
    /// <summary>Time target for the time star; the HUD countdown counts down from it.</summary>
    public static float TimeTargetSeconds { get; private set; } = 300f;
    public static float EscapeSeconds => seconds;
    static string route; static int stars; static float seconds; static bool neverCaught;

    [Header("UI Art")]
    [SerializeField] private Texture2D panelTexture;
    [SerializeField] private Texture2D normalButtonTexture;
    [SerializeField] private Texture2D selectedButtonTexture;
    [SerializeField] private Texture2D filledStarTexture;
    [SerializeField] private Texture2D emptyStarTexture;

    [Header("Social-Death Cutscene (shown before rating)")]
    [SerializeField] private Texture2D cutsceneTexture; // L2_Dad_Doge

    [Header("Rules")]
    [Tooltip("逃脱用时不超过这个秒数得一颗星。")]
    [SerializeField] private float timeTargetSeconds = 300f;
    [SerializeField] private string titleText = "L2 通关";
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);

    static readonly Color CreamText = new Color32(255, 232, 185, 255);
    static readonly Color DarkBrownText = new Color32(58, 37, 24, 255);
    static L2LevelCompletePanel instance;
    bool navigating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Completed = false; LevelCompleteCutscene.Reset(); }

    void Awake() { instance = this; Completed = false; SearchUIState.InteractionBlocked = false; TimeTargetSeconds = timeTargetSeconds; LevelCompleteCutscene.Reset(); }

    /// <summary>Called by L2FrontDoorRoute when the player gets out.</summary>
    public static void Complete(string how)
    {
        if (Completed) return;
        Completed = true;
        LevelSuccessAudio.Play();
        route = how;
        seconds = L2HUD.ElapsedSeconds;
        var bridge = LevelHUDBridge.Instance;
        neverCaught = bridge == null || bridge.RemainingChances >= bridge.MaximumChances;
        float target = TimeTargetSeconds;
        stars = 1 + (neverCaught ? 1 : 0) + (seconds <= target ? 1 : 0);
        GameSession.RecordLevelTime(2, seconds);
        LevelProgress.CompleteLevel(2, stars);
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

        float star = 40 * s, gap = 14 * s, x0 = panel.x + (panel.width - (3 * star + 2 * gap)) / 2;
        for (int i = 0; i < 3; i++)
        {
            var tex = i < stars ? filledStarTexture : emptyStarTexture;
            if (tex) GUI.DrawTexture(new Rect(x0 + i * (star + gap), panel.y + 78 * s, star, star), tex, ScaleMode.ScaleToFit, true);
        }

        var stats = Style(20, s, DarkBrownText, true);
        GUI.Label(new Rect(panel.x + 62 * s, panel.y + 134 * s, 220 * s, 32 * s), "用时  " + Clock(seconds), stats);
        GUI.Label(new Rect(panel.x + 338 * s, panel.y + 134 * s, 220 * s, 32 * s), neverCaught ? "没被抓到" : "被抓到过", stats);
        var note = Style(14, s, new Color(.36f, .28f, .21f, .95f), false);
        GUI.Label(new Rect(panel.x + 30 * s, panel.y + 170 * s, panel.width - 60 * s, 24 * s), route, note);
        float target = timeTargetSeconds;
        GUI.Label(new Rect(panel.x + 30 * s, panel.y + 194 * s, panel.width - 60 * s, 24 * s),
            "评分规则占位：逃脱★ / 没被抓到★ / 用时≤" + Clock(target) + "★", note);

        float w = 150 * s, h = 46 * s, g = 20 * s, bx = panel.x + (panel.width - (3 * w + 2 * g)) / 2, by = panel.y + panel.height - (28 * s + h);
        Button(new Rect(bx, by, w, h), "继续", s, () => Go(() => LoadingScreenController.OpenLoadingScene("LevelSelection")));
        Button(new Rect(bx + w + g, by, w, h), "重玩", s, () => Go(() =>
        {
            if (MenuSceneNavigation.LoadSceneAsync(gameObject.scene.name) == null) SceneManager.LoadScene(gameObject.scene.name);
        }));
        Button(new Rect(bx + 2 * (w + g), by, w, h), "退出", s, () => Go(MenuSceneNavigation.OpenMainMenu));
    }

    void Go(System.Action open)
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        Completed = false;
        SearchUIState.InteractionBlocked = false;
        Time.timeScale = 1f;
        open();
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
