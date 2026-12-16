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

        private void Awake()
        {
            if (doorController == null) doorController = GetComponent<DoorController>();
            if (doorController != null)
            {
                // Disable Update() on DoorController so legacy Input.GetKeyDown(KeyCode.E) never throws
                doorController.enabled = false;
                doorController.ApplyDoorState();
            }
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
            doorController.TryToggleDoor();
        }
    }

    /// <summary>
    /// Safety guard placed on L3_MANAGERS:
    /// 1) Disables duplicate stacked DoorControllers at the same doorway (e.g. PublicWashroom in Base.unity).
    /// 2) Ensures every active DoorController in L3_Countermeasures is wrapped with L3_DoorAdapter.
    /// </summary>
    public class L3_SceneDoorGuard : MonoBehaviour
    {
        private void Awake()
        {
            var doors = FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var keptEntries = new System.Collections.Generic.List<(Transform root, Vector2 pos)>();

            foreach (var door in doors)
            {
                if (door == null) continue;
                door.enabled = false;

                // Front door exit is managed by L3_FrontDoorExit (double-lock / Mom backup key)
                if (door.gameObject.name.Contains("Door_Front"))
                {
                    door.ApplyDoorState();
                    continue;
                }

                // Deduplicate doors stacked at the exact same world coordinates on the SAME floor
                Transform floorRoot = door.transform.root;
                Vector2 pos = door.transform.position;
                bool isDuplicate = false;
                for (int i = 0; i < keptEntries.Count; i++)
                {
                    if (keptEntries[i].root == floorRoot && Vector2.SqrMagnitude(keptEntries[i].pos - pos) < 0.25f)
                    {
                        isDuplicate = true;
                        break;
                    }
                }

                if (isDuplicate)
                {
                    door.gameObject.SetActive(false);
                    continue;
                }

                keptEntries.Add((floorRoot, pos));
                if (door.GetComponent<L3_DoorAdapter>() == null)
                {
                    door.gameObject.AddComponent<L3_DoorAdapter>();
                }
            }
        }
    }
}
