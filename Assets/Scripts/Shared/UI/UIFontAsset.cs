using UnityEngine;

/// <summary>
/// Small Resources asset that points at the project's pixel UI font, so runtime IMGUI
/// scripts can apply it without putting the (large) font file itself inside Resources.
/// </summary>
public sealed class UIFontAsset : ScriptableObject
{
    public Font font;
}
