using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public sealed class CraftingIngredient
{
    public SearchItemType type = SearchItemType.Hanger;
    [Min(1)] public int amount = 1;
    [Tooltip("Required tool; checked but retained after crafting.")] public bool retainAfterCraft;
}

[Serializable]
public sealed class CraftingRecipe
{
    public string displayName = "";
    public CraftingIngredient[] ingredients = new CraftingIngredient[0];
    public SearchItemType result = SearchItemType.Lockpick;
    [Min(1)] public int resultAmount = 1;
}

/// <summary>
/// Shared crafting UI styled after SearchContainerUI (same popup_panel, portrait_frame slots,
/// icons and close button). Each recipe is a row: ingredient slot(s) on the left, a right-pointing
/// arrow, and the result slot on the right. All rows keep the arrow and result slot aligned;
/// extra ingredients grow to the left. Clicking the result slot attempts that recipe.
/// Layout values are in 1280x720 reference coordinates and exposed in the Inspector.
/// </summary>
public sealed class CraftingUI : MonoBehaviour
{
    public static CraftingUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    [Header("UI Art")]
    [SerializeField] private Texture2D slotFrameTexture;   // portrait_frame
    [SerializeField] private Texture2D panelTexture;       // popup_panel (drawn rotated 90 degrees, vertical panel like search UI)
    [SerializeField] private Texture2D craftingIcon;       // 18_Storage_Icon (same as container icon)
    [SerializeField] private Texture2D arrowIcon;          // 22_Chevrons
    [SerializeField] private Texture2D closeIcon;          // icon_quit
    [SerializeField] private Texture2D closeButtonNormalTexture;  // back_normal
    [SerializeField] private Texture2D closeButtonPressedTexture; // back_pressed

    [Header("Recipes (click the result slot to craft)")]
    [SerializeField] private List<CraftingRecipe> recipes = new List<CraftingRecipe>();

    [Header("Layout — Panel (reference 1280x720 px)")]
    [Tooltip("Reference resolution used to scale every layout coordinate below.")]
    [SerializeField] private float referenceScreenWidth = 1280f;
    [SerializeField] private float referenceScreenHeight = 720f;
    [SerializeField] private float minScale = 0.8f;
    [SerializeField] private float maxScale = 3f;
    [SerializeField] private float panelWidth = 460f;
    [SerializeField] private float panelHeight = 520f;
    [Tooltip("Top-left corner of the crafting panel in 1280x720 space.")]
    [SerializeField] private Vector2 panelPosition = new Vector2(410f, 32f);
    [Tooltip("Height of the title area that can be dragged to move the panel.")]
    [SerializeField] private float titleDragHeight = 96f;

    [Header("Layout — Panel Header (relative to panel top-left)")]
    [SerializeField] private Vector2 headerIconOffset = new Vector2(40f, 38f);
    [SerializeField] private Vector2 headerIconSize = new Vector2(32f, 34f);
    [SerializeField] private Vector2 titleOffset = new Vector2(82f, 34f);
    [SerializeField] private Vector2 titleSize = new Vector2(240f, 44f);
    [SerializeField] private int titleFontSize = 23;
    [Tooltip("标题文字颜色。")]
    [SerializeField] private Color titleColor = new Color32(31, 78, 121, 255);
    [SerializeField] private string titleText = "Crafting Desk";

    [Header("Layout — Recipe Rows (relative to panel top-left)")]
    [Tooltip("Top of the first recipe row.")]
    [SerializeField] private float recipeStartY = 106f;
    [Tooltip("Vertical gap between recipe rows (row height = slotSize.y + rowGap).")]
    [SerializeField] private float rowGap = 10f;
    [Tooltip("Aligned with SearchContainerUI slotSize (118x118).")]
    [SerializeField] private Vector2 slotSize = new Vector2(118f, 118f);
    [Tooltip("Horizontal gap between two ingredient slots when a recipe has 2+ inputs (50% of the earlier 10).")]
    [SerializeField] private float ingredientGap = 5f;
    [Tooltip("Horizontal gap between the last ingredient slot and the arrow (50% of the earlier 16).")]
    [SerializeField] private float inputArrowGap = 8f;
    [SerializeField] private Vector2 arrowSize = new Vector2(32f, 22f);
    [Tooltip("Horizontal gap between the arrow and the result slot (50% of the earlier 16).")]
    [SerializeField] private float arrowProductGap = 8f;
    [Tooltip("Adjusts the horizontal centering of every recipe row (0 = perfectly centered in the panel).")]
    [SerializeField] private float rowCenterOffsetX = 0f;

    [Header("Layout — Slot Contents (relative to slot top-left, aligned with SearchContainerUI)")]
    [SerializeField] private Vector2 itemIconPosition = new Vector2(32f, 22f);
    [SerializeField] private Vector2 itemIconSize = new Vector2(54f, 54f);
    [SerializeField] private Vector2 itemLabelPosition = new Vector2(6f, 72f);
    [SerializeField] private Vector2 itemLabelSize = new Vector2(106f, 26.7f);
    [SerializeField] private int itemLabelFontSize = 12;
    [SerializeField] private Vector2 quantityOffset = new Vector2(84f, 8f);
    [SerializeField] private Vector2 quantitySize = new Vector2(30f, 18f);
    [SerializeField] private int quantityFontSize = 11;
    [Tooltip("Item and slot alpha when an ingredient is missing / the result cannot be crafted.")]
    [SerializeField, Range(0.1f, 1f)] private float disabledAlpha = 0.45f;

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
    private static readonly Color ArrowFallbackText = new Color32(58, 37, 24, 255);

    private bool isOpen;
    private PlayerMovement player;
    private PlayerBackpack inventory;
    private string status;
    private float statusUntil;

    private Rect panelRect;
    private bool panelPositionReady;
    private bool draggingPanel;
    private bool closeButtonHeld;
    private Vector2 dragOffset;
    private float uiScale = 1f;

    public IReadOnlyList<CraftingRecipe> Recipes => recipes;

    public static List<CraftingRecipe> CreateDefaultRecipes()
    {
        return new List<CraftingRecipe>
        {
            new CraftingRecipe
            {
                displayName = "Lockpick",
                ingredients = new[]
                {
                    new CraftingIngredient { type = SearchItemType.Hanger, amount = 1 }
                },
                result = SearchItemType.Lockpick,
                resultAmount = 1
            },
            new CraftingRecipe
            {
                displayName = "Bedsheet Rope",
                ingredients = new[]
                {
                    new CraftingIngredient { type = SearchItemType.Bedsheet, amount = 1 }
                },
                result = SearchItemType.BedsheetRope,
                resultAmount = 1
            },
            new CraftingRecipe
            {
                displayName = "Lockpick Kit",
                ingredients = new[]
                {
                    new CraftingIngredient { type = SearchItemType.Hanger, amount = 1 },
                    new CraftingIngredient { type = SearchItemType.Screwdriver, amount = 1 }
                },
                result = SearchItemType.LockpickKit,
                resultAmount = 1
            }
        };
    }

    private void Awake()
    {
        Instance = this;
        EnsureRecipes();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Reset()
    {
        recipes = CreateDefaultRecipes();
    }

    private void OnValidate()
    {
        panelPositionReady = false;
    }

    private void EnsureRecipes()
    {
        if (recipes == null)
            recipes = new List<CraftingRecipe>();
        if (recipes.Count == 0)
            recipes = CreateDefaultRecipes();
    }

    public void Open(PlayerMovement activePlayer, PlayerBackpack playerInventory)
    {
        if (isOpen || activePlayer == null || playerInventory == null)
            return;
        if (SearchUIState.InteractionBlocked || SearchContainerUI.IsOpen)
            return;

        EnsureRecipes();
        player = activePlayer;
        inventory = playerInventory;
        inventory.RefreshCapacity();
        panelPositionReady = false;
        status = string.Empty;
        statusUntil = 0f;
        isOpen = true;
        player.SetMovementLocked(true);
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (player != null) player.SetMovementLocked(false);
        player = null;
        inventory = null;
        draggingPanel = false;
    }

    private void Update()
    {
        if (!isOpen) return;

        if (SearchUIState.InteractionBlocked || SearchContainerUI.IsOpen)
        {
            Close();
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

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

        EnsureRecipes();
        uiScale = Mathf.Clamp(Screen.height / Mathf.Max(1f, referenceScreenHeight), minScale, maxScale);
        float s = uiScale;

        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.58f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;

        EnsurePanelPosition();
        HandlePanelDrag(Event.current);

        DrawPanel(panelRect);
        DrawCloseButton();

        var hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(hintFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, 1f, 1f, 0.92f) }
        });
        GUI.Label(new Rect(0f, Screen.height - hintOffsetFromBottom * s, Screen.width, hintHeight * s),
            "Drag title bar to move panel     Click the result on the right to craft     Esc or top-right button to close", hintStyle);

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

    private void EnsurePanelPosition()
    {
        float s = uiScale;
        float width = panelWidth * s;
        float height = panelHeight * s;

        if (!panelPositionReady)
        {
            // Keep the reference x coordinate, centred on wider screens relative to the 1280 reference.
            float extraX = (Screen.width - referenceScreenWidth * s) * 0.5f;
            panelRect = new Rect(panelPosition.x * s + extraX, panelPosition.y * s, width, height);
            panelPositionReady = true;
        }
        else
        {
            panelRect.width = width;
            panelRect.height = height;
        }

        ClampPanelToScreen(ref panelRect);
    }

    private void ClampPanelToScreen(ref Rect panel)
    {
        panel.x = Mathf.Clamp(panel.x, 0f, Mathf.Max(0f, Screen.width - panel.width));
        panel.y = Mathf.Clamp(panel.y, 0f, Mathf.Max(0f, Screen.height - panel.height));
    }

    private void HandlePanelDrag(Event e)
    {
        float dragHeight = titleDragHeight * uiScale;
        Rect titleRect = new Rect(panelRect.x, panelRect.y, panelRect.width, dragHeight);

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (titleRect.Contains(e.mousePosition))
            {
                draggingPanel = true;
                dragOffset = e.mousePosition - panelRect.position;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDrag)
        {
            if (draggingPanel)
            {
                panelRect.position = e.mousePosition - dragOffset;
                ClampPanelToScreen(ref panelRect);
                e.Use();
            }
        }
        else if (e.type == EventType.MouseUp)
        {
            draggingPanel = false;
        }
    }

    private void DrawPanel(Rect panel)
    {
        float s = uiScale;
        DrawRotatedPanel(panel, panelTexture);

        DrawIcon(craftingIcon, Rel(panel, headerIconOffset, headerIconSize));

        var titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFontSize * s)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = titleColor }
        });
        GUI.Label(Rel(panel, titleOffset, titleSize), titleText, titleStyle);

        for (int i = 0; i < recipes.Count; i++)
        {
            if (recipes[i] == null) continue;
            DrawRecipeRow(panel, recipes[i], i);
        }
    }

    private void DrawRecipeRow(Rect panel, CraftingRecipe recipe, int rowIndex)
    {
        float rowY = recipeStartY + rowIndex * (slotSize.y + rowGap);
        bool hasMaterials = HasAllMaterials(recipe, out _);
        bool hasSpace = HasResultSpace(recipe);
        bool canCraft = hasMaterials && hasSpace;

        var activeIngredients = new List<CraftingIngredient>();
        CraftingIngredient[] ingredients = recipe.ingredients;
        if (ingredients != null)
        {
            for (int i = 0; i < ingredients.Length; i++)
            {
                var ing = ingredients[i];
                if (ing != null && ing.type != SearchItemType.None)
                    activeIngredients.Add(ing);
            }
        }

        int count = activeIngredients.Count;
        float inputsWidth = count > 0
            ? count * slotSize.x + (count - 1) * ingredientGap
            : 0f;
        float arrowSectionWidth = count > 0 ? inputArrowGap + arrowSize.x + arrowProductGap : arrowProductGap;
        float rowWidth = inputsWidth + arrowSectionWidth + slotSize.x;

        // Every row is centred symmetrically inside the panel, whether it has 1 input or 2+.
        // Extra ingredients grow the row equally on both sides around the same centre.
        float startX = (panelWidth - rowWidth) * 0.5f + rowCenterOffsetX;

        for (int i = 0; i < count; i++)
        {
            var ing = activeIngredients[i];
            float x = startX + i * (slotSize.x + ingredientGap);
            var slotRect = Rel(panel, new Vector2(x, rowY), slotSize);
            bool enough = GameTestMode.AllConditionsTrue || inventory.CountOf(ing.type) >= RequiredCount(recipe, ing.type);
            DrawItemSlot(slotRect, ing.type, !enough, ing.amount, false);
        }

        float arrowPosX = startX + inputsWidth + (count > 0 ? inputArrowGap : 0f);
        var arrowRect = Rel(panel,
            new Vector2(arrowPosX, rowY + (slotSize.y - arrowSize.y) * 0.5f),
            arrowSize);
        DrawArrow(arrowRect, !hasMaterials);

        if (recipe.result != SearchItemType.None)
        {
            float productPosX = arrowPosX + arrowSize.x + arrowProductGap;
            var productRect = Rel(panel, new Vector2(productPosX, rowY), slotSize);
            DrawItemSlot(productRect, recipe.result, !canCraft, recipe.resultAmount, canCraft);
            if (GUI.Button(productRect, GUIContent.none, GUIStyle.none))
                TryCraft(recipe);
        }
    }

    private void DrawItemSlot(Rect rect, SearchItemType item, bool dimmed, int quantity, bool highlight)
    {
        float s = uiScale;
        bool hover = rect.Contains(Event.current.mousePosition);
        Color old = GUI.color;

        float alpha = dimmed ? disabledAlpha : 1f;

        if (slotFrameTexture != null)
        {
            if (highlight && hover)
                GUI.color = new Color(1f, 0.94f, 0.78f, 1f);
            else if (hover)
                GUI.color = new Color(1f, 0.97f, 0.87f, Mathf.Max(alpha, 0.75f));
            else
                GUI.color = new Color(1f, 1f, 1f, dimmed ? Mathf.Lerp(disabledAlpha, 1f, 0.35f) : 1f);
            GUI.DrawTexture(rect, slotFrameTexture, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
        else
        {
            GUI.Box(rect, GUIContent.none);
        }

        if (highlight && hover)
        {
            GUI.color = new Color(1f, 0.84f, 0.30f, 0.22f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        string text = ItemName(item);
        Sprite icon = SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetIcon(item)
            : null;

        if (icon != null)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            DrawSprite(icon, Rel(rect, itemIconPosition, itemIconSize));
            GUI.color = old;
        }

        var itemStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(itemLabelFontSize * s)),
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(DarkBrownText.r, DarkBrownText.g, DarkBrownText.b, alpha) }
        });
        GUI.Label(Rel(rect, itemLabelPosition, itemLabelSize), text, itemStyle);

        if (quantity > 1)
        {
            var qtyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(quantityFontSize * s)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(DarkBrownText.r, DarkBrownText.g, DarkBrownText.b, alpha) }
            });
            GUI.Label(Rel(rect, quantityOffset, quantitySize), "×" + quantity, qtyStyle);
        }
    }

    private void DrawArrow(Rect rect, bool dimmed)
    {
        float alpha = dimmed ? disabledAlpha : 1f;
        Color old = GUI.color;

        if (arrowIcon != null)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, arrowIcon, ScaleMode.ScaleToFit, true);
            GUI.color = old;
            return;
        }

        var style = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(1, Mathf.RoundToInt(26f * uiScale)),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(ArrowFallbackText.r, ArrowFallbackText.g, ArrowFallbackText.b, alpha) }
        });
        GUI.Label(rect, "→", style);
        GUI.color = old;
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

        // popup_panel is landscape (1032x588); rotate it 90 degrees so it becomes a vertical
        // background like the search panels.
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

    private void TryCraft(CraftingRecipe recipe)
    {
        if (recipe == null || recipe.result == SearchItemType.None || inventory == null)
            return;

        bool bypassMaterials = GameTestMode.AllConditionsTrue;
        if (!bypassMaterials && !HasAllMaterials(recipe, out string missing))
        {
            SetStatus("Missing: " + missing);
            return;
        }

        if (!HasResultSpace(recipe))
        {
            SetStatus("Backpack full. No room for " + ItemName(recipe.result) + ".");
            return;
        }

        if (!bypassMaterials && !ConsumeIngredients(recipe))
        {
            SetStatus("Not enough materials.");
            return;
        }

        int added = 0;
        int amount = Mathf.Max(1, recipe.resultAmount);
        for (int i = 0; i < amount; i++)
        {
            if (inventory.TryAddItem(recipe.result)) added++;
            else break;
        }

        if (added <= 0)
        {
            SetStatus("Crafting failed: backpack full.");
            return;
        }

        SetStatus("Crafted: " + ItemName(recipe.result) + " ×" + added + ".");
    }

    private bool HasAllMaterials(CraftingRecipe recipe, out string missingText)
    {
        if (GameTestMode.AllConditionsTrue)
        {
            missingText = string.Empty;
            return true;
        }
        var missingTypes = new List<SearchItemType>();
        var ingredients = recipe.ingredients;
        if (ingredients != null)
        {
            for (int i = 0; i < ingredients.Length; i++)
            {
                var ing = ingredients[i];
                if (ing == null || ing.type == SearchItemType.None) continue;
                if (missingTypes.Contains(ing.type)) continue;

                int required = RequiredCount(recipe, ing.type);
                if (inventory.CountOf(ing.type) < required)
                    missingTypes.Add(ing.type);
            }
        }

        if (missingTypes.Count == 0)
        {
            missingText = string.Empty;
            return true;
        }

        var names = new string[missingTypes.Count];
        for (int i = 0; i < names.Length; i++)
            names[i] = ItemName(missingTypes[i]);
        missingText = string.Join(", ", names);
        return false;
    }

    private int RequiredCount(CraftingRecipe recipe, SearchItemType type)
    {
        int required = 0;
        var ingredients = recipe.ingredients;
        if (ingredients == null) return 0;
        for (int i = 0; i < ingredients.Length; i++)
        {
            var ing = ingredients[i];
            if (ing != null && ing.type == type)
                required += Mathf.Max(1, ing.amount);
        }
        return required;
    }

    private int ConsumedSlotCount(CraftingRecipe recipe)
    {
        int consumed = 0;
        var ingredients = recipe.ingredients;
        if (ingredients == null) return 0;
        for (int i = 0; i < ingredients.Length; i++)
        {
            var ing = ingredients[i];
            if (ing != null && ing.type != SearchItemType.None && !ing.retainAfterCraft)
                consumed += Mathf.Max(1, ing.amount);
        }
        return consumed;
    }

    private bool HasResultSpace(CraftingRecipe recipe)
    {
        int amount = Mathf.Max(1, recipe.resultAmount);
        int consumed = ConsumedSlotCount(recipe);
        int usedAfterConsume = Mathf.Max(0, inventory.UsedSlots - consumed);
        return inventory.Capacity - usedAfterConsume >= amount;
    }

    private bool ConsumeIngredients(CraftingRecipe recipe)
    {
        var ingredients = recipe.ingredients;
        if (ingredients == null) return true;
        for (int i = 0; i < ingredients.Length; i++)
        {
            var ing = ingredients[i];
            if (ing == null || ing.type == SearchItemType.None) continue;
            if (!ing.retainAfterCraft && !inventory.ConsumeItem(ing.type, Mathf.Max(1, ing.amount)))
                return false;
        }
        return true;
    }

    private void SetStatus(string text)
    {
        status = text;
        statusUntil = Time.unscaledTime + messageSeconds;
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

    private static string ItemName(SearchItemType item)
    {
        return SearchItemDatabase.Instance != null
            ? SearchItemDatabase.Instance.GetDisplayName(item)
            : SearchItemNames.DisplayName(item);
    }
}
