// SWE 305 House Arrest - Level 3
// Exit 1: Double-Lock Front Door (L3_FrontDoor)
// Main chain: Key #1 (11) + Key #2 (12) -> Unlock both locks (each persists after being caught) -> Exit.
// Shortcut: Mom Backup Key (13, pickpocketed while Mom cooks in kitchen) -> Instant unlock & Exit.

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
                return "[E] 推开双锁大门逃出！";

            if (bridge.HasItem(L3_ItemId.MomBackupKey))
                return "[E] 使用【妈妈备用钥匙】直接打开双锁大门逃出！";

            if (!lock1 && !lock2 && bridge.HasItem(L3_ItemId.Key1) && bridge.HasItem(L3_ItemId.Key2))
                return "[E] 使用【钥匙 #1 + 钥匙 #2】同时打开双锁大门逃出！";

            if (!lock1 && bridge.HasItem(L3_ItemId.Key1))
                return "[E] 使用【钥匙 #1】打开第一道门锁";

            if (!lock2 && bridge.HasItem(L3_ItemId.Key2))
                return "[E] 使用【钥匙 #2】打开第二道门锁";

            int opened = (lock1 ? 1 : 0) + (lock2 ? 1 : 0);
            return $"[E] 双锁大门（已开 {opened}/2 锁；需要钥匙#1+#2 或 妈妈备用钥匙）";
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

            // Shortcut: Mom's Backup Key opens both locks immediately
            if (bridge.HasItem(L3_ItemId.MomBackupKey))
            {
                bridge.ConsumeItem(L3_ItemId.MomBackupKey);
                bridge.SetFlag(L3_Constants.FlagFrontLock1Open, true);
                bridge.SetFlag(L3_Constants.FlagFrontLock2Open, true);
                UpdateVisual(bridge);
                bridge.Notify("使用【妈妈备用钥匙】直接解开了大门双锁！");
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
                bridge.Notify("已打开大门第一道锁（被抓后也会保持开启）。");
            }

            if (!lock2 && bridge.HasItem(L3_ItemId.Key2))
            {
                bridge.ConsumeItem(L3_ItemId.Key2);
                bridge.SetFlag(L3_Constants.FlagFrontLock2Open, true);
                lock2 = true;
                unlockedAny = true;
                bridge.Notify("已打开大门第二道锁（被抓后也会保持开启）。");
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

            bridge.Notify("大门装了双锁！需要主卧【钥匙#1】+ 保险柜【钥匙#2】，或趁 Mom 做饭时扒窃【妈妈备用钥匙】。");
        }

        private void OpenFrontDoorAndExit(L3_CoreBridge bridge)
        {
            if (_sceneDoor != null)
            {
                _sceneDoor.isOpen = true;
                _sceneDoor.ApplyDoorState();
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
