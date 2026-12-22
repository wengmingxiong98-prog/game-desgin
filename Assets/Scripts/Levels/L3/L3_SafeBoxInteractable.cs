// SWE 305 House Arrest - Level 3
// Bedroom Safe Box interactable (2 slots base, 3 slots for Nina; items survive capture).
// Uses the shared SearchContainerUI (SearchSystem_UI) when available; IMGUI panel stays as a
// standalone whitebox fallback.

using System.Collections.Generic;
using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_SafeBoxInteractable : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private SearchContainer sharedContainer;

        private bool _panelOpen;
        private bool _usingShared;
        private string _lastSharedSignature = "";
        private L3_CoreBridge _bridge;

        public bool IsPanelOpen => _panelOpen || _usingShared;

        private void Awake()
        {
            if (sharedContainer == null) sharedContainer = GetComponent<SearchContainer>();
            if (sharedContainer == null) sharedContainer = GetComponentInChildren<SearchContainer>(true);
        }

        public void ClosePanel()
        {
            _panelOpen = false;
            if (_usingShared)
            {
                _usingShared = false;
                if (SearchContainerUI.IsOpen && SearchContainerUI.Instance != null)
                    SearchContainerUI.Instance.Close();
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
            => $"[E] Open Safe Box ({bridge.UsedSafeBoxSlots}/{bridge.MaxSafeBoxSlots})";

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            _bridge = bridge;

            // Only the shared pixel-art Search UI is supported (legacy whitebox panel removed).
            if (sharedContainer == null) sharedContainer = GetComponent<SearchContainer>();
            if (sharedContainer == null) sharedContainer = GetComponentInChildren<SearchContainer>(true);
            SearchContainerUI ui = SearchContainerUI.Instance != null ? SearchContainerUI.Instance : FindFirstObjectByType<SearchContainerUI>();
            PlayerBackpack backpack = PlayerBackpack.Instance != null ? PlayerBackpack.Instance : FindFirstObjectByType<PlayerBackpack>();
            PlayerMovement movement = interactor != null ? interactor.GetComponent<PlayerMovement>() : null;
            if (movement == null) movement = FindFirstObjectByType<PlayerMovement>();

            if (ui == null || sharedContainer == null || backpack == null || movement == null)
            {
                bridge?.Notify("The Safe Box is not available right now.");
                return;
            }
            if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;

            bridge.LoadSafeBoxInto(sharedContainer);
            sharedContainer.RefreshForSelectedCharacter();
            _lastSharedSignature = CurrentSignature();
            ui.Open(movement, backpack, sharedContainer);
            _usingShared = true;
            _panelOpen = false;
        }

        private string CurrentSignature()
        {
            if (sharedContainer == null) return "";
            var sb = new System.Text.StringBuilder();
            int cap = sharedContainer.GetSectionCapacity(0);
            for (int i = 0; i < cap; i++) sb.Append((int)sharedContainer.GetSlot(0, i)).Append(',');
            return sb.ToString();
        }

        private void Update()
        {
            if (_usingShared)
            {
                if (SearchContainerUI.IsOpen)
                {
                    string sig = CurrentSignature();
                    if (sig != _lastSharedSignature)
                    {
                        _lastSharedSignature = sig;
                        _bridge?.SyncSafeBoxFrom(sharedContainer);
                    }
                }
                else
                {
                    // Closed via Esc / close button: the previous open frame already synced every change.
                    _usingShared = false;
                }
            }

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
