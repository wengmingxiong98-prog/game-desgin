// SWE 305 House Arrest - Level 3
// Wraps shared DoorController in L3_Countermeasures.unity WITHOUT modifying DoorController.cs.
// Disables DoorController.Update() (which uses legacy UnityEngine.Input and throws under New Input System)
// and bridges E-key interaction through IL3_Interactable -> DoorController.TryToggleDoor().

using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_DoorAdapter : MonoBehaviour, IL3_Interactable, IResumePart
    {
        [SerializeField] private DoorController doorController;
        [SerializeField] private bool requiresReinforcedLock;
        [SerializeField] private bool acceptsYardKey;
        private bool _initialized;
        private bool _initialNeedsLockpick;
        private bool _initialRequiresReinforced;
        private bool _fixedOpenPassage;
        private L3_DogeBribeInteractable _doge;

        private L3_DogeBribeInteractable YardDoge =>
            acceptsYardKey ? (_doge ??= FindFirstObjectByType<L3_DogeBribeInteractable>()) : null;

        void IResumePart.Transfer(ResumeRecord record)
        {
            record.Field(nameof(requiresReinforcedLock), ref requiresReinforcedLock);
        }

        public void ConfigureAsReinforcedLock(bool reinforced, bool allowYardKey = false)
        {
            requiresReinforcedLock = reinforced;
            _initialRequiresReinforced = reinforced;
            acceptsYardKey = allowYardKey;
        }

        public static bool IsFixedOpenPassage(DoorController door)
        {
            if (door == null || !door.isOpen) return false;
            foreach (var collider in door.GetComponents<Collider2D>())
                if (collider.enabled) return false;
            return true;
        }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            if (doorController == null) doorController = GetComponent<DoorController>();
            if (doorController == null) return;

            _fixedOpenPassage = IsFixedOpenPassage(doorController);
            _initialNeedsLockpick = doorController.needsLockpick;
            _initialRequiresReinforced = requiresReinforcedLock;
            doorController.interactionHandledExternally = true;
            doorController.enabled = false;
            if (!_fixedOpenPassage) doorController.ApplyDoorState();
        }

        public void ResetToInitialState()
        {
            Initialize();
            if (doorController == null || _fixedOpenPassage) return;
            doorController.needsLockpick = _initialNeedsLockpick;
            requiresReinforcedLock = _initialRequiresReinforced;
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
            if (requiresReinforcedLock)
            {
                var doge = YardDoge;
                if (doge != null && doge.HasPendingItem && bridge != null && !bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                    return doge.PendingItemPrompt;
                if (acceptsYardKey && bridge != null && bridge.HasItem(L3_ItemId.PremiumSausage) && !bridge.GetFlag(L3_Constants.FlagDogeBribed))
                    return "[E] 在门边递出【高级香肠】，让 Doge 叼来【后院钥匙】";
                if (acceptsYardKey && bridge != null && bridge.HasItem(L3_ItemId.YardKey))
                    return "[E] 用 Doge 叼来的【后院钥匙】打开后院门";
                if (bridge != null && bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                    return "[E] 用【强化撬锁套装】撬开强化门锁";
                return acceptsYardKey
                    ? "[E] 后院门已上强化锁（需【强化撬锁套装】，或在门边喂 Doge【高级香肠】换取【后院钥匙】）"
                    : "[E] 门已上强化锁（仅限【强化撬锁套装】开启，螺丝刀需先在书桌与衣架合成）";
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

        public bool CanInteract(L3_CoreBridge bridge) => doorController != null && !_fixedOpenPassage;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (!CanInteract(bridge)) return;
            if (doorController.isLocked)
            {
                bridge?.Notify(string.IsNullOrEmpty(doorController.requiredItem)
                    ? "这扇门已上锁。"
                    : $"这扇门已上锁，需要道具：{doorController.requiredItem}");
                return;
            }

            if (requiresReinforcedLock)
            {
                var doge = YardDoge;
                if (doge != null && doge.HasPendingItem && bridge != null && !bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                {
                    doge.TryClaimPendingItem(bridge);
                    return;
                }
                if (doge != null && bridge != null && bridge.HasItem(L3_ItemId.PremiumSausage) && !bridge.GetFlag(L3_Constants.FlagDogeBribed))
                {
                    doge.StartFetchYardKey(bridge, transform.position);
                    return;
                }
                if (acceptsYardKey && bridge != null && bridge.HasItem(L3_ItemId.YardKey))
                {
                    bridge.ConsumeItem(L3_ItemId.YardKey);
                    requiresReinforcedLock = false;
                    bridge.SetFlag(L3_Constants.FlagYardDoorPried, true);
                    bridge.Notify("用 Doge 叼来的【后院钥匙】打开了后院门！");
                }
                else if (bridge != null && bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                {
                    bridge.ConsumeItem(L3_ItemId.ReinforcedLockpickKit);
                    requiresReinforcedLock = false;
                    if (acceptsYardKey) bridge.SetFlag(L3_Constants.FlagYardDoorPried, true);
                    bridge.Notify("用【强化撬锁套装】撬开了强化门锁！");
                }
                else
                {
                    bridge?.Notify(acceptsYardKey
                        ? "后院门装有【强化锁】！需要【强化撬锁套装】（衣架+螺丝刀合成），或在门边用【高级香肠】让 Doge 叼来【后院钥匙】。"
                        : "这扇门装有【强化锁】！只能用【强化撬锁套装】（书桌用衣架+螺丝刀合成）开启。");
                    return;
                }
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

            // Prevent trapping the player inside the solid door collider when closing an open door
            if (doorController.isOpen && interactor != null && doorController.solidCollider is BoxCollider2D doorBox)
            {
                Collider2D playerSolid = null;
                foreach (var c in interactor.GetComponents<Collider2D>())
                {
                    if (c != null && c.enabled && !c.isTrigger) { playerSolid = c; break; }
                }
                if (playerSolid != null)
                {
                    Vector2 centre = doorBox.transform.TransformPoint(doorBox.offset);
                    Vector3 size = doorBox.transform.TransformVector(doorBox.size);
                    Bounds doorway = new Bounds(centre, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1f));
                    Bounds playerBounds = playerSolid.bounds;
                    playerBounds.extents = new Vector3(playerBounds.extents.x, playerBounds.extents.y, 1f);
                    if (doorway.Intersects(playerBounds))
                    {
                        bridge?.Notify("请先走出门框再关门。");
                        return;
                    }
                }
            }

            doorController.TryToggleDoor();
        }
    }
}
