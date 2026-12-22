using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Two-panel L1 loot UI. Left = player backpack (4 slots), right = searched container (4 slots).
/// Uses the imported MenuUI artwork: portrait_frame as slots, popup_panel rotated vertically as
/// panel background, plus small MenuUI icons for headers, drag handle, close button and empty slots.
///
/// All layout values are exposed in the Inspector and use 1280x720 reference coordinates.
/// Positions marked "relative to panel/slot" are offsets from that object's top-left corner.
/// </summary>
public sealed class SearchContainerUI : MonoBehaviour
{
    public static SearchContainerUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    [Header("UI Art")]
    [SerializeField] private Texture2D slotFrameTexture;   // portrait_frame
    [SerializeField] private Texture2D panelTexture;       // popup_panel (drawn rotated 90 degrees)
    [SerializeField] private Texture2D backpackIcon;       // icon_folder
    [SerializeField] private Texture2D containerIcon;      // 18_Storage_Icon
    [SerializeField] private Texture2D closeIcon;          // icon_quit
    [SerializeField] private Texture2D closeButtonNormalTexture;  // back_normal
    [SerializeField] private Texture2D closeButtonPressedTexture; // back_pressed
    [SerializeField] private Texture2D emptySlotIcon;      // 14_Empty_Star
    [SerializeField] private Texture2D safeBoxIcon;        // 15_Lock_Icon

    [Header("Layout — Panels (reference 1280x720 px)")]
    [Tooltip("Reference resolution used to scale every layout coordinate below.")]
    [SerializeField] private float referenceScreenWidth = 1280f;
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [Tooltip("Panel width (height comes from panelHeight so the rotated popup_panel can be stretched directly).")]
    [SerializeField] private float panelWidth = 304f;
    [SerializeField] private float panelHeight = 534f;
    [Tooltip("Top-left corner of the left (backpack) panel in 1280x720 space.")]
    [SerializeField] private Vector2 leftPanelPosition = new Vector2(48f, 93f);
    [Tooltip("Top-left corner of the right (container) panel at 1280 width. Kept right-anchored on wider screens.")]
    [SerializeField] private Vector2 rightPanelPosition = new Vector2(928f, 93f);
    [Tooltip("Height of the title area that can be dragged to move a panel.")]
    [SerializeField] private float titleDragHeight = 98f;

    [Header("Layout — 6-Slot Backpack (Nina, reference 1280x720 px)")]
    [SerializeField] private float sixSlotPanelHeight = 555f;
    [SerializeField] private Vector2 sixSlotPanelPosition = new Vector2(48f, 82f);

    [Header("Layout — Backpack Only (Tab / B, reference 1280x720 px)")]
    [SerializeField] private Vector2 backpackOnlyPanelPosition = new Vector2(488f, 93f);

    [Header("Layout — Multi-Section Panel (Bed + Safe Box, reference 1280x720 px)")]
    [SerializeField] private float multiSectionPanelWidth = 436f;
    [SerializeField] private float multiSectionPanelHeight = 587f;
    [SerializeField] private Vector2 multiSectionPanelPosition = new Vector2(796f, 66f);
    [SerializeField] private Vector2 multiSectionIconOffset = new Vector2(60f, 75f);
    [SerializeField] private Vector2 multiSectionTitleOffset = new Vector2(102f, 65f);
    [SerializeField] private Vector2 multiSectionCountOffset = new Vector2(320f, 69f);
    [SerializeField] private Vector2 multiSectionFirstGridPosition = new Vector2(93f, 128f);
    [SerializeField] private Vector2 secondSectionIconOffset = new Vector2(60f, 390f);
    [SerializeField] private Vector2 secondSectionTitleOffset = new Vector2(102f, 380f);
    [SerializeField] private Vector2 secondSectionCountOffset = new Vector2(320f, 384f);
    [SerializeField] private float secondSectionGridY = 424f;
    [SerializeField] private float secondSectionGridXOffset = 0f;
    [SerializeField] private int secondSectionMaxColumns = 3;

    [Header("Layout — Panel Header (relative to panel top-left)")]
    [SerializeField] private Vector2 headerIconOffset = new Vector2(38f, 43f);
    [SerializeField] private Vector2 headerIconSize = new Vector2(34f, 36f);
    [SerializeField] private Vector2 titleOffset = new Vector2(80f, 38f);
    [SerializeField] private Vector2 titleSize = new Vector2(112f, 44f);
    [SerializeField] private int titleFontSize = 21;
    [Tooltip("标题文字颜色（背包 / 容器标题，以及多区域面板当前选中的区域标题）。")]
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);
    [Tooltip("多区域面板（床 / Safe Box）中未选中的区域标题颜色。")]
    [SerializeField] private Color inactiveSectionTitleColor = new Color32(102, 74, 52, 255);
    [SerializeField] private Vector2 countOffset = new Vector2(192f, 43f);
    [SerializeField] private Vector2 countSize = new Vector2(46f, 36f);
    [Tooltip("x/y 数量字体是否跟随标题字体大小（titleFontSize）。")]
    [SerializeField] private bool syncCountFontSizeWithTitle = true;
    [Tooltip("关闭同步（syncCountFontSizeWithTitle = false）后，x/y 单独使用的字体大小。")]
    [SerializeField] private int countFontSize = 21;

    [Header("Layout — Slot Grid (relative to panel top-left)")]
    [Tooltip("Top-left of the first slot.")]
    [SerializeField] private Vector2 gridPosition = new Vector2(27f, 128f);
    [SerializeField] private Vector2 slotSize = new Vector2(118f, 118f);
    [SerializeField] private float slotGap = 14f;
    [SerializeField] private int gridColumns = 2;

    [Header("Layout — Slot Contents (relative to slot top-left)")]
    [SerializeField] private Vector2 emptyIconPosition = new Vector2(44f, 29f);
    [SerializeField] private float emptyIconSize = 30f;
    [SerializeField] private Vector2 emptyLabelPosition = new Vector2(4f, 71f);
    [SerializeField] private Vector2 emptyLabelSize = new Vector2(110f, 22f);
    [SerializeField] private int emptyLabelFontSize = 14;
    [SerializeField] private Vector2 itemIconPosition = new Vector2(32f, 13f);
    [SerializeField] private Vector2 itemIconSize = new Vector2(54f, 54f);
    [SerializeField] private Vector2 itemLabelPosition = new Vector2(6f, 72f);
    [SerializeField] private Vector2 itemLabelSize = new Vector2(106f, 22f);
    [SerializeField] private int itemLabelFontSize = 14;

    [Header("Layout — Close Button (reference 1280x720 px, right-anchored)")]
    [SerializeField] private Vector2 closeButtonPosition = new Vector2(1108f, 24f);
    [SerializeField] private Vector2 closeButtonSize = new Vector2(128f, 42f);
    [Tooltip("缩放关闭按钮背景（back_normal / back_pressed）的显示大小，1 = 原始大小；以按钮中心缩放，不影响点击区域。")]
    [SerializeField, Min(0.1f)] private float closeButtonBackgroundScale = 1f;
    [SerializeField] private Vector2 closeIconOffset = new Vector2(18f, 8f);
    [SerializeField] private Vector2 closeIconSize = new Vector2(26f, 26f);
    [SerializeField] private Vector2 closeLabelOffset = new Vector2(44f, 0f);
    [SerializeField] private Vector2 closeLabelSize = new Vector2(78f, 42f);
    [SerializeField] private int closeLabelFontSize = 17;

    [Header("Layout — Hint and Status (offsets from bottom / screen center)")]
    [SerializeField] private float hintOffsetFromBottom = 58f;
    [SerializeField] private float hintHeight = 28f;
    [SerializeField] private int hintFontSize = 17;
    [SerializeField] private float statusOffsetFromBottom = 118f;
    [SerializeField] private float statusWidth = 430f;
    [SerializeField] private float statusHeight = 42f;
    [SerializeField] private int statusFontSize = 20;

    [Header("Messages")]
    [SerializeField] private float messageSeconds = 2.5f;

    private static readonly Color CreamText = new Color32(255, 232, 185, 255);
    private static readonly Color DarkBrownText = new Color32(58, 37, 24, 255);

    private bool isOpen;
    private PlayerMovement player;
    private PlayerBackpack inventory;
    private SearchContainer container;
    private string status;
    private float statusUntil;

    private Rect inventoryPanelRect;
    private Rect containerPanelRect;
    private bool positionsReady;
    private bool draggingInventory;
    private bool draggingContainer;
    private bool closeButtonHeld;
    private Vector2 dragOffset;
    private float uiScale = 1f;
    private int activeContainerSection;

    private void Awake()
    {
        Instance = this;
    }

    private void OnValidate()
    {
        // Re-apply panel positions when Inspector values are edited.
        positionsReady = false;
    }

    public void Open(PlayerMovement activePlayer, PlayerBackpack playerInventory, SearchContainer searchContainer)
    {
        if (isOpen || CraftingUI.IsOpen || activePlayer == null || playerInventory == null || searchContainer == null)
            return;

        player = activePlayer;
        inventory = playerInventory;
        container = searchContainer;
        // Refresh in case the character was switched while the scene was already loaded.
        inventory.RefreshCapacity();
        container.RefreshForSelectedCharacter();
        activeContainerSection = 0;
        positionsReady = false;
        isOpen = true;
        status = string.Empty;
        player.SetMovementLocked(true);
    }

    /// <summary>Opens the backpack alone (Tab / B shortcut), without any searched container.</summary>
    public void OpenBackpack(PlayerMovement activePlayer, PlayerBackpack playerInventory)
    {
        if (isOpen || CraftingUI.IsOpen || activePlayer == null || playerInventory == null)
            return;

        player = activePlayer;
        inventory = playerInventory;
        container = null;
        inventory.RefreshCapacity();
        activeContainerSection = 0;
        positionsReady = false;
        isOpen = true;
        status = string.Empty;
        player.SetMovementLocked(true);
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (player != null) player.SetMovementLocked(false);
        player = null;
        inventory = null;
        container = null;
    }

    private void Update()
    {
        if (!isOpen) return;

        if (SearchUIState.InteractionBlocked)
        {
            Close();
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // E is reserved for interaction/search; close with Esc or the close button.
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            SearchUIState.MarkModalEscape();
            Close();
        }
    }

    private void OnGUI()
    {
        GUI.depth = -50;
        GameUIFont.Apply(); if (!isOpen || inventory == null)
            return;

        bool hasContainer = container != null;
        uiScale = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        float s = uiScale;

        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;

        EnsurePanelPositions();
        HandlePanelDrag(Event.current);

        DrawPanel(inventoryPanelRect,
            "Backpack", inventory.UsedSlots, inventory.Capacity,
            true, false, backpackIcon);
        if (hasContainer)
        {
            if (container.SectionCount > 1)
                DrawMultiSectionContainerPanel(containerPanelRect);
            else
                DrawPanel(containerPanelRect,
                    container.GetSectionName(0), container.GetSectionUsedSlots(0), container.GetSectionCapacity(0),
                    false, true, containerIcon);
        }

        DrawCloseButton();
        // The close button (or a click on an item) can close the panel during this OnGUI pass.
        if (!isOpen || inventory == null) return;
        hasContainer = container != null;

        var hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(hintFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, 1f, 1f, 0.92f) }
        });
        string hintText;
        if (!hasContainer)
            hintText = "Drag title bar to move panel     Tab / B or Esc to close";
        else if (container.SectionCount > 1)
            hintText = "Drag title bar to move     Click a title on the right to choose where items go (" + SectionNamesText() + ")     Click item to move it     Esc to close";
        else
            hintText = "Drag title bar to move panel     Click an item to move it between panels     Esc or top-right button to close";
        GUI.Label(new Rect(0f, Screen.height - hintOffsetFromBottom * s, Screen.width, hintHeight * s),
            hintText, hintStyle);

        if (!string.IsNullOrEmpty(status) && Time.unscaledTime < statusUntil)
        {
            float boxW = Mathf.Min(Screen.width - 40f, statusWidth * s);
            float boxH = statusHeight * s;
            var boxRect = new Rect((Screen.width - boxW) * 0.5f, Screen.height - statusOffsetFromBottom * s, boxW, boxH);
            GUI.color = new Color(0.12f, 0.08f, 0.05f, 0.82f);
            GUI.DrawTexture(boxRect, Texture2D.whiteTexture);
            GUI.color = oldColor;

            var statusStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(statusFontSize * s)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = CreamText }
            });
            GUI.Label(boxRect, status, statusStyle);
        }
    }

    private void EnsurePanelPositions()
    {
        float s = uiScale;
        bool backpackOnly = container == null;
        bool expandedBackpack = inventory != null && inventory.Capacity > 4;
        bool multiContainer = container != null && container.SectionCount > 1;

        float leftWidth = panelWidth * s;
        float leftHeight = (expandedBackpack ? sixSlotPanelHeight : panelHeight) * s;
        float leftX;
        float leftY;
        if (backpackOnly)
        {
            leftX = backpackOnlyPanelPosition.x * s;
            leftY = backpackOnlyPanelPosition.y * s;
        }
        else
        {
            leftX = (expandedBackpack ? sixSlotPanelPosition.x : leftPanelPosition.x) * s;
            leftY = (expandedBackpack ? sixSlotPanelPosition.y : leftPanelPosition.y) * s;
        }

        float rightWidth = (multiContainer ? multiSectionPanelWidth : panelWidth) * s;
        float rightHeight = (multiContainer ? multiSectionPanelHeight : panelHeight) * s;
        float rightRefX = multiContainer ? multiSectionPanelPosition.x : rightPanelPosition.x;
        float rightRefY = multiContainer ? multiSectionPanelPosition.y : rightPanelPosition.y;
        // Right panel is anchored to the right edge so the 1280-based coordinate stays aligned on wider screens.
        float rightX = Screen.width - (referenceScreenWidth - rightRefX) * s;
        float rightY = rightRefY * s;

        if (!positionsReady)
        {
            inventoryPanelRect = new Rect(leftX, leftY, leftWidth, leftHeight);
            containerPanelRect = new Rect(rightX, rightY, rightWidth, rightHeight);
            positionsReady = true;
        }
        else
        {
            inventoryPanelRect.width = leftWidth;
            inventoryPanelRect.height = leftHeight;
            containerPanelRect.width = rightWidth;
            containerPanelRect.height = rightHeight;
        }

        ClampPanelToScreen(ref inventoryPanelRect);
        if (!backpackOnly)
            ClampPanelToScreen(ref containerPanelRect);
    }

    private void ClampPanelToScreen(ref Rect panel)
    {
        panel.x = Mathf.Clamp(panel.x, 0f, Mathf.Max(0f, Screen.width - panel.width));
        panel.y = Mathf.Clamp(panel.y, 0f, Mathf.Max(0f, Screen.height - panel.height));
    }

    private void HandlePanelDrag(Event e)
    {
        float dragHeight = titleDragHeight * uiScale;
        Rect inventoryTitle = new Rect(inventoryPanelRect.x, inventoryPanelRect.y,
            inventoryPanelRect.width, dragHeight);
        Rect containerTitle = new Rect(containerPanelRect.x, containerPanelRect.y,
            containerPanelRect.width, dragHeight);

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (inventoryTitle.Contains(e.mousePosition))
            {
                draggingInventory = true;
                dragOffset = e.mousePosition - inventoryPanelRect.position;
                e.Use();
            }
            else if (container != null && containerTitle.Contains(e.mousePosition) && !IsOverContainerSectionTitle(e.mousePosition))
            {
                draggingContainer = true;
                dragOffset = e.mousePosition - containerPanelRect.position;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDrag)
        {
            if (draggingInventory)
            {
                inventoryPanelRect.position = e.mousePosition - dragOffset;
                ClampPanelToScreen(ref inventoryPanelRect);
                e.Use();
            }
            else if (draggingContainer)
            {
                containerPanelRect.position = e.mousePosition - dragOffset;
                ClampPanelToScreen(ref containerPanelRect);
                e.Use();
            }
        }
        else if (e.type == EventType.MouseUp)
        {
            draggingInventory = false;
            draggingContainer = false;
        }
    }

    private void DrawPanel(Rect panel, string title, int used, int capacity, bool isInventory, bool isContainer, Texture2D headerIcon)
    {
        float s = uiScale;
        DrawRotatedPanel(panel, panelTexture);

        // Header: icon + title + used/capacity + drag handle icon.
        DrawIcon(headerIcon, Rel(panel, headerIconOffset, headerIconSize));

        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = titleColor }
        });
        GUI.Label(Rel(panel, titleOffset, titleSize), title, titleStyle);

        var countStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(CountFontSize() * s)),
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = DarkBrownText }
        });
        GUI.Label(Rel(panel, countOffset, countSize), used + "/" + capacity, countStyle);

        int columns = Mathf.Max(1, gridColumns);
        int slotCount = isInventory ? inventory.Capacity : container.GetSectionCapacity(0);
        for (int i = 0; i < slotCount; i++)
        {
            int column = i % columns;
            int row = i / columns;
            var rect = new Rect(
                panel.x + (gridPosition.x + column * (slotSize.x + slotGap)) * s,
                panel.y + (gridPosition.y + row * (slotSize.y + slotGap)) * s,
                slotSize.x * s, slotSize.y * s);

            SearchItemType item = isInventory ? inventory.GetSlot(i) : container.GetSlot(0, i);
            DrawSlot(rect, item);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                if (isInventory)
                {
                    if (container != null) MoveFromInventory(i);
                }
                else if (isContainer)
                {
                    MoveFromContainer(0, i);
                }
            }
        }
    }

    private void DrawMultiSectionContainerPanel(Rect panel)
    {
        float s = uiScale;
        DrawRotatedPanel(panel, panelTexture);

        DrawMultiSectionHeader(panel, 0, containerIcon);
        DrawMultiSectionGrid(panel, 0, multiSectionFirstGridPosition, Mathf.Max(1, gridColumns));

        if (container.SectionCount > 1)
        {
            DrawMultiSectionHeader(panel, 1, safeBoxIcon);
            int capacity = container.GetSectionCapacity(1);
            int columns = Mathf.Clamp(capacity, 1, Mathf.Max(1, secondSectionMaxColumns));
            float gridWidth = columns * slotSize.x + Mathf.Max(0, columns - 1) * slotGap;
            float gridX = (multiSectionPanelWidth - gridWidth) * 0.5f + secondSectionGridXOffset;
            DrawMultiSectionGrid(panel, 1, new Vector2(gridX, secondSectionGridY), columns);
        }
    }

    private void DrawMultiSectionHeader(Rect panel, int sectionIndex, Texture2D icon)
    {
        float s = uiScale;
        Vector2 iconOff = sectionIndex == 0 ? multiSectionIconOffset : secondSectionIconOffset;
        Vector2 titleOff = sectionIndex == 0 ? multiSectionTitleOffset : secondSectionTitleOffset;
        Vector2 countOff = sectionIndex == 0 ? multiSectionCountOffset : secondSectionCountOffset;
        bool active = activeContainerSection == sectionIndex;

        if (active)
        {
            Color oldHighlight = GUI.color;
            GUI.color = new Color(1f, 0.82f, 0.35f, 0.30f);
            Rect highlight = new Rect(
                panel.x + (iconOff.x - 8f) * s,
                panel.y + (titleOff.y + 2f) * s,
                (countOff.x + countSize.x - iconOff.x + 16f) * s,
                (titleSize.y - 4f) * s);
            GUI.DrawTexture(highlight, Texture2D.whiteTexture);
            GUI.color = oldHighlight;
        }

        DrawIcon(icon, Rel(panel, iconOff, headerIconSize));

        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = active ? titleColor : inactiveSectionTitleColor }
        });
        GUI.Label(Rel(panel, titleOff, titleSize), container.GetSectionName(sectionIndex), titleStyle);

        var countStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(CountFontSize() * s)),
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = DarkBrownText }
        });
        GUI.Label(Rel(panel, countOff, countSize),
            container.GetSectionUsedSlots(sectionIndex) + "/" + container.GetSectionCapacity(sectionIndex), countStyle);

        Rect clickRect = SectionTitleClickRect(panel, sectionIndex);
        if (GUI.Button(clickRect, GUIContent.none, GUIStyle.none))
            activeContainerSection = sectionIndex;
    }

    private void DrawMultiSectionGrid(Rect panel, int sectionIndex, Vector2 gridPos, int columns)
    {
        float s = uiScale;
        int capacity = container.GetSectionCapacity(sectionIndex);
        for (int i = 0; i < capacity; i++)
        {
            int column = i % Mathf.Max(1, columns);
            int row = i / Mathf.Max(1, columns);
            var rect = new Rect(
                panel.x + (gridPos.x + column * (slotSize.x + slotGap)) * s,
                panel.y + (gridPos.y + row * (slotSize.y + slotGap)) * s,
                slotSize.x * s, slotSize.y * s);
            SearchItemType item = container.GetSlot(sectionIndex, i);
            DrawSlot(rect, item);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                MoveFromContainer(sectionIndex, i);
        }
    }

    private Rect SectionTitleClickRect(Rect panel, int sectionIndex)
    {
        float s = uiScale;
        Vector2 iconOff = sectionIndex == 0 ? multiSectionIconOffset : secondSectionIconOffset;
        Vector2 titleOff = sectionIndex == 0 ? multiSectionTitleOffset : secondSectionTitleOffset;
        Vector2 countOff = sectionIndex == 0 ? multiSectionCountOffset : secondSectionCountOffset;
        float x = panel.x + (iconOff.x - 8f) * s;
        float y = panel.y + (titleOff.y - 4f) * s;
        float right = panel.x + (countOff.x + countSize.x + 8f) * s;
        float h = (titleSize.y + 4f) * s;
        return new Rect(x, y, Mathf.Max(0f, right - x), h);
    }

    private int CountFontSize()
    {
        return syncCountFontSizeWithTitle ? titleFontSize : countFontSize;
    }

    private bool IsOverContainerSectionTitle(Vector2 mousePosition)
    {
        if (container == null || container.SectionCount <= 1) return false;
        int count = Mathf.Min(2, container.SectionCount);
        for (int i = 0; i < count; i++)
            if (SectionTitleClickRect(containerPanelRect, i).Contains(mousePosition))
                return true;
        return false;
    }

    private string SectionNamesText()
    {
        if (container == null) return string.Empty;
        var names = new string[container.SectionCount];
        for (int i = 0; i < names.Length; i++)
            names[i] = container.GetSectionName(i);
        return string.Join(" / ", names);
    }

    private void DrawSlot(Rect rect, SearchItemType item)
    {
        float s = uiScale;
        bool hover = rect.Contains(Event.current.mousePosition);

        Color old = GUI.color;
        if (slotFrameTexture != null)
        {
            GUI.color = hover ? new Color(1f, 0.97f, 0.87f, 1f) : Color.white;
            GUI.DrawTexture(rect, slotFrameTexture, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
        else
        {
            GUI.Box(rect, GUIContent.none);
        }

        if (item == SearchItemType.None)
        {
            if (emptySlotIcon != null)
            {
                GUI.color = new Color(1f, 1f, 1f, hover ? 0.55f : 0.32f);
                DrawIcon(emptySlotIcon, Rel(rect, emptyIconPosition, new Vector2(emptyIconSize, emptyIconSize)));
                GUI.color = old;
            }

            var emptyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(emptyLabelFontSize * s)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.36f, 0.26f, 0.20f, 0.65f) }
            });
            GUI.Label(Rel(rect, emptyLabelPosition, emptyLabelSize), "Empty", emptyStyle);
            return;
        }

        string text = SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetDisplayName(item)
            : SearchItemNames.DisplayName(item);
        Sprite icon = SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetIcon(item)
            : null;

        if (icon != null)
            DrawSprite(icon, Rel(rect, itemIconPosition, itemIconSize));

        var itemStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(itemLabelFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = DarkBrownText }
        });
        GUI.Label(Rel(rect, itemLabelPosition, itemLabelSize), text, itemStyle);
    }

    private void DrawCloseButton()
    {
        float s = uiScale;
        var rect = new Rect(
            Screen.width - (referenceScreenWidth - closeButtonPosition.x) * s,
            closeButtonPosition.y * s,
            closeButtonSize.x * s,
            closeButtonSize.y * s);

        DrawCloseButtonBackground(rect);

        DrawIcon(closeIcon, Rel(rect, closeIconOffset, closeIconSize));

        var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(closeLabelFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = CreamText }
        });
        GUI.Label(Rel(rect, closeLabelOffset, closeLabelSize), "Close", style);

        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            Close();

        if (Event.current.type == EventType.MouseUp)
            closeButtonHeld = false;
    }

    private void DrawCloseButtonBackground(Rect rect)
    {
        Event e = Event.current;
        bool hovered = rect.Contains(e.mousePosition);
        if (e.type == EventType.MouseDown && e.button == 0 && hovered)
            closeButtonHeld = true;

        bool mouseHeld = closeButtonHeld;
        var mouse = Mouse.current;
        if (mouse != null)
            mouseHeld = mouse.leftButton.isPressed;

        bool pressed = hovered && mouseHeld;
        Texture2D tex = pressed ? closeButtonPressedTexture : closeButtonNormalTexture;
        if (tex == null)
            tex = pressed ? closeButtonNormalTexture : closeButtonPressedTexture;

        float bgScale = Mathf.Max(0.01f, closeButtonBackgroundScale);
        var bgRect = new Rect(
            rect.center.x - rect.width * bgScale * 0.5f,
            rect.center.y - rect.height * bgScale * 0.5f,
            rect.width * bgScale,
            rect.height * bgScale);

        if (tex != null)
        {
            Color old = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(bgRect, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
        else
        {
            GUI.Box(bgRect, GUIContent.none);
        }

        if (e.type == EventType.MouseUp)
            closeButtonHeld = false;
    }

    private void DrawRotatedPanel(Rect panel, Texture2D tex)
    {
        if (tex == null)
        {
            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.95f, 0.89f, 0.77f, 0.96f);
            GUI.Box(panel, GUIContent.none);
            GUI.backgroundColor = oldBg;
            return;
        }

        // popup_panel is a landscape panel (1032x588); draw it rotated 90 degrees so it becomes
        // a tall background filling the vertical panel rect.
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        Vector2 pivot = new Vector2(panel.x + panel.width * 0.5f, panel.y + panel.height * 0.5f);
        GUIUtility.RotateAroundPivot(90f, pivot);
        float preW = panel.height;
        float preH = panel.width;
        Rect preRect = new Rect(pivot.x - preW * 0.5f, pivot.y - preH * 0.5f, preW, preH);
        GUI.DrawTexture(preRect, tex, ScaleMode.StretchToFill, true);
        GUI.matrix = oldMatrix;
        GUI.color = oldColor;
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

    /// <summary>Converts a parent rect + reference-pixel offset/size into a scaled screen rect.</summary>
    private Rect Rel(Rect parent, Vector2 offset, Vector2 size)
    {
        float s = uiScale;
        return new Rect(parent.x + offset.x * s, parent.y + offset.y * s, size.x * s, size.y * s);
    }

    private string ItemName(SearchItemType item)
    {
        return SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetDisplayName(item)
            : SearchItemNames.DisplayName(item);
    }

    private void MoveFromInventory(int index)
    {
        if (container == null) return;
        SearchItemType item = inventory.GetSlot(index);
        if (item == SearchItemType.None) return;

        int sectionIndex = container.SectionCount > 1
            ? Mathf.Clamp(activeContainerSection, 0, container.SectionCount - 1)
            : 0;
        int capacity = container.GetSectionCapacity(sectionIndex);
        string sectionName = container.GetSectionName(sectionIndex);

        if (container.IsSectionFull(sectionIndex))
        {
            string fullText = container.SectionCount > 1
                ? sectionName + " is full (" + capacity + "/" + capacity + ")."
                : "Container is full (" + capacity + "/" + capacity + ").";
            SetStatus(fullText);
            return;
        }

        if (!container.TryAddItem(sectionIndex, item))
        {
            SetStatus(sectionName + " is full (" + capacity + "/" + capacity + ").");
            return;
        }

        inventory.TryRemoveAt(index, out _);
        ItemPickupAudio.PlayTransfer();
        SetStatus(ItemName(item) + " moved to " + sectionName + ".");
    }

    private void MoveFromContainer(int sectionIndex, int index)
    {
        SearchItemType item = container.GetSlot(sectionIndex, index);
        if (item == SearchItemType.None) return;

        if (inventory.IsFull)
        {
            SetStatus("Backpack is full (" + inventory.Capacity + "/" + inventory.Capacity + ").");
            return;
        }

        if (!inventory.TryAddItem(item, playPickupSound: false))
        {
            SetStatus("Backpack is full (" + inventory.Capacity + "/" + inventory.Capacity + ").");
            return;
        }

        container.TryRemoveAt(sectionIndex, index, out _);
        ItemPickupAudio.PlayTransfer();
        SetStatus(ItemName(item) + " moved to Backpack.");
    }

    private void SetStatus(string text)
    {
        status = text;
        statusUntil = Time.unscaledTime + messageSeconds;
    }
}
