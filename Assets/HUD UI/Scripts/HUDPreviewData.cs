using System;
using UnityEngine;
namespace HouseArrest.HUDUI
{
    [Serializable]
    public sealed class HUDItemData
    {
        public string itemName;
        public Texture itemIcon;
        [Min(0)] public int quantity;
        public bool IsOccupied => !string.IsNullOrWhiteSpace(itemName) && quantity > 0;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class HUDPreviewData : MonoBehaviour
    {
        public enum Character { Alex, Leo, Mia, Nina }
        public enum Level { L1, L2, L3 }
        [Tooltip("Enable only in the independent HUD development scene. Disable for gameplay integration.")]
        public bool usePreviewData;
        [Header("Character - existing CharacterData supplies capacities")]
        public Character previewCharacter;
        public bool previewTraitAvailable = true;
        [Range(0,4)] public int previewRemainingStrikes = 3;
        [Header("Level and objective")]
        public Level previewLevel;
        public string previewLevelName;
        [TextArea] public string previewObjective;
        public bool previewObjectiveExpanded = true;
        [Header("Party time - development only")]
        [Min(0)] public int previewPartyHours;
        [Range(0,59)] public int previewPartyMinutes = 3;
        [Range(0,59)] public int previewPartySeconds = 0;
        public bool previewRunCountdown = true;
        [Tooltip("Show minutes:seconds so the countdown visibly changes every second. Disable for hours:minutes.")]
        public bool previewShowSeconds = true;
        [Header("Inventory - selected item is derived from this array")]
        public HUDItemData[] previewInventoryItems = new HUDItemData[6];
        [Range(-1,5)] public int previewSelectedSlotIndex = -1;
        [Header("Interaction")]
        public bool previewShowInteraction = true;
        public string previewInteractionAction = "Open Door";
        [Header("Suspicion - standalone visual, no detection calculation")]
        public bool previewShowSuspicion;
        [Range(0,1)] public float previewSuspicion;
        [Header("Notifications")]
        public bool previewShowNotification;
        public string previewNotification = "Doge is barking!";
        [Min(.2f)] public float previewNotificationDuration = 3;
        [Header("Visual states")]
        public bool previewIsDetected, previewIsHiding, previewIsPaused, previewIsCutscene;
        public bool previewStrikeLostFlash;
        [Range(0,3)] public int previewLostStrikeIndex;
        [SerializeField] private HUDController controller;
        private bool pending = true;
        private bool wasPreview;
        private double previewSeconds;
        private double configuredSeconds;
        private bool timerInitialized;
        public void Configure(HUDController target) { controller=target;pending=true; }
        private void OnEnable() => pending=true;
        private void OnValidate() => pending=true;
        public void RefreshPreview() => pending=true;
        private void Update()
        {
            if(controller==null)controller=GetComponent<HUDController>();
            if(controller==null)return;
            if(pending)
            {
                pending=false;
                if(usePreviewData)
                {
                    double startSeconds=Math.Max(0,previewPartyHours*3600d+previewPartyMinutes*60d+previewPartySeconds);
                    if(!timerInitialized || !wasPreview || startSeconds!=configuredSeconds)
                    {
                        previewSeconds=startSeconds;
                        configuredSeconds=startSeconds;
                        timerInitialized=true;
                    }
                    controller.ApplyPreviewData(this);
                    controller.UpdatePartyCountdown(previewSeconds,previewShowSeconds);
                }
                else if(!Application.isPlaying || wasPreview) controller.InitializeHUD();
                wasPreview=usePreviewData;
            }
            if(Application.isPlaying && usePreviewData && previewRunCountdown && !previewIsPaused && !previewIsCutscene && !controller.IsPauseMenuOpen)
            {
                previewSeconds=Math.Max(0,previewSeconds-Time.unscaledDeltaTime);
                controller.UpdatePartyCountdown(previewSeconds,previewShowSeconds);
            }
        }
    }
}
