using System;
using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace HouseArrest.HUDUI
{
    [DisallowMultipleComponent]
    public sealed class HUDController : MonoBehaviour
    {
        [Serializable] public sealed class SlotEvent : UnityEvent<int> { }
        [Serializable] public sealed class FeedbackEvent : UnityEvent<string> { }
        [Header("Optional integration events - no production managers are created")]
        public UnityEvent pauseRequested = new UnityEvent();
        public SlotEvent inventorySlotRequested = new SlotEvent();
        public UnityEvent uiClickRequested = new UnityEvent();
        public FeedbackEvent feedbackRequested = new FeedbackEvent();
        [Header("Existing CharacterData assets: Alex, Leo, Mia, Nina")]
        public CharacterData[] characters;
        [Header("Scene view references")]
        public HUDPreviewData preview;
        public CanvasGroup standardGroup;
        public RectTransform objectivePanel;
        public Text levelName, objective, countdown, characterName, traitLabel, strikeLabel, inventoryCount;
        public Text levelBadge;
        public string CurrentLevelName { get; private set; } = "—";
        private string pauseLevelNameOverride;
        public string CurrentPauseLevelName => string.IsNullOrEmpty(pauseLevelNameOverride) ? CurrentLevelName : pauseLevelNameOverride;
        public GameObject objectiveBody, characterPanel, interactionPrompt, selectedItemPanel;
        public Button collapseButton, pauseButton;
        public Text collapseLabel, interactionAction, selectedItemName, selectedItemQuantity;
        public RawImage portrait, traitIcon, selectedItemIcon;
        public Texture agilityIcon;
        public RawImage[] hearts;
        public Texture fullHeart, emptyHeart;
        public HUDItemSlot[] slots;
        public HUDNotification notification;
        public RawImage detectedOverlay, hidingOverlay;
        [Tooltip("Optional reusable world-space view. Assign the actual player's meter during integration.")]
        public SuspicionMeter suspicionMeter;
        [Header("Feedback durations")]
        [Min(.1f)] public float detectionDuration=1.2f;
        [Range(0,1)] public float detectionOpacity=.55f;
        private bool expanded=true, promptAvailable, hidden, paused, cutscene, hudVisible=true;
        private bool detected;
        private CharacterData currentCharacter;
        private HUDItemData[] displayedItems=Array.Empty<HUDItemData>();
        private int capacity, selectedSlot=-1, remainingStrikes, maximumStrikes;
        private Coroutine detectionRoutine, strikeRoutine;
        private bool initialized;
        public int InventoryCapacity=>capacity;
        public int MaximumStrikes=>maximumStrikes;
        public int RemainingStrikes=>remainingStrikes;
        public int SelectedSlot=>selectedSlot;
        public CharacterData DisplayedCharacter=>currentCharacter;
        public bool IsObjectiveExpanded=>expanded;
        public bool IsPauseMenuOpen => GetComponent<HUDPauseMenu>() is HUDPauseMenu menu && menu.IsOpen;
        public bool CanOpenPause => hudVisible && !cutscene && !paused;
        public string RemainingTimeLabel { get; private set; } = "--:--";
        private void Start(){InitializeHUD();BindUI();}
        private void BindUI()
        {
            if(initialized)return;initialized=true;
            if(collapseButton!=null)collapseButton.onClick.AddListener(ToggleObjectivePanel);
            if(pauseButton!=null)pauseButton.onClick.AddListener(OnPauseButtonClicked);
            if(slots!=null)for(int i=0;i<slots.Length;i++){int index=i;if(slots[i]?.button!=null)slots[i].button.onClick.AddListener(()=>OnSlotClicked(index));}
        }
        public void InitializeHUD()
        {
            if(preview!=null && preview.usePreviewData){ApplyPreviewData(preview);return;}
            UpdateLevelName("—");UpdateObjective("");UpdatePartyCountdownUnavailable();
            HideInteractionPrompt();ClearSelectedItemDisplay();
            UpdateCharacterDisplay(GameSession.selectedCharacter);
            // Unknown live strike and inventory values stay blank until their gameplay systems report them.
            UpdateStrikeDisplay(0,0);UpdateInventoryDisplay(Array.Empty<HUDItemData>(),0,-1);
            notification?.HideNotification();SetDetectedState(false);SetHidingState(false);SetPausedState(false);SetCutsceneState(false);
        }
        public void ApplyPreviewData(HUDPreviewData data)
        {
            if(data==null || !data.usePreviewData)return;
            int index=(int)data.previewCharacter;
            var character=characters!=null && index<characters.Length?characters[index]:null;
            UpdateCharacterDisplay(character);UpdateTraitState(data.previewTraitAvailable);
            UpdateStrikeDisplay(data.previewRemainingStrikes,character!=null?character.maxStrikes:0);
            string[] levels={"L1 — The Bedroom Breakout","L2 — House Lockdown","L3 — House Lockdown: Countermeasures"};
            string[] objectives={"Escape the bedroom.","Escape the house.","Escape the house and reach Sam's party."};
            int level=Mathf.Clamp((int)data.previewLevel,0,2);
            UpdateLevelName(string.IsNullOrWhiteSpace(data.previewLevelName)?levels[level]:data.previewLevelName);
            UpdateObjective(string.IsNullOrWhiteSpace(data.previewObjective)?objectives[level]:data.previewObjective);
            SetObjectiveExpanded(data.previewObjectiveExpanded);
            UpdatePartyCountdown(data.previewPartyHours*3600d+data.previewPartyMinutes*60d+data.previewPartySeconds,data.previewShowSeconds);
            UpdateInventoryDisplay(data.previewInventoryItems,character!=null?character.inventorySlots:0,data.previewSelectedSlotIndex);
            if(data.previewShowInteraction)ShowInteractionPrompt(data.previewInteractionAction);else HideInteractionPrompt();
            if(suspicionMeter!=null){suspicionMeter.UpdateSuspicionMeter(data.previewSuspicion);suspicionMeter.SetVisible(data.previewShowSuspicion);}
            if(notification!=null)
            {
                if(Application.isPlaying && data.previewShowNotification)notification.ShowNotification(data.previewNotification,data.previewNotificationDuration);
                else notification.SetPreview(data.previewShowNotification,data.previewNotification);
            }
            SetDetectedState(data.previewIsDetected);SetHidingState(data.previewIsHiding);SetPausedState(data.previewIsPaused);SetCutsceneState(data.previewIsCutscene);
            if(Application.isPlaying && data.previewStrikeLostFlash)PlayStrikeLostEffect(data.previewLostStrikeIndex);
        }
        public void UpdateLevelName(string text)
        {
            CurrentLevelName = text ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(CurrentLevelName,
                @"^\s*(L\d+)\s*(?:[—–:\-]\s*)?(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (levelBadge != null) levelBadge.text = match.Success ? match.Groups[1].Value.ToUpperInvariant() : "—";
            if (levelName != null) levelName.text = levelBadge != null && match.Success ? match.Groups[2].Value : CurrentLevelName;
        }
        public void UpdatePauseLevelName(string text){pauseLevelNameOverride = text ?? "";}
        public void UpdateObjective(string text)
        {
            if(objective==null)return;
            objective.text=string.IsNullOrEmpty(text)?"":"Objective: "+text;
            if(Application.isPlaying)FitObjectiveBacking();
        }
        private RectTransform objectiveBacking;
        /// <summary>Dark strip behind the objective, so the pale text stays readable over pale walls.</summary>
        private void FitObjectiveBacking()
        {
            var label=objective.rectTransform;
            if(objectiveBacking==null)
            {
                var strip=new GameObject("Objective Backing",typeof(RectTransform),typeof(Image),typeof(LayoutElement));
                objectiveBacking=(RectTransform)strip.transform;
                objectiveBacking.SetParent(label.parent,false);
                objectiveBacking.SetSiblingIndex(label.GetSiblingIndex());
                objectiveBacking.pivot=new Vector2(0,.5f);
                strip.GetComponent<LayoutElement>().ignoreLayout=true;
                var image=strip.GetComponent<Image>();
                image.color=new Color32(58,32,44,215);image.raycastTarget=false;
            }
            objectiveBacking.gameObject.SetActive(objective.text.Length>0);
            objectiveBacking.localPosition=label.localPosition+new Vector3(label.rect.xMin-6,label.rect.center.y,0);
            objectiveBacking.sizeDelta=new Vector2(Mathf.Min(objective.preferredWidth,label.rect.width)+14,30);
        }
        public void ToggleObjectivePanel(){uiClickRequested.Invoke();SetObjectiveExpanded(!expanded);}
        public void SetObjectiveExpanded(bool value)
        {
            expanded=value;if(objectiveBody!=null)objectiveBody.SetActive(value);
            if(collapseLabel!=null)collapseLabel.text=value?"v":"^";
            if(objectivePanel!=null)objectivePanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,value?140:78);
        }
        public static string FormatPartyTime(double seconds)
        {
            if(double.IsNaN(seconds)||double.IsInfinity(seconds))return "--:--";
            long minutes=(long)Math.Floor(Math.Max(0,seconds)/60);
            return (minutes/60).ToString("00")+":"+(minutes%60).ToString("00");
        }
        public static string FormatCountdown(double seconds)
        {
            if(double.IsNaN(seconds)||double.IsInfinity(seconds))return "--:--";
            long wholeSeconds=(long)Math.Ceiling(Math.Max(0,seconds));
            return (wholeSeconds/60).ToString("00")+":"+(wholeSeconds%60).ToString("00");
        }
        public void UpdatePartyCountdown(double remainingSeconds,bool showSeconds=true)
        {
            RemainingTimeLabel = FormatCountdown(remainingSeconds);
            if(countdown!=null) countdown.text=showSeconds ? RemainingTimeLabel : FormatPartyTime(remainingSeconds);
        }
        public void UpdatePartyCountdownUnavailable()
        {
            RemainingTimeLabel = "--:--";
            if (countdown != null) countdown.text = RemainingTimeLabel;
        }
        public void OnPauseButtonClicked()
        {
            uiClickRequested.Invoke();
            GetComponent<HUDPauseMenu>()?.Toggle();
            pauseRequested.Invoke();
        }
        private void OnSlotClicked(int index){if(paused||cutscene)return;uiClickRequested.Invoke();HighlightSelectedSlot(index);inventorySlotRequested.Invoke(index);}
        public void UpdateCharacterDisplay(CharacterData character)
        {
            currentCharacter=character;if(characterPanel!=null)characterPanel.SetActive(character!=null);
            if(character==null)return;
            if(characterName!=null)characterName.text=character.displayName;
            if(portrait!=null){portrait.texture=character.detailPortrait;portrait.uvRect=character.detailPortraitUV;}
            if(traitIcon!=null){traitIcon.texture=character.id=="mia" && agilityIcon!=null?agilityIcon:character.traitIcon;traitIcon.uvRect=character.id=="nina"?new Rect(22f/256,46f/256,208f/256,171f/256):new Rect(0,0,1,1);}
            UpdateTraitState(true);
        }
        public void UpdateTraitState(bool available)
        {
            if(currentCharacter==null)return;
            string text=currentCharacter.traitName;
            // Retain the established character selection labels; Alex's per-level use is HUD state only.
            if(currentCharacter.id=="alex")text+=" ×"+(available?1:0);
            if(traitLabel!=null)traitLabel.text=text;
            if(traitIcon!=null)traitIcon.color=available?Color.white:new Color(.55f,.55f,.55f,1);
            if(traitLabel!=null)traitLabel.color=available?new Color32(255,237,201,255):new Color32(180,170,154,255);
        }
        public void UpdateStrikeDisplay(int remaining,int maximum)
        {
            maximumStrikes=Mathf.Clamp(maximum,0,hearts!=null?hearts.Length:0);remainingStrikes=Mathf.Clamp(remaining,0,maximumStrikes);
            if(hearts==null)return;
            for(int i=0;i<hearts.Length;i++)if(hearts[i]!=null){hearts[i].gameObject.SetActive(i<maximumStrikes);hearts[i].texture=i<remainingStrikes?fullHeart:emptyHeart;hearts[i].color=Color.white;}
            if(strikeLabel!=null)strikeLabel.text=maximumStrikes>0?"Chances":"Chances —";
        }
        public void PlayStrikeLostEffect(int index)
        {
            if(!Application.isPlaying || hearts==null || index<0 || index>=maximumStrikes)return;
            if(strikeRoutine!=null){StopCoroutine(strikeRoutine);foreach(var h in hearts)if(h!=null)h.color=Color.white;}
            strikeRoutine=StartCoroutine(FlashHeart(index));
        }
        private IEnumerator FlashHeart(int index){for(int i=0;i<3;i++){hearts[index].color=new Color(1,.25f,.25f);yield return new WaitForSecondsRealtime(.12f);hearts[index].color=Color.white;yield return new WaitForSecondsRealtime(.12f);}strikeRoutine=null;}
        public void ResetStrikeDisplay()=>UpdateStrikeDisplay(maximumStrikes,maximumStrikes);
        public void UpdateInventoryDisplay(HUDItemData[] items,int inventorySlots,int selectedIndex=-1)
        {
            capacity=Mathf.Clamp(inventorySlots,0,slots!=null?slots.Length:0);displayedItems=items ?? Array.Empty<HUDItemData>();selectedSlot=selectedIndex>=0 && selectedIndex<capacity?selectedIndex:-1;
            int occupied=0;
            if(slots!=null)for(int i=0;i<slots.Length;i++)
            {
                if(slots[i]==null)continue;slots[i].gameObject.SetActive(i<capacity);
                var item=i<displayedItems.Length?displayedItems[i]:null;
                if(i<capacity && item!=null && item.IsOccupied)occupied++;
                slots[i].Display(item,i==selectedSlot);
            }
            if(inventoryCount!=null)inventoryCount.text="Inventory "+occupied+"/"+capacity;
            if(selectedSlot<0 || selectedSlot>=displayedItems.Length || displayedItems[selectedSlot]==null || !displayedItems[selectedSlot].IsOccupied)ClearSelectedItemDisplay();
            else UpdateSelectedItemDisplay(displayedItems[selectedSlot]);
        }
        public void HighlightSelectedSlot(int index)=>UpdateInventoryDisplay(displayedItems,capacity,index);
        public void UpdateSelectedItemDisplay(HUDItemData item)
        {
            if(item==null || !item.IsOccupied){ClearSelectedItemDisplay();return;}
            if(selectedItemPanel!=null)selectedItemPanel.SetActive(true);
            if(selectedItemName!=null)selectedItemName.text=item.itemName;
            if(selectedItemQuantity!=null)selectedItemQuantity.text="×"+item.quantity;
            if(selectedItemIcon!=null){selectedItemIcon.texture=item.itemIcon;selectedItemIcon.enabled=item.itemIcon!=null;}
        }
        public void ClearSelectedItemDisplay(){if(selectedItemPanel!=null)selectedItemPanel.SetActive(false);if(selectedItemName!=null)selectedItemName.text="";if(selectedItemQuantity!=null)selectedItemQuantity.text="";if(selectedItemIcon!=null){selectedItemIcon.texture=null;selectedItemIcon.enabled=false;}}
        public void ShowInteractionPrompt(string action){promptAvailable=!string.IsNullOrWhiteSpace(action);if(interactionAction!=null)interactionAction.text=action ?? "";ApplyVisualState();}
        public void UpdateInteractionPrompt(string action)=>ShowInteractionPrompt(action);
        public void HideInteractionPrompt(){promptAvailable=false;ApplyVisualState();}
        public void ShowNotification(string message,float duration=3,Texture icon=null)=>notification?.ShowNotification(message,duration,icon);
        public void HideNotification()=>notification?.HideNotification();
        public void UpdateSuspicionMeter(float value)=>suspicionMeter?.UpdateSuspicionMeter(value);
        public void SetSuspicionVisible(bool visible)=>suspicionMeter?.SetVisible(visible);
        public void PlayDetectionEffect()
        {
            feedbackRequested.Invoke("Detection");suspicionMeter?.PlaySuspicionWarning();
            if(!Application.isPlaying){SetDetectedState(true);return;}
            if(detectionRoutine!=null)StopCoroutine(detectionRoutine);detectionRoutine=StartCoroutine(DetectionFlash());
        }
        private IEnumerator DetectionFlash(){SetDetectedState(true);float t=0;while(t<detectionDuration){t+=Time.unscaledDeltaTime;SetOverlay(detectedOverlay,(.35f+.2f*Mathf.Sin(t*18))*Mathf.Clamp01(1-t/detectionDuration));yield return null;}SetDetectedState(false);detectionRoutine=null;}
        public void SetDetectedState(bool value){detected=value;ApplyVisualState();}
        public void SetHidingState(bool value){hidden=value;ApplyVisualState();}
        public void SetPausedState(bool value){paused=value;ApplyVisualState();}
        public void SetCutsceneState(bool value){cutscene=value;ApplyVisualState();}
        public void SetHUDVisibility(bool value){hudVisible=value;ApplyVisualState();}
        public void RestoreHUDState()=>ApplyVisualState();
        private void ApplyVisualState()
        {
            bool visible=hudVisible && !cutscene;
            if(standardGroup!=null){standardGroup.alpha=!visible?0:paused?.4f:detected?1:hidden?.5f:1;standardGroup.interactable=visible && !paused;standardGroup.blocksRaycasts=visible && !paused;}
            if(interactionPrompt!=null)interactionPrompt.SetActive(visible && !paused && promptAvailable);
            SetOverlay(detectedOverlay,visible && detected?detectionOpacity:0);SetOverlay(hidingOverlay,visible && hidden?.65f:0);
            suspicionMeter?.SetCutsceneHidden(!visible);
        }
        private static void SetOverlay(RawImage image,float opacity){if(image!=null){var color=image.color;color.a=opacity;image.color=color;}}
    }
}
