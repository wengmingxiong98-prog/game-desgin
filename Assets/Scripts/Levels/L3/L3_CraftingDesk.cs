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

        public string GetPromptText(L3_CoreBridge bridge) => "[E] 打开书桌制作台（合成撬锁器 / 强化撬锁套装）";

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            _bridge = bridge;

            // Prefer the shared pixel-art CraftingUI bundled in SearchSystem_UI.prefab
            if (CraftingUI.Instance != null && PlayerBackpack.Instance != null && interactor != null)
            {
                var movement = interactor.GetComponent<AlexMovement>();
                if (movement != null)
                {
                    CraftingUI.Instance.Open(movement, PlayerBackpack.Instance);
                    return;
                }
            }

            // Fallback IMGUI crafting panel for standalone whitebox testing
            _panelOpen = !_panelOpen;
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
            GUI.depth = -50;
            GameUIFont.Apply(); if (!_panelOpen || _bridge == null) return;

            float w = 430f;
            float h = 270f;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(box, "");

            GUILayout.BeginArea(new Rect(box.x + 14f, box.y + 12f, w - 28f, h - 24f));
            GUILayout.Label("<b>书桌制作台（Crafting Desk）</b>");
            GUILayout.Space(8f);

            // Recipe 1: Hanger -> BasicLockpick
            bool canBasic = _bridge.HasItem(L3_ItemId.Hanger);
            GUI.enabled = canBasic;
            if (GUILayout.Button("合成【简易撬锁器】  （需要：衣架 ×1）", GUILayout.Height(36f)))
            {
                if (_bridge.ConsumeItem(L3_ItemId.Hanger))
                {
                    _bridge.TryAddItem(L3_ItemId.BasicLockpick);
                    _bridge.Notify("制作成功：简易撬锁器（可开厨房基础锁储物柜）！");
                }
            }

            // Recipe 2: Hanger + Screwdriver -> ReinforcedLockpickKit
            bool canReinforced = _bridge.HasItem(L3_ItemId.Hanger) && _bridge.HasItem(L3_ItemId.Screwdriver);
            GUI.enabled = canReinforced;
            if (GUILayout.Button("合成【强化撬锁套装】（需要：衣架 ×1 + 螺丝刀 ×1）", GUILayout.Height(36f)))
            {
                if (_bridge.ConsumeItem(L3_ItemId.Hanger) && _bridge.ConsumeItem(L3_ItemId.Screwdriver))
                {
                    _bridge.TryAddItem(L3_ItemId.ReinforcedLockpickKit);
                    _bridge.Notify("制作成功：强化撬锁套装（可开加固后院门）！");
                }
            }

            // Recipe 3: Bedsheet -> BedsheetRope
            bool canRope = _bridge.HasItem(L3_ItemId.Bedsheet);
            GUI.enabled = canRope;
            if (GUILayout.Button("合成【床单绳】      （需要：床单 ×1）", GUILayout.Height(36f)))
            {
                if (_bridge.ConsumeItem(L3_ItemId.Bedsheet))
                {
                    _bridge.TryAddItem(L3_ItemId.BedsheetRope);
                    _bridge.Notify("制作成功：床单绳！");
                }
            }

            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭 (ESC)", GUILayout.Height(28f)))
            {
                _panelOpen = false;
            }
            GUILayout.EndArea();
        }
    }
}
