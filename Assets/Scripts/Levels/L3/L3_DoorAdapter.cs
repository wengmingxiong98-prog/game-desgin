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
            if (doorController == null) return "[E] Door";
            if (doorController.isLocked)
            {
                return string.IsNullOrEmpty(doorController.requiredItem)
                    ? "[E] Door locked"
                    : $"[E] Locked (needs {doorController.requiredItem})";
            }
            if (requiresReinforcedLock)
            {
                var doge = YardDoge;
                if (doge != null && doge.HasPendingItem && bridge != null && !bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                    return doge.PendingItemPrompt;
                if (acceptsYardKey && bridge != null && bridge.HasItem(L3_ItemId.PremiumSausage) && !bridge.GetFlag(L3_Constants.FlagDogeBribed))
                    return "[E] Trade Sausage for Yard Key";
                if (acceptsYardKey && bridge != null && bridge.HasItem(L3_ItemId.YardKey))
                    return "[E] Unlock with Yard Key";
                if (bridge != null && bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                    return "[E] Unlock with Lockpick Kit";
                return acceptsYardKey
                    ? "[E] Locked (Lockpick Kit or Yard Key)"
                    : "[E] Locked (needs Lockpick Kit)";
            }
            if (doorController.needsLockpick)
            {
                if (bridge != null && bridge.HasItem(L3_ItemId.BasicLockpick))
                    return "[E] Unlock with Lockpick";
                if (bridge != null && bridge.CanUseFreeBasicLockTrait())
                    return "[E] Use Lock Trick";
                return "[E] Locked (needs Lockpick)";
            }
            return doorController.isOpen ? "[E] Close door" : "[E] Open door";
        }

        public bool CanInteract(L3_CoreBridge bridge) => doorController != null && !_fixedOpenPassage;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (!CanInteract(bridge)) return;
            if (doorController.isLocked)
            {
                bridge?.Notify(string.IsNullOrEmpty(doorController.requiredItem)
                    ? "This door is locked."
                    : $"This door is locked. Requires: {doorController.requiredItem}");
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
                    bridge.Notify("Back door unlocked with the Yard Key!");
                }
                else if (bridge != null && bridge.HasItem(L3_ItemId.ReinforcedLockpickKit))
                {
                    bridge.ConsumeItem(L3_ItemId.ReinforcedLockpickKit);
                    requiresReinforcedLock = false;
                    if (acceptsYardKey) bridge.SetFlag(L3_Constants.FlagYardDoorPried, true);
                    bridge.Notify("Reinforced lock opened with the Lockpick Kit!");
                }
                else
                {
                    bridge?.Notify(acceptsYardKey
                        ? "Reinforced lock! Use a Lockpick Kit, or give Doge a Premium Sausage."
                        : "Reinforced lock! Craft a Lockpick Kit: Hanger + Screwdriver.");
                    return;
                }
            }

            if (doorController.needsLockpick)
            {
                if (bridge != null && bridge.HasItem(L3_ItemId.BasicLockpick))
                {
                    bridge.ConsumeItem(L3_ItemId.BasicLockpick);
                    doorController.needsLockpick = false;
                    bridge.Notify("Door unlocked with the Lockpick! It stays unlocked.");
                }
                else if (bridge != null && bridge.ConsumeFreeBasicLockTrait())
                {
                    doorController.needsLockpick = false;
                }
                else
                {
                    bridge?.Notify("Locked! Get a Hanger from a wardrobe and craft a Lockpick at the desk.");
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
                        bridge?.Notify("Step out of the doorway first.");
                        return;
                    }
                }
            }

            doorController.TryToggleDoor();
        }
    }
}
