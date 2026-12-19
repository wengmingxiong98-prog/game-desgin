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
        GUI.depth = 5;
        GameUIFont.Apply(); if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
            return;
        if (LevelHUDBridge.IsActive) return;   // the shared HUD shows the inventory

        PlayerBackpack inventory = PlayerBackpack.Instance;
        if (inventory == null || !inventory.isActiveAndEnabled)
        {
            var all = Object.FindObjectsByType<PlayerBackpack>(FindObjectsSortMode.None);
            inventory = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].isActiveAndEnabled)
                {
                    inventory = all[i];
                    break;
                }
            }
        }
        if (inventory == null) return;

        float s = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        int capacity = Mathf.Max(1, inventory.Capacity);
        float slotsWidth = capacity * slotSize.x + Mathf.Max(0, capacity - 1) * slotGap;
        float barWidth = padding * 2f + slotsWidth;
        float barHeight = padding * 2f + headerHeight + headerGap + slotSize.y;

        var barRect = new Rect(
            Screen.width - (rightMargin + barWidth) * s,
            Screen.height - (bottomMargin + barHeight) * s,
            barWidth * s,
            barHeight * s);

        Color oldColor = GUI.color;

        // Dark panel with a warm outline so the bar reads on both dark and bright rooms.
        GUI.color = new Color(1f, 0.91f, 0.75f, 0.42f);
        GUI.DrawTexture(barRect, Texture2D.whiteTexture);
        var inner = new Rect(barRect.x + 2f * s, barRect.y + 2f * s, barRect.width - 4f * s, barRect.height - 4f * s);
        GUI.color = new Color(0.12f, 0.08f, 0.05f, 0.72f);
        GUI.DrawTexture(inner, Texture2D.whiteTexture);
        GUI.color = oldColor;

        // Header: folder icon + "背包 used/capacity" + Tab/B hint.
        float headerY = barRect.y + padding * s;
        float iconW = headerIconSize.x * s;
        float iconH = headerIconSize.y * s;
        DrawIcon(backpackIcon, new Rect(barRect.x + padding * s, headerY + (headerHeight * s - iconH) * 0.5f, iconW, iconH));

        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = titleColor }
        });
        GUI.Label(new Rect(barRect.x + (padding + 26f) * s, headerY, barRect.width * 0.55f, headerHeight * s),
            "背包 " + inventory.UsedSlots + "/" + capacity, titleStyle);

        var hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(hintFontSize * s)),
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = new Color(1f, 1f, 1f, 0.66f) }
        });
        GUI.Label(new Rect(barRect.x + barRect.width - (padding + 62f) * s, headerY, 60f * s, headerHeight * s),
            "Tab/B", hintStyle);

        // Slots: portrait_frame cells with item icons.
        float slotsX = barRect.x + padding * s;
        float slotsY = barRect.y + (padding + headerHeight + headerGap) * s;
        for (int i = 0; i < capacity; i++)
        {
            var slotRect = new Rect(
                slotsX + i * (slotSize.x + slotGap) * s,
                slotsY,
                slotSize.x * s,
                slotSize.y * s);

            if (slotFrameTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(slotRect, slotFrameTexture, ScaleMode.StretchToFill, true);
            }
            else
            {
                GUI.Box(slotRect, GUIContent.none);
            }

            SearchItemType item = inventory.GetSlot(i);
            if (item == SearchItemType.None)
            {
                if (emptySlotIcon != null)
                {
                    float emptySize = 18f * s;
                    GUI.color = new Color(1f, 1f, 1f, 0.32f);
                    DrawIcon(emptySlotIcon, new Rect(
                        slotRect.x + (slotRect.width - emptySize) * 0.5f,
                        slotRect.y + (slotRect.height - emptySize) * 0.5f,
                        emptySize, emptySize));
                }
            }
            else
            {
                Sprite icon = SearchItemDatabase.Instance != null ? SearchItemDatabase.Instance.GetIcon(item) : null;
                if (icon != null)
                {
                    float iconSize = slotIconSize * s;
                    DrawSprite(icon, new Rect(
                        slotRect.x + (slotRect.width - iconSize) * 0.5f,
                        slotRect.y + (slotRect.height - iconSize) * 0.5f,
                        iconSize, iconSize));
                }
                else
                {
                    string name = SearchItemDatabase.Instance != null
                        ? SearchItemDatabase.Instance.GetDisplayName(item)
                        : SearchItemNames.DisplayName(item);
                    var itemStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
                    {
                        fontSize = Mathf.Max(1, Mathf.RoundToInt(12f * s)),
                        alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = DarkBrownText }
                    });
                    GUI.Label(slotRect, name, itemStyle);
                }
            }
            GUI.color = oldColor;
        }

        // Clicking the HUD bar opens the detailed backpack panel.
        if (GUI.Button(barRect, GUIContent.none, GUIStyle.none))
        {
            var player = inventory.GetComponent<AlexMovement>();
            if (SearchContainerUI.Instance != null && player != null &&
                !player.IsHiding && !player.MovementLocked)
            {
                SearchContainerUI.Instance.OpenBackpack(player, inventory);
            }
        }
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
