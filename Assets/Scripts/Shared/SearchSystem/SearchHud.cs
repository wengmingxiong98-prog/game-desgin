using UnityEngine;

/// <summary>
/// In-game HUD inventory bar (bottom-right), following the UI proposal's "背包 4/6 格" HUD element.
/// Shows the active character's backpack slots with the imported portrait_frame cells.
/// Click the bar (or press Tab / B) to open the detailed backpack panel.
/// </summary>
public sealed class SearchHud : MonoBehaviour
{
    [Header("UI Art")]
    [SerializeField] private Texture2D slotFrameTexture; // portrait_frame
    [SerializeField] private Texture2D emptySlotIcon;    // 14_Empty_Star
    [SerializeField] private Texture2D backpackIcon;     // icon_folder

    [Header("Layout — HUD Inventory Bar (reference 1280x720 px)")]
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [SerializeField] private float rightMargin = 32f;
    [SerializeField] private float bottomMargin = 24f;
    [SerializeField] private float padding = 10f;
    [SerializeField] private Vector2 slotSize = new Vector2(56f, 56f);
    [SerializeField] private float slotGap = 6f;
    [SerializeField] private float headerHeight = 26f;
    [SerializeField] private float headerGap = 4f;
    [SerializeField] private float slotIconSize = 38f;
    [SerializeField] private Vector2 headerIconSize = new Vector2(22f, 22f);
    [SerializeField] private int titleFontSize = 16;
    [Tooltip("HUD 物品栏标题文字颜色（背包 used/capacity）。")]
    [SerializeField] private Color titleColor = new Color32(255, 232, 185, 255);
    [SerializeField] private int hintFontSize = 12;

    private static readonly Color DarkBrownText = new Color32(58, 37, 24, 255);

    private void OnGUI()
    {
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }

    private void DrawIcon(Texture2D tex, Rect rect)
    {
        if (tex == null) return;
        GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
    }

    private void DrawSprite(Sprite sprite, Rect rect)
    {
        if (sprite == null) return;
        Texture2D tex = sprite.texture;
        if (tex == null) return;
        Rect tr = sprite.textureRect;
        if (tr.width <= 0f || tr.height <= 0f)
            tr = new Rect(0f, 0f, tex.width, tex.height);
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        GUI.DrawTextureWithTexCoords(rect, tex, uv, true);
    }
}
