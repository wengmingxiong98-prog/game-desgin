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
            d.Field(nameof(_rewardTaken), ref _rewardTaken);
            if (d.reading && _rewardTaken && visualRenderer != null) visualRenderer.color = openedColor;
        }

        [Header("Cabinet Settings")]
        [SerializeField] private string containerLabel = "厨房上锁储物柜";
        [SerializeField] private L3_LockType lockType = L3_LockType.Basic;
        [SerializeField] private L3_ItemId rewardItem = L3_ItemId.PremiumSausage;
        [SerializeField] private string unlockedFlagName = L3_Constants.FlagKitchenCabinetOpen;
        [SerializeField] private string bribedSkipFlag = L3_Constants.FlagDogeBribed;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color openedColor = new Color(0.55f, 0.7f, 0.55f);
        [SerializeField] private bool useSearchContainerUI;

        private SearchContainer _searchContainer;
        private bool _rewardTaken;
        private Color _initialColor;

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
            if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
            _searchContainer = GetComponent<SearchContainer>();
            if (useSearchContainerUI && _searchContainer != null)
            {
                // Disable SearchContainer's own E-key handler until unlocked (L3_KitchenCabinet opens it after unlock)
                _searchContainer.enabled = false;
            }
        }

        public void ResetForNewRun()
        {
            _rewardTaken = false;
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        public void RespawnRewardIfConfiscated(L3_CoreBridge bridge)
        {
            if (!_rewardTaken || bridge == null) return;
            if (!string.IsNullOrEmpty(bribedSkipFlag) && bridge.GetFlag(bribedSkipFlag)) return;
            bool inSafe = bridge.SafeBoxSnapshot.TryGetValue(rewardItem, out int cnt) && cnt > 0;
            if (!bridge.HasItem(rewardItem) && !inSafe)
            {
                _rewardTaken = false;
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (useSearchContainerUI && _searchContainer != null)
            {
                if (bridge.GetFlag(unlockedFlagName))
                    return $"[E] 搜索{containerLabel}";
            }
            else if (_rewardTaken)
            {
                return $"{containerLabel}（已空）";
            }

            if (bridge.GetFlag(unlockedFlagName))
                return $"[E] 拿取【{L3_Constants.GetItemDisplayName(rewardItem)}】";

            if (bridge.HasItem(L3_ItemId.BasicLockpick))
                return $"[E] 用【简易撬锁器】打开{containerLabel}（基础锁）";

            if (bridge.CanUseFreeBasicLockTrait())
                return $"[E] 发动【小捣蛋】特性免道具打开{containerLabel}（基础锁）";

            return $"[E] {containerLabel}（基础锁：需要简易撬锁器，或由 Alex 免道具开启）";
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
                    bridge.Notify($"使用【简易撬锁器】打开了{containerLabel}！");
                }
                else if (bridge.ConsumeFreeBasicLockTrait())
                {
                    bridge.SetFlag(unlockedFlagName, true);
                }
                else
                {
                    bridge.Notify($"{containerLabel}上了基础锁！需要【简易撬锁器】（或切换 Alex 免道具开锁）。");
                    return;
                }

                if (visualRenderer != null) visualRenderer.color = openedColor;
            }

            if (useSearchContainerUI && _searchContainer != null && SearchContainerUI.Instance != null)
            {
                var move = interactor != null ? interactor.GetComponent<AlexMovement>() : FindFirstObjectByType<AlexMovement>();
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
