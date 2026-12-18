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

        // Hover / active / focused states still swap the button background, but text stays the
        // normal text color (no white text on mouse focus).
        var button = skin.button;
        if (button != null)
        {
            Color textColor = button.normal.textColor;
            if (button.hover.textColor != textColor) button.hover.textColor = textColor;
            if (button.active.textColor != textColor) button.active.textColor = textColor;
            if (button.focused.textColor != textColor) button.focused.textColor = textColor;
        }
    }

    private static void ApplyFont(GUIStyle style, Font font)
    {
        if (style != null && style.font != font) style.font = font;
    }
}
