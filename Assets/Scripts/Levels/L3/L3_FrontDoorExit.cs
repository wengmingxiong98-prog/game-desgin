// SWE 305 House Arrest - Level 3
// Exit 1: Double-Lock Front Door (L3_FrontDoor)
// Main chain: Key #1 (11) + Key #2 (12) -> Unlock both locks (each persists after being caught) -> Exit.
// Key #1 comes from the bedroom safe; Key #2 can be pickpocketed from either parent.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_FrontDoorExit : MonoBehaviour, IL3_Interactable
    {
        [Header("Lock Metadata")]
        [SerializeField] private L3_LockType lockType = L3_LockType.DoubleLock;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color partiallyUnlockedColor = new Color(0.95f, 0.75f, 0.2f);
        [SerializeField] private Color fullyUnlockedColor = new Color(0.25f, 0.85f, 0.35f);

        private Color _initialColor = Color.white;
        private DoorController _sceneDoor;

        public L3_LockType LockType => lockType;

        private void Awake()
        {
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
            foreach (var door in FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!door.gameObject.name.StartsWith("Door_Front")) continue;
                _sceneDoor = door;
                break;
            }
        }

        public void ResetForNewRun()
        {
            if (visualRenderer != null) visualRenderer.color = _initialColor;
            if (_sceneDoor != null)
            {
                _sceneDoor.isOpen = false;
                _sceneDoor.ApplyDoorState();
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            bool lock1 = bridge.GetFlag(L3_Constants.FlagFrontLock1Open);
            bool lock2 = bridge.GetFlag(L3_Constants.FlagFrontLock2Open);

            if (lock1 && lock2)
                return "[E] Escape!";

            if (!lock1 && !lock2 && bridge.HasItem(L3_ItemId.Key1) && bridge.HasItem(L3_ItemId.Key2))
                return "[E] Unlock both locks and escape!";

            if (!lock1 && bridge.HasItem(L3_ItemId.Key1))
                return "[E] Unlock with Key #1";

            if (!lock2 && bridge.HasItem(L3_ItemId.Key2))
                return "[E] Unlock with Key #2";

            int opened = (lock1 ? 1 : 0) + (lock2 ? 1 : 0);
            return $"[E] Front door (locks open: {opened}/2)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || bridge.IsLevelCleared) return;

            bool lock1 = bridge.GetFlag(L3_Constants.FlagFrontLock1Open);
            bool lock2 = bridge.GetFlag(L3_Constants.FlagFrontLock2Open);

            // Already unlocked
            if (lock1 && lock2)
            {
                OpenFrontDoorAndExit(bridge);
                return;
            }

            bool unlockedAny = false;

            if (!lock1 && bridge.HasItem(L3_ItemId.Key1))
            {
                bridge.ConsumeItem(L3_ItemId.Key1);
                bridge.SetFlag(L3_Constants.FlagFrontLock1Open, true);
                lock1 = true;
                unlockedAny = true;
                bridge.Notify("First lock opened. It stays open even if you get caught.");
            }

            if (!lock2 && bridge.HasItem(L3_ItemId.Key2))
            {
                bridge.ConsumeItem(L3_ItemId.Key2);
                bridge.SetFlag(L3_Constants.FlagFrontLock2Open, true);
                lock2 = true;
                unlockedAny = true;
                bridge.Notify("Second lock opened. It stays open even if you get caught.");
            }

            if (unlockedAny)
            {
                UpdateVisual(bridge);
                if (lock1 && lock2)
                {
                    OpenFrontDoorAndExit(bridge);
                }
                return;
            }

            bridge.Notify("Two locks! Key #1 is in the parents' safe. Steal Key #2 from Mom or Dad.");
        }

        private void OpenFrontDoorAndExit(L3_CoreBridge bridge)
        {
            if (_sceneDoor != null) _sceneDoor.SetOpen(true);
            else DoorOpeningAudio.Play(transform.position);
            var agent = FindFirstObjectByType<L3_PlayerAgent>();
            if (agent != null)
            {
                agent.TriggerInteractAnimation();
                var rb = agent.GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
            bridge.CompleteExit(L3_ExitId.L3_FrontDoor);
        }

        private void UpdateVisual(L3_CoreBridge bridge)
        {
            if (visualRenderer == null) return;
            bool lock1 = bridge.GetFlag(L3_Constants.FlagFrontLock1Open);
            bool lock2 = bridge.GetFlag(L3_Constants.FlagFrontLock2Open);
            if (lock1 && lock2) visualRenderer.color = fullyUnlockedColor;
            else if (lock1 || lock2) visualRenderer.color = partiallyUnlockedColor;
        }
    }
}
