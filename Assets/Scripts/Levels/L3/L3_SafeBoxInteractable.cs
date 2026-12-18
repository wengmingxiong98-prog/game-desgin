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
            => $"[E] 打开床底安全箱（已存 {bridge.UsedSafeBoxSlots}/{bridge.MaxSafeBoxSlots}，被抓不没收）";

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            _bridge = bridge;

            // Shared pixel-art Search UI (same style as L1/L2 containers and Safe Box sections).
            if (sharedContainer != null && SearchContainerUI.Instance != null && PlayerBackpack.Instance != null &&
                interactor != null && !SearchContainerUI.IsOpen && !CraftingUI.IsOpen && !SearchUIState.InteractionBlocked)
            {
                var movement = interactor.GetComponent<AlexMovement>();
                if (movement != null)
                {
                    bridge.LoadSafeBoxInto(sharedContainer);
                    sharedContainer.RefreshForSelectedCharacter();
                    _lastSharedSignature = CurrentSignature();
                    SearchContainerUI.Instance.Open(movement, PlayerBackpack.Instance, sharedContainer);
                    _usingShared = true;
                    _panelOpen = false;
                    return;
                }
            }

            // Fallback IMGUI panel for standalone whitebox testing.
            _panelOpen = !_panelOpen;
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
            GUI.depth = -50;
            GameUIFont.Apply(); if (!_panelOpen || _bridge == null) return;

            float w = 440f;
            float h = 320f;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(box, "");

            GUILayout.BeginArea(new Rect(box.x + 14f, box.y + 12f, w - 28f, h - 24f));
            GUILayout.Label($"<b>床底安全箱（{_bridge.UsedSafeBoxSlots}/{_bridge.MaxSafeBoxSlots} 格）</b>");
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();

            // Left column: Inventory -> Store (reads both shared PlayerBackpack & L3 extended items)
            GUILayout.BeginVertical(GUILayout.Width(195f));
            GUILayout.Label("背包（点击存入）");
            var invKeys = _bridge.GetAllCarriedStorableItems();
            foreach (var item in invKeys)
            {
                if (GUILayout.Button($"{L3_Constants.GetItemDisplayName(item)} →"))
                {
                    _bridge.TryStoreInSafeBox(item);
                    break;
                }
            }
            GUILayout.EndVertical();

            // Right column: SafeBox -> Withdraw
            GUILayout.BeginVertical(GUILayout.Width(195f));
            GUILayout.Label("安全箱（点击取出）");
            var safeKeys = new List<L3_ItemId>(_bridge.SafeBoxSnapshot.Keys);
            foreach (var item in safeKeys)
            {
                int cnt = _bridge.SafeBoxSnapshot[item];
                if (GUILayout.Button($"← {L3_Constants.GetItemDisplayName(item)} x{cnt}"))
                {
                    _bridge.TryWithdrawFromSafeBox(item);
                    break;
                }
            }
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭 (ESC)", GUILayout.Height(28f)))
            {
                _panelOpen = false;
            }
            GUILayout.EndArea();
        }
    }
}
