using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Two-panel L1 loot UI. Left = player backpack (4 slots), right = searched container (4 slots).
/// Click an item to move it to the other container. Capacity is enforced on both sides.
/// </summary>
public sealed class L2WardrobeLootUI : MonoBehaviour
{
    public static L2WardrobeLootUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    private const float SlotWidth = 104f;
    private const float SlotHeight = 84f;
    private const float SlotGap = 10f;
    private const float TitleHeight = 42f;

    [SerializeField] private float messageSeconds = 2.5f;

    private bool isOpen;
    private bool movementWasEnabled;
    private AlexMovement player;
    private L2BedroomInventory inventory;
    private L2WardrobeSearchContainer container;
    private string status;
    private float statusUntil;

    private Rect inventoryPanelRect;
    private Rect containerPanelRect;
    private bool positionsReady;
    private bool draggingInventory;
    private bool draggingContainer;
    private Vector2 dragOffset;

    private void Awake()
    {
        Instance = this;
        L2FrontDoorRoute.PlayerWasCaught += Close;
    }

    private void OnDestroy(){ Close(); L2FrontDoorRoute.PlayerWasCaught -= Close; if(Instance==this)Instance=null; }

    public void Open(AlexMovement activePlayer, L2BedroomInventory playerInventory, L2WardrobeSearchContainer searchContainer)
    {
        if (isOpen || activePlayer == null || playerInventory == null || searchContainer == null)
            return;

        player = activePlayer;
        inventory = playerInventory;
        container = searchContainer;
        isOpen = true;
        status = string.Empty;
        movementWasEnabled = player.enabled; player.enabled = false; player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (player != null) player.enabled = movementWasEnabled;
        player = null;
        inventory = null;
        container = null;
    }

    private void Update()
    {
        if (!isOpen) return;

        if ((player != null && player.GetComponent<L2FrontDoorRoute>().IsEscaped))
        {
            Close();
            return;
        }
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
        GameUIFont.Apply(); if (!isOpen || inventory == null || container == null)
            return;

        GUI.color = new Color(0f, 0f, 0f, 0.62f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (GUI.Button(new Rect(Screen.width - 160f, 32f, 120f, 42f), "关闭"))
        {
            Close();
            return;
        }

        EnsurePanelPositions();
        HandlePanelDrag(Event.current);

        DrawPanel(inventoryPanelRect,
            "背包", inventory.UsedSlots, inventory.Capacity, true, false);
        DrawPanel(containerPanelRect,
            container.ContainerName, container.UsedSlots, container.Capacity, false, true);

        var hintStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        });
        GUI.Label(new Rect(0f, Screen.height - 62f, Screen.width, 28f),
            "拖动标题栏移动面板     左键点击物品：在背包 / 容器之间移动     Esc 或右上角关闭", hintStyle);

        if (!string.IsNullOrEmpty(status) && Time.unscaledTime < statusUntil)
        {
            var statusStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 8, 8)
            };
            GUI.Box(new Rect((Screen.width - 420f) * 0.5f, Screen.height - 112f, 420f, 40f),
                status, statusStyle);
        }
    }

    private void EnsurePanelPositions()
    {
        float panelWidth = SlotWidth * 2f + SlotGap + 32f;
        float panelHeight = SlotHeight * 2f + SlotGap + 94f;

        if (!positionsReady)
        {
            float top = (Screen.height - panelHeight) * 0.5f;
            inventoryPanelRect = new Rect(48f, top, panelWidth, panelHeight);
            containerPanelRect = new Rect(Screen.width - panelWidth - 48f, top, panelWidth, panelHeight);
            positionsReady = true;
        }

        ClampPanelToScreen(ref inventoryPanelRect);
        ClampPanelToScreen(ref containerPanelRect);
    }

    private void ClampPanelToScreen(ref Rect panel)
    {
        panel.x = Mathf.Clamp(panel.x, 0f, Mathf.Max(0f, Screen.width - panel.width));
        panel.y = Mathf.Clamp(panel.y, 0f, Mathf.Max(0f, Screen.height - panel.height));
    }

    private void HandlePanelDrag(Event e)
    {
        Rect inventoryTitle = new Rect(inventoryPanelRect.x, inventoryPanelRect.y,
            inventoryPanelRect.width, TitleHeight);
        Rect containerTitle = new Rect(containerPanelRect.x, containerPanelRect.y,
            containerPanelRect.width, TitleHeight);

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (inventoryTitle.Contains(e.mousePosition))
            {
                draggingInventory = true;
                dragOffset = e.mousePosition - inventoryPanelRect.position;
                e.Use();
            }
            else if (containerTitle.Contains(e.mousePosition))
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

    private void DrawPanel(Rect panel, string title, int used, int capacity, bool isInventory, bool isContainer)
    {
        GUI.Box(panel, GUIContent.none);

        var titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.Label(new Rect(panel.x + 14f, panel.y + 6f, panel.width - 28f, 30f),
            title + "  " + used + "/" + capacity + "   ≡", titleStyle);

        for (int i = 0; i < L2BedroomInventory.SlotCount; i++)
        {
            int column = i % 2;
            int row = i / 2;
            var rect = new Rect(
                panel.x + 14f + column * (SlotWidth + SlotGap),
                panel.y + 50f + row * (SlotHeight + SlotGap),
                SlotWidth,
                SlotHeight);

            L2BedroomItem item = isInventory ? inventory.GetSlot(i) : container.GetSlot(i);
            string text = L2BedroomItemDatabase.Instance != null
                ? L2BedroomItemDatabase.Instance.GetDisplayName(item)
                : L2BedroomItemNames.DisplayName(item);
            Sprite icon = L2BedroomItemDatabase.Instance != null
                ? L2BedroomItemDatabase.Instance.GetIcon(item)
                : null;

            Color old = GUI.backgroundColor;
            GUI.backgroundColor = item == L2BedroomItem.None
                ? new Color(1f, 1f, 1f, 0.55f)
                : new Color(0.85f, 0.95f, 1f, 1f);

            if (GUI.Button(rect, GUIContent.none))
            {
                if (isInventory) MoveFromInventory(i);
                else if (isContainer) MoveFromContainer(i);
            }

            GUI.backgroundColor = old;

            if (item == L2BedroomItem.None)
            {
                var emptyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = new Color(0.35f, 0.35f, 0.35f) }
                });
                GUI.Label(rect, "空", emptyStyle);
            }
            else
            {
                if (icon != null)
                {
                    var iconRect = new Rect(rect.x + (rect.width - 48f) * 0.5f, rect.y + 5f, 48f, 48f);
                    GUI.DrawTexture(iconRect, icon.texture, ScaleMode.ScaleToFit, true);
                }

                var itemStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.black }
                });
                GUI.Label(new Rect(rect.x + 2f, rect.y + 56f, rect.width - 4f, 22f),
                    text, itemStyle);
            }
        }
    }

    private string ItemName(L2BedroomItem item)
    {
        return L2BedroomItemDatabase.Instance != null
            ? L2BedroomItemDatabase.Instance.GetDisplayName(item)
            : L2BedroomItemNames.DisplayName(item);
    }

    private void MoveFromInventory(int index)
    {
        L2BedroomItem item = inventory.GetSlot(index);
        if (item == L2BedroomItem.None) return;

        if (container.IsFull)
        {
            SetStatus("搜索容器已满（4/4）。");
            return;
        }

        if (!container.TryAddItem(item))
        {
            SetStatus("搜索容器已满（4/4）。");
            return;
        }

        inventory.TryRemoveAt(index, out _);
        ItemPickupAudio.PlayTransfer();
        SetStatus(ItemName(item) + " 已放入" + container.ContainerName + "。");
    }

    private void MoveFromContainer(int index)
    {
        L2BedroomItem item = container.GetSlot(index);
        if (item == L2BedroomItem.None) return;

        if (inventory.IsFull)
        {
            SetStatus("背包已满（4/4）。");
            return;
        }

        if (!inventory.TryAddItem(item, playPickupSound: false))
        {
            SetStatus("背包已满（4/4）。");
            return;
        }

        container.TryRemoveAt(index, out _);
        ItemPickupAudio.PlayTransfer();
        SetStatus(ItemName(item) + " 已放入背包。");
    }

    private void SetStatus(string text)
    {
        status = text;
        statusUntil = Time.unscaledTime + messageSeconds;
    }
}
