using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Wardrobe))]
public sealed class L2BedroomWardrobeInput : MonoBehaviour
{
    private Wardrobe wardrobe;
    private PlayerMovement player;

    private bool Blocked => SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked;

    private void Awake()
    {
        wardrobe = GetComponent<Wardrobe>();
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
                ? PlayerBackpack.Instance.GetComponent<PlayerMovement>()
                : FindFirstObjectByType<PlayerMovement>();
        if (player == null || !player.isActiveAndEnabled || player.MovementLocked) return false;
        if (wardrobe.IsOccupied) return true;
        return !player.IsHiding && wardrobe.IsPlayerInRange(player);
    }
}
