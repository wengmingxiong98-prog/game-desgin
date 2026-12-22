// SWE 305 House Arrest - Level 3
// Whitebox pickup interactable. Registers with L3_LevelController so confiscated items
// can respawn at original spawns when ConfiscatedSafe is disabled (prevents soft-locks).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_ItemPickup : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_collected), ref _collected);
            d.Active(gameObject);
        }

        [SerializeField] private L3_ItemId itemId = L3_ItemId.Key1;
        [SerializeField] private int amount = 1;
        [SerializeField] private string locationHint = "";

        private bool _collected;

        public L3_ItemId ItemId => itemId;

        public void Configure(L3_ItemId id, string hint = "", int count = 1)
        {
            itemId = id;
            locationHint = hint;
            amount = count;
        }

        private void Awake()
        {
            var controller = FindFirstObjectByType<L3_LevelController>();
            controller?.RegisterPickup(this);
        }

        private void Start()
        {
            var controller = FindFirstObjectByType<L3_LevelController>();
            controller?.RegisterPickup(this);
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            string name = L3_Constants.GetItemDisplayName(itemId);
            return string.IsNullOrEmpty(locationHint)
                ? $"[E] Pick up {name}"
                : $"[E] {locationHint}: take {name}";
        }

        public bool CanInteract(L3_CoreBridge bridge) => !_collected && bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (_collected || bridge == null) return;

            if (bridge.TryAddItem(itemId, amount))
            {
                _collected = true;
                gameObject.SetActive(false);
            }
        }

        public void ResetForNewRun()
        {
            _collected = false;
            gameObject.SetActive(true);
        }

        public void RespawnIfConfiscated(L3_CoreBridge bridge)
        {
            if (!_collected || bridge == null) return;
            if (L3_Constants.IsZeroSlotNonConfiscatable(itemId)) return;

            // Do not respawn items whose target progression flag is already permanently completed
            if (itemId == L3_ItemId.Key1 && bridge.GetFlag(L3_Constants.FlagFrontLock1Open)) return;
            if (itemId == L3_ItemId.Cake && bridge.GetFlag(L3_Constants.FlagAliceBribed)) return;

            // Only respawn if player neither holds it nor stored it in SafeBox
            bool inSafe = bridge.SafeBoxSnapshot.TryGetValue(itemId, out int safeCount) && safeCount > 0;
            if (!bridge.HasItem(itemId) && !inSafe)
            {
                _collected = false;
                gameObject.SetActive(true);
            }
        }
    }
}
