using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Wardrobe))]
public sealed class L2BedroomWardrobeInput : MonoBehaviour
{
    private const float Range = 2.2f;
    [Tooltip("是否显示 L2 旧版衣柜专用提示 UI。已关闭，统一改用 InteractablePromptEffect。")]
    [SerializeField] private bool showCustomPrompt = false;
    private Wardrobe wardrobe;
    private SearchContainer container;
    private AlexMovement player;
    private Camera worldCamera;
    private GUIStyle promptStyle;

    private bool Blocked => SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked;

    private void Awake()
    {
        wardrobe = GetComponent<Wardrobe>();
        container = GetComponent<SearchContainer>();
    }

    private void Update()
    {
        if (!Blocked && Keyboard.current?.fKey.wasPressedThisFrame == true && CanUseWardrobe())
            wardrobe.TryInteract(player);
    }

    internal bool CanUseWardrobe()
    {
        if (!L2Floors.CountsOn(this, L2Floors.Current) || !wardrobe.isActiveAndEnabled) return false;
        if (player == null || !player.isActiveAndEnabled)
            player = PlayerBackpack.Instance != null
                ? PlayerBackpack.Instance.GetComponent<AlexMovement>()
                : FindFirstObjectByType<AlexMovement>();
        if (player == null || !player.isActiveAndEnabled || player.MovementLocked) return false;
        if (wardrobe.IsOccupied) return true;
        return !player.IsHiding &&
            ((Vector2)(player.transform.position - wardrobe.InteractionPosition)).sqrMagnitude <= Range * Range;
    }

    private void OnGUI()
    {
        if (!showCustomPrompt) return;
        GUI.depth = 10;
        GameUIFont.Apply(); if (Blocked || !CanUseWardrobe()) return;
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) return;

        Vector3 screen = worldCamera.WorldToScreenPoint(wardrobe.transform.position + Vector3.up * 1.55f);
        if (screen.z < 0f || screen.x < 0f || screen.x > Screen.width ||
            screen.y < 0f || screen.y > Screen.height) return;

        string hideAction = wardrobe.IsOpen ? "F 躲藏" : "F 打开柜门";
        string text = wardrobe.IsOccupied ? "F 离开衣柜" :
            container != null && container.isActiveAndEnabled ? "E 搜索   /   " + hideAction : hideAction;
        float scale = Mathf.Clamp(Screen.height / 720f, .8f, 3f);
        promptStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
        promptStyle.fontSize = Mathf.RoundToInt(17f * scale);
        var label = new GUIContent(text);
        float width = Mathf.Min(Screen.width, Mathf.Max(120f * scale, promptStyle.CalcSize(label).x + 20f * scale));
        float height = 30f * scale;
        float x = Mathf.Clamp(screen.x - width / 2f, 0f, Screen.width - width);
        float y = Mathf.Clamp(Screen.height - screen.y - height - 6f * scale, 0f, Screen.height - height);
        GUI.Box(new Rect(x, y, width, height), label, promptStyle);
    }
}
