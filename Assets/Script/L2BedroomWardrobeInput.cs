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
        // Legacy IMGUI removed: the shared HUD/UI is the only UI.
    }
}
