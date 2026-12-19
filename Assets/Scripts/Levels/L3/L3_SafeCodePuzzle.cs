// SWE 305 House Arrest - Level 3
// Parents' Bedroom Safe:
//   - Primary role: Enter passcode (from SafeClue #14) to obtain Key #2 (#12) for Front Door.
//   - Optional role: If L3_LevelConfig.keepConfiscatedSafe is enabled, can also act as ConfiscatedSafe.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_SafeCodePuzzle : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_rewardTaken), ref _rewardTaken);
            if (d.reading && _rewardTaken && visualRenderer != null) visualRenderer.color = openedColor;
        }

        [Header("Mode")]
        [SerializeField] private bool isConfiscatedSafe = false;
        [SerializeField] private L3_ItemId rewardItem = L3_ItemId.Key1;
        [SerializeField] private L3_KeypadOverlay keypadOverlay;
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color openedColor = new Color(0.45f, 0.8f, 0.55f);

        private bool _rewardTaken;
        private Color _initialColor;

        public void ConfigureAsConfiscatedSafe(bool confiscatedMode)
        {
            isConfiscatedSafe = confiscatedMode;
        }

        private void Awake()
        {
            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
            if (isConfiscatedSafe && FindFirstObjectByType<L3_CoreBridge>() is { } bridge &&
                !bridge.GetConfig().keepConfiscatedSafe)
                gameObject.SetActive(false);
        }

        public void ResetForNewRun()
        {
            _rewardTaken = false;
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        public void RespawnRewardIfConfiscated(L3_CoreBridge bridge)
        {
            if (isConfiscatedSafe || !_rewardTaken || bridge == null) return;
            if (bridge.GetFlag(L3_Constants.FlagFrontLock2Open)) return;
            bool inSafe = bridge.SafeBoxSnapshot.TryGetValue(rewardItem, out int cnt) && cnt > 0;
            if (!bridge.HasItem(rewardItem) && !inSafe)
            {
                _rewardTaken = false;
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (isConfiscatedSafe)
            {
                if (!bridge.GetConfig().keepConfiscatedSafe)
                    return "没收保险柜（当前配置未启用）";

                int count = bridge.ConfiscatedSnapshot.Count;
                return count > 0
                    ? $"[E] 打开没收保险柜（内有 {count} 种被没收道具）"
                    : "没收保险柜（空）";
            }

            if (_rewardTaken) return $"父母卧室保险柜（已取走{L3_Constants.GetItemDisplayName(rewardItem)}）";

            if (bridge.GetFlag(L3_Constants.FlagSafeOpen))
                return $"[E] 取出【{L3_Constants.GetItemDisplayName(rewardItem)}】";

            return bridge.HasItem(L3_ItemId.SafeClue)
                ? "[E] 输入保险柜密码（已持有密码线索）"
                : "[E] 父母卧室保险柜（需要书房的密码线索）";
        }

        public bool CanInteract(L3_CoreBridge bridge)
        {
            if (bridge == null) return false;
            if (isConfiscatedSafe) return bridge.GetConfig().keepConfiscatedSafe && bridge.ConfiscatedSnapshot.Count > 0;
            return !_rewardTaken;
        }

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;

            if (isConfiscatedSafe)
            {
                if (!bridge.GetConfig().keepConfiscatedSafe)
                {
                    bridge.Notify("没收保险柜当前在 L3_LevelConfig 中已关闭（被没收道具已退回原位）。");
                    return;
                }

                int recovered = bridge.RetrieveAllConfiscatedItems();
                bridge.Notify(recovered > 0
                    ? $"从没收保险柜偷回了 {recovered} 件被没收道具！"
                    : "没收保险柜里没有东西或背包已满。");
                return;
            }

            if (_rewardTaken) return;

            if (bridge.GetFlag(L3_Constants.FlagSafeOpen))
            {
                if (bridge.TryAddItem(rewardItem))
                {
                    _rewardTaken = true;
                }
                return;
            }

            if (!bridge.HasItem(L3_ItemId.SafeClue))
            {
                bridge.Notify("先在二楼书房查找保险柜密码线索。");
                return;
            }

            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (keypadOverlay != null)
            {
                var cfg = bridge.GetConfig();
                string hint = $"密码线索显示：{cfg.safePasscode}";

                keypadOverlay.Open(
                    "父母主卧保险柜",
                    cfg.safePasscode,
                    hint,
                    onSuccess: () =>
                    {
                        bridge.SetFlag(L3_Constants.FlagSafeOpen, true);
                        if (visualRenderer != null) visualRenderer.color = openedColor;
                        bridge.Notify("保险柜已打开！");
                        if (bridge.TryAddItem(rewardItem))
                        {
                            _rewardTaken = true;
                        }
                    }
                );
            }
        }
    }
}
