using UnityEngine;

/// <summary>
/// Minimal L1 completion overlay. Shown after the player interacts with the already-unlocked door.
/// Replace with the real level-complete UI later.
/// </summary>
public sealed class L1LevelCompletePanel : MonoBehaviour
{
    public static bool Completed { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Completed = false;
        SearchUIState.InteractionBlocked = false;
    }

    public static void Complete()
    {
        if (Completed) return;
        Completed = true;
        SearchUIState.InteractionBlocked = true;

        if (SearchContainerUI.Instance != null)
            SearchContainerUI.Instance.Close();

        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
            if (players[i] != null && players[i].isActiveAndEnabled)
                players[i].SetMovementLocked(true);
    }

    private void OnGUI()
    {
        if (!Completed) return;

        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 44,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, Screen.height * 0.36f, Screen.width, 70f), "L1 通关", title);

        var subtitle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleCenter
        };
        subtitle.normal.textColor = new Color(0.9f, 0.95f, 1f);
        GUI.Label(new Rect(0f, Screen.height * 0.36f + 78f, Screen.width, 40f),
            "你打开了卧室门。L1 测试流程完成。", subtitle);
    }
}
