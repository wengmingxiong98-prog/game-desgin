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
            string lockFlag = rewardItem == L3_ItemId.Key1 ? L3_Constants.FlagFrontLock1Open : L3_Constants.FlagFrontLock2Open;
            if (bridge.GetFlag(lockFlag)) return;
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
                    return "Confiscated items safe (disabled)";

                int count = bridge.ConfiscatedSnapshot.Count;
                return count > 0
                    ? $"[E] Take back confiscated items ({count})"
                    : "Confiscated items safe (empty)";
            }

            if (_rewardTaken) return $"Parents' safe (empty)";

            if (bridge.GetFlag(L3_Constants.FlagSafeOpen))
                return $"[E] Take {L3_Constants.GetItemDisplayName(rewardItem)}";

            return bridge.HasItem(L3_ItemId.SafeClue)
                ? "[E] Enter safe code"
                : "[E] Safe (find the code in the study)";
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
                    bridge.Notify("This safe is disabled. Confiscated items are back in their places.");
                    return;
                }

                int recovered = bridge.RetrieveAllConfiscatedItems();
                bridge.Notify(recovered > 0
                    ? $"Took back {recovered} confiscated item(s)!"
                    : "The safe is empty or your backpack is full.");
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
                bridge.Notify("Find the safe code clue in the study upstairs first.");
                return;
            }

            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (keypadOverlay != null)
            {
                var cfg = bridge.GetConfig();
                string hint = $"Code {cfg.safePasscode}";

                keypadOverlay.Open(
                    "Parents' Safe",
                    cfg.safePasscode,
                    hint,
                    onSuccess: () =>
                    {
                        bridge.SetFlag(L3_Constants.FlagSafeOpen, true);
                        if (visualRenderer != null) visualRenderer.color = openedColor;
                        bridge.Notify("The safe is open!");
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
