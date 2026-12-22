using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 hidden route: after collecting all 3 textbooks, pressing Q near the desk switches the
/// player into a study animation. There is no progress UI; study time runs in the
/// background and any key press interrupts it. When the timer completes the
/// GoodStudentEnding scene opens.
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

    private State state = State.Idle;
    private float studyStartedAt;
    private int studyStartedFrame = -1;
    private PlayerMovement studyingPlayer;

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
    public void BeginStudy(PlayerMovement player = null)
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
        state = State.Studying;

        SearchUIState.InteractionBlocked = true;
        studyingPlayer.SetStudyState(true);
    }

    private void CancelStudy()
    {
        if (state != State.Studying) return;

        state = State.Idle;
        if (studyingPlayer != null)
            studyingPlayer.SetStudyState(false);
        studyingPlayer = null;
        SearchUIState.InteractionBlocked = false;
    }

    private void EnterEnding()
    {
        if (state != State.Studying) return;

        state = State.Ending;
        L1LevelStats.Stop();

        // Return the player to Idle, then keep movement locked while the ending scene loads.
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

    private static PlayerMovement FindActivePlayer()
    {
        var players = Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                return players[i];
        return null;
    }
}
