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
                return "[E] 按下【车库遥控器】直接打开车库门！";

            var cfg = bridge.GetConfig();
            if (cfg.enableGarageNonBribeRoute && bridge.HasItem(cfg.garageNonBribeRequiredItem))
                return $"[E] 使用【{L3_Constants.GetItemDisplayName(cfg.garageNonBribeRequiredItem)}】强行开启车库门（不贿赂线）";

            if (bridge.HasItem(L3_ItemId.GarageClue) || bridge.GetFlag(L3_Constants.FlagAliceBribed))
                return "[E] 输入车库门密码（已获得 Alice 线索）";

            return "[E] 车库门上锁（需要 Alice 的密码线索、车库遥控器或撬棍）";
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

            // Route 1: Shortcut via Dad's Garage Remote
            if (bridge.HasItem(L3_ItemId.GarageRemote))
            {
                bridge.ConsumeItem(L3_ItemId.GarageRemote);
                UnlockAndExit(bridge, "使用【车库遥控器】一键升起了车库卷帘门！");
                return;
            }

            // Route 3: Non-bribe route (configurable TBD item)
            var cfg = bridge.GetConfig();
            if (cfg.enableGarageNonBribeRoute && bridge.HasItem(cfg.garageNonBribeRequiredItem))
            {
                bridge.ConsumeItem(cfg.garageNonBribeRequiredItem);
                UnlockAndExit(bridge, $"使用【{L3_Constants.GetItemDisplayName(cfg.garageNonBribeRequiredItem)}】（不贿赂线）打开了车库门！");
                return;
            }

            // Route 2: Passcode keypad (Bribe Alice gives hint)
            if (!bridge.HasItem(L3_ItemId.GarageClue) && !bridge.GetFlag(L3_Constants.FlagAliceBribed))
            {
                bridge.Notify("收买 Alice 可获得密码线索，也可找遥控器或撬棍开门。");
                return;
            }

            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (keypadOverlay != null)
            {
                keypadOverlay.Open(
                    "车库门密码锁",
                    cfg.garagePasscode,
                    $"Alice 告诉你的车库密码：{cfg.garagePasscode}",
                    onSuccess: () => UnlockAndExit(bridge, "密码正确！车库门缓缓升起！")
                );
            }
            else
            {
                bridge.Notify("缺少 L3_KeypadOverlay 组件，无法打开密码界面。");
            }
        }

        private void UnlockAndExit(L3_CoreBridge bridge, string message)
        {
            bridge.SetFlag(L3_Constants.FlagGarageUnlocked, true);
            DoorOpeningAudio.Play(transform.position);
            if (visualRenderer != null) visualRenderer.color = unlockedColor;
            bridge.Notify(message);
            bridge.CompleteExit(L3_ExitId.L3_GarageGate);
        }
    }
}
