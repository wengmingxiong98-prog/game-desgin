// SWE 305 House Arrest - Level 3
// Exit 2: Garage Gate (L3_GarageGate)
// 3 Routes:
//   1. Shortcut: Pickpocket Dad's Garage Remote (17) -> Instant open & exit.
//   2. Bribe Route: Cake (15) -> Bribe Alice -> Garage Clue (16) -> Enter passcode on keypad.
//   3. Non-Bribe Route: Configurable TBD item in L3_LevelConfig (enableGarageNonBribeRoute).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_GarageGateExit : MonoBehaviour, IL3_Interactable
    {
        [Header("References")]
        [SerializeField] private L3_KeypadOverlay keypadOverlay;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color unlockedColor = new Color(0.25f, 0.85f, 0.35f);

        private Color _initialColor = Color.white;

        private void Awake()
        {
            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
        }

        public void ResetForNewRun()
        {
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (bridge.GetFlag(L3_Constants.FlagGarageUnlocked))
                return "[E] Escape!";

            if (bridge.HasItem(L3_ItemId.GarageRemote))
                return "[E] Use Garage Remote";

            if (bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                return "[E] Unlock with Lockpick Kit";

            return "[E] Locked (Lockpick Kit or Garage Remote)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || bridge.IsLevelCleared) return;

            if (bridge.GetFlag(L3_Constants.FlagGarageUnlocked))
            {
                bridge.CompleteExit(L3_ExitId.L3_GarageGate);
                return;
            }

            // Route 1: Bribe Alice -> Garage Remote
            if (bridge.HasItem(L3_ItemId.GarageRemote))
            {
                bridge.ConsumeItem(L3_ItemId.GarageRemote);
                UnlockAndExit(interactor, bridge, "Garage door opened with the Garage Remote. You escaped!");
                return;
            }

            // Route 2: Reinforced lock -> ONLY ReinforcedLockpickKit (Screwdriver is for crafting only)
            if (bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
            {
                bridge.ConsumeItem(L3_ItemId.ReinforcedLockpickKit);
                UnlockAndExit(interactor, bridge, "Garage lock opened with the Lockpick Kit. You escaped!");
                return;
            }

            bridge.Notify("Reinforced lock! Use a Lockpick Kit, or give Alice a Cake for the Remote.");
        }

        private void UnlockAndExit(GameObject interactor, L3_CoreBridge bridge, string message)
        {
            var agent = interactor != null ? interactor.GetComponent<L3_PlayerAgent>() : FindFirstObjectByType<L3_PlayerAgent>();
            if (agent != null) agent.TriggerInteractAnimation();
            var rb = interactor != null ? interactor.GetComponent<Rigidbody2D>() : null;
            if (rb != null) rb.linearVelocity = Vector2.zero;

            bridge.SetFlag(L3_Constants.FlagGarageUnlocked, true);
            DoorOpeningAudio.Play(transform.position);
            if (visualRenderer != null) visualRenderer.color = unlockedColor;
            bridge.Notify(message);
            bridge.CompleteExit(L3_ExitId.L3_GarageGate);
        }
    }
}
