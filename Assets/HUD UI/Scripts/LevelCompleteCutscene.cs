using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Full-screen social-death cutscene shown after a level is completed and before the star-rating panel.
/// L1 uses the Mom-with-milk illustration; L2 uses the Dad-walking-Doge illustration.
/// Click or press Space / Enter / E / Esc to continue to the rating panel.
/// </summary>
public static class LevelCompleteCutscene
{
    private static Texture2D image;
    private static bool active;
    private static bool dismissed;
    private static float shownAt;
    private static GUIStyle hintStyle;

    public static bool IsShowing => active && !dismissed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Reset();

    public static void Reset()
    {
        active = false;
        dismissed = false;
        image = null;
        shownAt = 0f;
    }

    public static void Show(Texture2D texture)
    {
        Reset();
        image = texture;
        active = texture != null;
        shownAt = Time.unscaledTime;
        if (active) LevelHUDBridge.Instance?.Hud?.SetCutsceneState(true);
    }

    public static void Draw()
    {
        if (!IsShowing) return;

        GUI.depth = -120;
        GameUIFont.Apply();

        float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 3f);
        float fade = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.35f);

        Color old = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        if (image != null)
        {
            float aspect = (float)image.width / Mathf.Max(1, image.height);
            float w = Screen.width;
            float h = w / Mathf.Max(0.01f, aspect);
            if (h > Screen.height) { h = Screen.height; w = h * aspect; }
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(rect, image, ScaleMode.ScaleToFit, true);
        }
        GUI.color = old;

        // Continue hint at the bottom centre.
        if (hintStyle == null)
        {
            hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color32(255, 232, 185, 255) }
            });
        }
        hintStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(16f * s));
        float hintW = 320f * s;
        float hintH = 42f * s;
        var hintRect = new Rect((Screen.width - hintW) * 0.5f, Screen.height - 72f * s, hintW, hintH);
        GUI.color = new Color(0f, 0f, 0f, 0.55f * fade);
        GUI.DrawTexture(hintRect, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, fade);
        GUI.Label(hintRect, "Click or press Space to continue", hintStyle);
        GUI.color = old;

        bool clicked = Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        bool key = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
            key = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                  kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
#endif
        if (Time.unscaledTime - shownAt >= 0.25f && (clicked || key))
        {
            dismissed = true;
            LevelHUDBridge.Instance?.Hud?.SetCutsceneState(false);
        }
    }
}
