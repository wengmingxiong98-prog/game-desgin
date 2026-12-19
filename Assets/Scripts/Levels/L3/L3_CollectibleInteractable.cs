// SWE 305 House Arrest - Level 3
// Collectible Textbook (A22): does NOT enter backpack; tracked via shared CollectibleTracker
// and counted toward L3 star rating on level clear.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_CollectibleInteractable : MonoBehaviour, IL3_Interactable, IResumePart
    {
        [SerializeField] private string displayName = "课本收集品";
        [SerializeField] private SearchItemType collectibleType = SearchItemType.Textbook;

        private bool _collected;

        void IResumePart.Transfer(ResumeRecord record)
        {
            bool wasCollected = _collected;
            record.Field(nameof(_collected), ref _collected);
            if (!record.reading) return;
            if (_collected && !wasCollected) CollectibleTracker.Add(collectibleType);
            gameObject.SetActive(!_collected);
        }

        public bool IsCollected => _collected;

        public void Configure(string label, SearchItemType type = SearchItemType.Textbook)
        {
            if (!string.IsNullOrEmpty(label)) displayName = label;
            collectibleType = type;
        }

        public void ResetForNewRun()
        {
            _collected = false;
            gameObject.SetActive(true);
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            int cur = CollectibleTracker.Count(collectibleType);
            return $"[E] 收集【{displayName}】（不占背包 · 当前 {cur}/3）";
        }

        public bool CanInteract(L3_CoreBridge bridge) => !_collected && bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (_collected || bridge == null) return;
            _collected = true;
            CollectibleTracker.Add(collectibleType, 1);
            int cur = CollectibleTracker.Count(collectibleType);
            bridge.Notify($"收集了【{displayName}】（{cur}/3，不占背包，计入通关星级）！");
            gameObject.SetActive(false);
        }
    }
}
