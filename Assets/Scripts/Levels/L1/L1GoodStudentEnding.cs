using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 hidden route: after collecting all 3 textbooks, pressing Q near the desk switches the
/// player into a study animation. There is no progress UI; study time runs in the
/// background and any key press interrupts it. When the timer completes the placeholder
/// Good Student ending is shown with Exit Game / Return to Main Menu.
/// </summary>
public sealed class L1GoodStudentEnding : MonoBehaviour
{
    public static L1GoodStudentEnding Instance { get; private set; }
    public static bool Active => Instance != null && Instance.state != State.Idle;

    private enum State
    {
        Idle,
        Studying,
        Ending
    }

    [Header("Study (hidden route, background timer only)")]
    [Tooltip("后台学习时长（秒）；学满后触发 Good Student 结局。")]
    [SerializeField, Min(0.1f)] private float studyDurationSeconds = 4.5f;

    [Header("UI Art — Good Student Ending")]
    [SerializeField] private Texture2D panelTexture;          // popup_panel
    [SerializeField] private Texture2D normalButtonTexture;   // normal_button
    [SerializeField] private Texture2D selectedButtonTexture; // selected_button

    [Header("Texts — Good Student Ending (placeholder)")]
    [SerializeField] private string endingTitle = "Good Student Ending (placeholder)";
    [TextArea]
    [SerializeField] private string endingDescription =
        "You did not climb out the window or pick any locks.\nMom was touched when she checked on you and ended your grounding.\n(Final ending scene to be added by the team)";
    [SerializeField] private string mainMenuLabel = "Main Menu";
    [SerializeField] private string exitLabel = "Quit Game";

    [Header("Colors")]
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);
    [SerializeField] private Color bodyColor = new Color32(58, 37, 24, 255);
    [SerializeField] private Color buttonTextColor = new Color32(255, 232, 185, 255);
    [SerializeField, Range(0f, 1f)] private float overlayAlpha = 0.68f;

    [Header("Layout — Ending Panel (reference 1280x720 px)")]
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [SerializeField] private float panelWidth = 620f;
    [SerializeField] private float panelHeight = 355f;
    [SerializeField] private float titleTop = 24f;
    [SerializeField] private int titleFontSize = 28;
    [SerializeField] private float endingBodyTop = 96f;
    [SerializeField] private float endingBodyHeight = 120f;
    [SerializeField] private int endingBodyFontSize = 18;
    [SerializeField] private float buttonWidth = 180f;
    [SerializeField] private float buttonHeight = 46f;
    [SerializeField] private float buttonGap = 24f;
    [SerializeField] private float buttonBottomMargin = 30f;
    [SerializeField] private int buttonFontSize = 20;

    private State state = State.Idle;
    private float studyStartedAt;
    private int studyStartedFrame = -1;
    private AlexMovement studyingPlayer;
    private bool navigating;

    public float StudyDurationSeconds => studyDurationSeconds;
    public bool IsStudying => state == State.Studying;
    public bool IsEnding => state == State.Ending;

    public float StudyProgress
    {
        get
        {
            if (state != State.Studying) return state == State.Ending ? 1f : 0f;
            return Mathf.Clamp01((Time.unscaledTime - studyStartedAt) / Mathf.Max(0.1f, studyDurationSeconds));
        }
    }

    private void Awake()
    {
        Instance = this;
        state = State.Idle;
        navigating = false;
        studyingPlayer = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Starts the hidden study timer. Requires all 3 L1 textbooks collected.
    /// The player switches to the study animation and is locked in place.
    /// </summary>
    public void BeginStudy(AlexMovement player = null)
    {
        if (state != State.Idle) return;
        if (L1LevelCompletePanel.Completed) return;
        if (L1LevelStats.Collectibles < L1LevelStats.CollectibleGoal && !GameTestMode.AllConditionsTrue) return;

        if (player == null)
            player = FindActivePlayer();
        if (player == null || !player.isActiveAndEnabled || player.IsHiding) return;

        if (CraftingUI.IsOpen && CraftingUI.Instance != null)
            CraftingUI.Instance.Close();
        if (SearchContainerUI.IsOpen && SearchContainerUI.Instance != null)
            SearchContainerUI.Instance.Close();

        studyingPlayer = player;
        studyStartedAt = Time.unscaledTime;
        studyStartedFrame = Time.frameCount;
        navigating = false;
        state = State.Studying;

        SearchUIState.InteractionBlocked = true;
        studyingPlayer.SetStudyState(true);
    }

    private void CancelStudy()
    {
        if (state != State.Studying) return;

        state = State.Idle;
        navigating = false;
        if (studyingPlayer != null)
            studyingPlayer.SetStudyState(false);
        studyingPlayer = null;
        SearchUIState.InteractionBlocked = false;
    }

    private void EnterEnding()
    {
        if (state != State.Studying) return;

        state = State.Ending;
        navigating = false;
        L1LevelStats.Stop();

        // Return the player to Idle, then keep movement locked behind the ending panel.
        if (studyingPlayer != null)
        {
            studyingPlayer.SetStudyState(false);
            studyingPlayer.SetMovementLocked(true);
        }

        HouseArrest.HUDUI.MissThePartyScreen.OpenGoodStudentEnding();
    }

    private void Update()
    {
        if (state != State.Studying) return;

        // Ignore the Q key event that started study on this exact frame.
        if (Time.frameCount <= studyStartedFrame) return;

        // Any key press interrupts study immediately and returns to Idle.
        if (AnyKeyPressedThisFrame())
        {
            CancelStudy();
            return;
        }

        if (Time.unscaledTime - studyStartedAt >= Mathf.Max(0.1f, studyDurationSeconds))
            EnterEnding();
    }

    private static bool AnyKeyPressedThisFrame()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            return true;

        var mouse = Mouse.current;
        if (mouse != null &&
            (mouse.leftButton.wasPressedThisFrame ||
             mouse.rightButton.wasPressedThisFrame ||
             mouse.middleButton.wasPressedThisFrame))
            return true;

        return false;
    }

    private void OnGUI()
    {
        GUI.depth = -100;
        GameUIFont.Apply();
        // Hidden route: no study progress panel or progress bar. Only the ending screen is shown.
        if (state != State.Ending) return;

        float s = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, overlayAlpha);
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

        DrawEndingView(panel, s);
    }

    private void DrawEndingView(Rect panel, float s)
    {
        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = titleColor }
        });
        GUI.Label(new Rect(panel.x + 30f * s, panel.y + titleTop * s, panel.width - 60f * s, 46f * s),
            endingTitle, titleStyle);

        var bodyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(endingBodyFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = bodyColor }
        });
        GUI.Label(new Rect(panel.x + 50f * s, panel.y + endingBodyTop * s,
                panel.width - 100f * s, endingBodyHeight * s),
            endingDescription, bodyStyle);

        float btnW = buttonWidth * s;
        float btnH = buttonHeight * s;
        float gap = buttonGap * s;
        float totalW = 2f * btnW + gap;
        float startX = panel.x + (panel.width - totalW) * 0.5f;
        float btnY = panel.y + panel.height - (buttonBottomMargin * s + btnH);

        DrawButton(new Rect(startX, btnY, btnW, btnH), mainMenuLabel, ReturnToMainMenu);
        DrawButton(new Rect(startX + btnW + gap, btnY, btnW, btnH), exitLabel, ExitGame);
    }

    private void DrawButton(Rect rect, string label, System.Action onClick)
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
            normal = { textColor = buttonTextColor }
        });
        GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height), label, style);

        if (!navigating && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            onClick();
    }

    private void ReturnToMainMenu()
    {
        if (navigating) return;
        navigating = true;
        MenuClickAudio.Play();
        // Clear the input gate before leaving the scene so the main menu is not blocked.
        SearchUIState.InteractionBlocked = false;
        MenuSceneNavigation.OpenMainMenu();
    }

    private void ExitGame()
    {
        if (navigating) return;
        navigating = true;
        StartCoroutine(QuitAfterClick(MenuClickAudio.Play()));
    }

    private IEnumerator QuitAfterClick(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private static AlexMovement FindActivePlayer()
    {
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                return players[i];
        return null;
    }
}
