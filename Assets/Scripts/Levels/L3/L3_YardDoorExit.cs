// SWE 305 House Arrest - Level 3
// Exit 3: Reinforced Yard Door (L3_YardDoor)
// Requirements:
//   1. Pry reinforced lock using Screwdriver (6), Crowbar (7), or ReinforcedLockpickKit (8).
//      (Explicitly LockType.Reinforced — NOT Basic, so Alex's trait does NOT bypass it.)
//   2. Pass Doge safely: Doge_Bribed flag (via Premium Sausage 18) OR Mia's immunity trait.
//   3. Climb fence -> Complete L3_YardDoor exit.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_YardDoorExit : MonoBehaviour, IL3_Interactable
    {
        [Header("Lock Metadata")]
        [SerializeField] private L3_LockType lockType = L3_LockType.Reinforced;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color priedColor = new Color(0.95f, 0.75f, 0.2f);
        [SerializeField] private Color clearedColor = new Color(0.25f, 0.85f, 0.35f);

        private Color _initialColor = Color.white;

        public L3_LockType LockType => lockType;

        private void Awake()
        {
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
        }

        public void ResetForNewRun()
        {
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        private bool HasPryTool(L3_CoreBridge bridge, out L3_ItemId tool)
        {
            if (bridge.HasItem(L3_ItemId.Screwdriver)) { tool = L3_ItemId.Screwdriver; return true; }
            if (bridge.HasItem(L3_ItemId.Crowbar)) { tool = L3_ItemId.Crowbar; return true; }
            if (bridge.HasItem(L3_ItemId.ReinforcedLockpickKit)) { tool = L3_ItemId.ReinforcedLockpickKit; return true; }
            tool = L3_ItemId.None;
            return false;
        }

        private bool IsDogeSafe(L3_CoreBridge bridge)
        {
            return bridge.GetFlag(L3_Constants.FlagDogeBribed) || bridge.IsImmuneToAliceAndDoge();
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            bool pried = bridge.GetFlag(L3_Constants.FlagYardDoorPried);
            bool dogeSafe = IsDogeSafe(bridge);

            if (!pried)
            {
                return HasPryTool(bridge, out var tool)
                    ? $"[E] 用【{L3_Constants.GetItemDisplayName(tool)}】撬开加固后院门"
                    : "[E] 加固后院门（需要螺丝刀 / 撬棍 / 强化撬锁套装；小捣蛋特性无效）";
            }

            if (!dogeSafe)
                return "[E] 穿过后院翻墙（警告：Doge 还没收买，会吠叫惊动父母！）";

            return "[E] 打开后院门并翻越围栏逃出！";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || bridge.IsLevelCleared) return;

            bool pried = bridge.GetFlag(L3_Constants.FlagYardDoorPried);

            if (!pried)
            {
                if (!HasPryTool(bridge, out var tool))
                {
                    bridge.Notify("后院门已被加固（非基础锁），需要【螺丝刀】、【撬棍】或【强化撬锁套装】才能撬开！");
                    return;
                }

                bridge.ConsumeItem(tool);
                bridge.SetFlag(L3_Constants.FlagYardDoorPried, true);
                DoorOpeningAudio.Play(transform.position);
                if (visualRenderer != null) visualRenderer.color = priedColor;
                bridge.Notify($"使用【{L3_Constants.GetItemDisplayName(tool)}】撬开了加固后院门！（被抓后保持已撬开）");

                if (!IsDogeSafe(bridge))
                {
                    bridge.Notify("注意：院子里的 Doge 正在盯着你，先去厨房拿【高级香肠】收买它吧！");
                    return;
                }
            }

            if (!IsDogeSafe(bridge))
            {
                bridge.TriggerAlert("Doge（狂吠惊动了父母！）", transform.position);
                return;
            }

            if (visualRenderer != null) visualRenderer.color = clearedColor;
            bridge.Notify("顺利越过后院围栏！");
            bridge.CompleteExit(L3_ExitId.L3_YardDoor);
        }
    }
}
