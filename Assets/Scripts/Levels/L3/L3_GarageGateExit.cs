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
                return "[E] 从车库门逃出！";

            if (bridge.HasItem(L3_ItemId.GarageRemote))
                return "[E] 按下【车库遥控器】直接打开车库出口！";

            if (bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                return "[E] 用【强化撬锁套装】撬开强化锁车库出口！";

            return "[E] 车库出口（强化锁：仅限【强化撬锁套装】开启，或收买 Alice 拿【车库遥控器】）";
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
                UnlockAndExit(interactor, bridge, "使用【车库遥控器】一键升起了车库卷帘门，成功逃出！");
                return;
            }

            // Route 2: Reinforced lock -> ONLY ReinforcedLockpickKit (Screwdriver is for crafting only)
            if (bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
            {
                bridge.ConsumeItem(L3_ItemId.ReinforcedLockpickKit);
                UnlockAndExit(interactor, bridge, "用【强化撬锁套装】撬开了车库出口强化锁，成功逃出！");
                return;
            }

            bridge.Notify("车库出口装有强化锁！只能用【强化撬锁套装】（书桌用衣架+螺丝刀合成）开启，或用蛋糕收买 Alice 获取【车库遥控器】。");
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
