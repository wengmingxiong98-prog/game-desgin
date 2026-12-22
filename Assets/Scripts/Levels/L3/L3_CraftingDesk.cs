// SWE 305 House Arrest - Level 3
// Bedroom Crafting Desk supporting the unified 3 crafting recipes:
//   1. Hanger (1) -> BasicLockpick (3)
//   2. Hanger (1) + Screwdriver (6) -> ReinforcedLockpickKit (8)
//   3. Bedsheet (2) -> BedsheetRope (4)

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_CraftingDesk : MonoBehaviour, IL3_Interactable
    {
        private bool _panelOpen;
        private L3_CoreBridge _bridge;

        public bool IsPanelOpen => _panelOpen;

        public void ClosePanel() => _panelOpen = false;

        public string GetPromptText(L3_CoreBridge bridge) => "[E] Craft";

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            _bridge = bridge;

            // Only the shared pixel-art CraftingUI is supported (legacy whitebox panel removed).
            CraftingUI ui = CraftingUI.Instance != null ? CraftingUI.Instance : FindFirstObjectByType<CraftingUI>();
            PlayerBackpack backpack = PlayerBackpack.Instance != null ? PlayerBackpack.Instance : FindFirstObjectByType<PlayerBackpack>();
            PlayerMovement movement = interactor != null ? interactor.GetComponent<PlayerMovement>() : null;
            if (movement == null) movement = FindFirstObjectByType<PlayerMovement>();

            if (ui == null || backpack == null || movement == null)
            {
                bridge?.Notify("Crafting is not available right now.");
                return;
            }
            ui.Open(movement, backpack);
        }

        private void Update()
        {
            if (_panelOpen && L3_InputHelper.EscapePressedThisFrame())
            {
                L3_InputHelper.ConsumeEscapeThisFrame();
                _panelOpen = false;
            }
        }

        private void OnGUI()
        {
            // Legacy IMGUI removed: the shared HUD/UI is the only UI.
        }
    }
}
