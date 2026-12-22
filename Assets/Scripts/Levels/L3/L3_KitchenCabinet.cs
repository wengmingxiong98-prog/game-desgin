// SWE 305 House Arrest - Level 3
// Kitchen Locked Storage Cabinet (Explicitly LockType.Basic!).
// Guarantees at least 1 Basic Lock in L3 for Alex's mischief trait.
// Unlock order per team spec: consumes BasicLockpick (3) FIRST, otherwise uses Alex's free Basic Lock charge.
// Contains Premium Sausage (18) to bribe Doge.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_KitchenCabinet : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            if (!d.reading && UsesSearch) _rewardTaken = !HasStock();
            d.Field(nameof(_rewardTaken), ref _rewardTaken);
            if (d.reading && UsesSearch && _rewardTaken)
                RemoveStock();
            if (d.reading && _rewardTaken && visualRenderer != null) visualRenderer.color = openedColor;
        }

        [Header("Cabinet Settings")]
        [SerializeField] private string containerLabel = "Kitchen Cabinet";
        [SerializeField] private L3_LockType lockType = L3_LockType.Basic;
        [SerializeField] private L3_ItemId rewardItem = L3_ItemId.PremiumSausage;
        [SerializeField] private string unlockedFlagName = L3_Constants.FlagKitchenCabinetOpen;
        [SerializeField] private string bribedSkipFlag = L3_Constants.FlagDogeBribed;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color openedColor = new Color(0.55f, 0.7f, 0.55f);
        [SerializeField] private bool useSearchContainerUI;
        [SerializeField] private SpriteRenderer lockVisual;

        private SearchContainer _searchContainer;
        private bool _rewardTaken;
        private Color _initialColor;
        private L3_CoreBridge _bridge;
        private bool UsesSearch => useSearchContainerUI && _searchContainer != null;

        internal bool IsLocked(L3_CoreBridge bridge) => !bridge.GetFlag(unlockedFlagName);

        public void ConfigureLockVisual(SpriteRenderer renderer) => lockVisual = renderer;


        public L3_LockType LockType => lockType;
        public L3_ItemId RewardItem => rewardItem;

        public void Configure(string label, L3_ItemId reward, string flagName, string skipRespawnFlag, bool openSearchUI = false)
        {
            if (!string.IsNullOrEmpty(label)) containerLabel = label;
            rewardItem = reward;
            if (!string.IsNullOrEmpty(flagName)) unlockedFlagName = flagName;
            bribedSkipFlag = skipRespawnFlag ?? "";
            useSearchContainerUI = openSearchUI;
        }

        private void Awake()
        {
            if (visualRenderer == null && lockVisual == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
            _searchContainer = GetComponent<SearchContainer>();
            if (useSearchContainerUI && _searchContainer != null)
            {
                // Disable SearchContainer's own E-key handler until unlocked (L3_KitchenCabinet opens it after unlock)
                _searchContainer.enabled = false;
            }
        }

        private void Update()
        {
            if (lockVisual == null) return;
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge != null) lockVisual.enabled = IsLocked(_bridge);
        }

        private bool HasStock()
        {
            for (int slot = 0; slot < _searchContainer.Capacity; slot++)
                if (_searchContainer.GetSlot(slot) == SearchItemType.Sausage) return true;
            return false;
        }

        private void RemoveStock()
        {
            for (int slot = 0; slot < _searchContainer.Capacity; slot++)
                if (_searchContainer.GetSlot(slot) == SearchItemType.Sausage)
                    _searchContainer.TryRemoveAt(slot, out _);
        }

        public void ResetForNewRun()
        {
            _rewardTaken = false;
            if (UsesSearch)
            {
                for (int slot = 0; slot < _searchContainer.Capacity; slot++)
                    _searchContainer.TryRemoveAt(slot, out _);
                _searchContainer.TryAddItem(SearchItemType.Sausage);
            }
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        public void RespawnRewardIfConfiscated(L3_CoreBridge bridge)
        {
            if (bridge == null || (UsesSearch ? HasStock() : !_rewardTaken)) return;
            if (!string.IsNullOrEmpty(bribedSkipFlag) && bridge.GetFlag(bribedSkipFlag)) return;
            bool inSafe = bridge.SafeBoxSnapshot.TryGetValue(rewardItem, out int cnt) && cnt > 0;
            if (!bridge.HasItem(rewardItem) && !inSafe)
            {
                _rewardTaken = false;
                if (UsesSearch) _searchContainer.TryAddItem(SearchItemType.Sausage);
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (useSearchContainerUI && _searchContainer != null)
            {
                if (bridge.GetFlag(unlockedFlagName))
                    return $"[E] Search {containerLabel}";
            }
            else if (_rewardTaken)
            {
                return $"{containerLabel} (empty)";
            }

            if (bridge.GetFlag(unlockedFlagName))
                return $"[E] Take {L3_Constants.GetItemDisplayName(rewardItem)}";

            if (bridge.HasItem(L3_ItemId.BasicLockpick))
                return $"[E] Unlock with Lockpick";

            if (bridge.CanUseFreeBasicLockTrait())
                return $"[E] Use Lock Trick";

            return $"[E] Locked (needs Lockpick)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && (useSearchContainerUI || !_rewardTaken);

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;
            if (!useSearchContainerUI && _rewardTaken) return;

            if (!bridge.GetFlag(unlockedFlagName))
            {
                // Per unified team rule: consume lockpick item first, then Alex's mischief charge
                if (bridge.HasItem(L3_ItemId.BasicLockpick))
                {
                    bridge.ConsumeItem(L3_ItemId.BasicLockpick);
                    bridge.SetFlag(unlockedFlagName, true);
                    bridge.Notify($"{containerLabel} unlocked with the Lockpick!");
                }
                else if (bridge.ConsumeFreeBasicLockTrait())
                {
                    bridge.SetFlag(unlockedFlagName, true);
                }
                else
                {
                    bridge.Notify($"{containerLabel} is locked! You need a Lockpick, or play as Alex.");
                    return;
                }

                if (visualRenderer != null) visualRenderer.color = openedColor;
            }

            if (useSearchContainerUI && _searchContainer != null && SearchContainerUI.Instance != null)
            {
                var move = interactor != null ? interactor.GetComponent<PlayerMovement>() : FindFirstObjectByType<PlayerMovement>();
                var bp = PlayerBackpack.Instance != null ? PlayerBackpack.Instance : FindFirstObjectByType<PlayerBackpack>();
                SearchContainerUI.Instance.Open(move, bp, _searchContainer);
                return;
            }

            if (bridge.TryAddItem(rewardItem))
            {
                _rewardTaken = true;
            }
        }
    }
}
