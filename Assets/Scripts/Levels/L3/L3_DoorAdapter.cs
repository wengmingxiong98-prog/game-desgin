// SWE 305 House Arrest - Level 3
// Wraps shared DoorController in L3_Countermeasures.unity WITHOUT modifying DoorController.cs.
// Disables DoorController.Update() (which uses legacy UnityEngine.Input and throws under New Input System)
// and bridges E-key interaction through IL3_Interactable -> DoorController.TryToggleDoor().

using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_DoorAdapter : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private DoorController doorController;
        private bool _initialNeedsLockpick;

        private void Awake()
        {
            if (doorController == null) doorController = GetComponent<DoorController>();
            if (doorController != null)
            {
                _initialNeedsLockpick = doorController.needsLockpick;
                doorController.interactionHandledExternally = true;
                doorController.enabled = false;
                doorController.ApplyDoorState();
            }
        }

        public void ResetToInitialState()
        {
            if (doorController == null) doorController = GetComponent<DoorController>();
            if (doorController == null) return;
            doorController.needsLockpick = _initialNeedsLockpick;
            doorController.isOpen = false;
            doorController.ApplyDoorState();
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (doorController == null) return "[E] 门";
            if (doorController.isLocked)
            {
                return string.IsNullOrEmpty(doorController.requiredItem)
                    ? "[E] 门已上锁"
                    : $"[E] 门已上锁（需要：{doorController.requiredItem}）";
            }
            if (doorController.needsLockpick)
            {
                if (bridge != null && bridge.HasItem(L3_ItemId.BasicLockpick))
                    return "[E] 用【简易撬锁器】开锁并开门（消耗1个）";
                if (bridge != null && bridge.CanUseFreeBasicLockTrait())
                    return "[E] 发动【小捣蛋】特性免道具开锁并开门";
                return "[E] 门已上锁（需【简易撬锁器】，用衣架在书桌制作台合成）";
            }
            return doorController.isOpen ? "[E] 关门" : "[E] 开门";
        }

        public bool CanInteract(L3_CoreBridge bridge) => doorController != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (doorController == null) return;
            if (doorController.isLocked)
            {
                bridge?.Notify(string.IsNullOrEmpty(doorController.requiredItem)
                    ? "这扇门已上锁。"
                    : $"这扇门已上锁，需要道具：{doorController.requiredItem}");
                return;
            }

            if (doorController.needsLockpick)
            {
                if (bridge != null && bridge.HasItem(L3_ItemId.BasicLockpick))
                {
                    bridge.ConsumeItem(L3_ItemId.BasicLockpick);
                    doorController.needsLockpick = false;
                    bridge.Notify("用【简易撬锁器】打开了门锁！以后这扇门可自由开关。");
                }
                else if (bridge != null && bridge.ConsumeFreeBasicLockTrait())
                {
                    doorController.needsLockpick = false;
                }
                else
                {
                    bridge?.Notify("这扇门已上锁！需要【简易撬锁器】（在卧室衣柜拿衣架，到书桌制作台合成）。");
                    return;
                }
            }

            doorController.TryToggleDoor();
        }
    }
}
