using UnityEngine;

/// <summary>
/// Applies the imported FusionPixel font to all IMGUI (OnGUI) UI and keeps button hover/focus
/// highlighting on the button background only — button text keeps its normal color instead of
/// turning white when the mouse hovers or focuses it.
/// </summary>
public static class GameUIFont
{
    private const string ResourcePath = "UIFont";
#if UNITY_EDITOR
    private const string EditorFontPath = "Assets/Fonts/FusionPixel/fusion-pixel-12px-proportional-zh_hans.ttf";
#endif

    private static Font cachedFont;
    private static bool fontLoaded;

    public static Font Font
    {
        get
        {
            if (fontLoaded) return cachedFont;
            fontLoaded = true;

            var asset = Resources.Load<UIFontAsset>(ResourcePath);
            if (asset != null) cachedFont = asset.font;
#if UNITY_EDITOR
            if (cachedFont == null)
                cachedFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(EditorFontPath);
#endif
            return cachedFont;
        }
    }

    /// <summary>Call at the start of every OnGUI method.</summary>
    public static void Apply()
    {
        var skin = GUI.skin;
        if (skin == null) return;

        var font = Font;
        if (font != null)
        {
            if (skin.font != font) skin.font = font;
            ApplyFont(skin.box, font);
            ApplyFont(skin.label, font);
            ApplyFont(skin.button, font);
            ApplyFont(skin.toggle, font);
            ApplyFont(skin.textField, font);
            ApplyFont(skin.textArea, font);
            ApplyFont(skin.window, font);
            ApplyFont(skin.horizontalSlider, font);
            ApplyFont(skin.verticalSlider, font);
            ApplyFont(skin.horizontalScrollbar, font);
            ApplyFont(skin.verticalScrollbar, font);
        }

        // Hover / active / focused states still swap the background, but text keeps its normal
        // color (no white/black text when the mouse hovers over a control).
        KeepTextColor(skin.button);
        KeepTextColor(skin.box);
        KeepTextColor(skin.label);
    }

    /// <summary>
    /// Copies the style's normal text color to every interactive state so a label, box or button
    /// does not recolor its text when the mouse hovers or presses it. Call this on every custom
    /// GUIStyle that overrides normal.textColor (GUI.Label also uses hover/active states in
    /// Unity's IMGUI, so setting only normal.textColor turns text white on hover).
    /// </summary>
    public static GUIStyle KeepTextColor(GUIStyle style)
    {
        if (style == null) return style;
        CopyTextColor(style.normal, style.hover);
        CopyTextColor(style.normal, style.active);
        CopyTextColor(style.normal, style.focused);
        CopyTextColor(style.onNormal, style.onHover);
        CopyTextColor(style.onNormal, style.onActive);
        CopyTextColor(style.onNormal, style.onFocused);
        return style;
    }

    private static void CopyTextColor(GUIStyleState from, GUIStyleState to)
    {
        if (from == null || to == null) return;
        if (to.textColor != from.textColor) to.textColor = from.textColor;
    }

    private static void ApplyFont(GUIStyle style, Font font)
    {
        if (style != null && style.font != font) style.font = font;
    }
}
