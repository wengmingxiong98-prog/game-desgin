using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    public sealed class LevelSelectionController : MonoBehaviour
    {
        [Serializable] public sealed class LevelCard
        {
            public Button selectButton, startButton;
            public RawImage frame, preview;
            public GameObject lockedButton;
            public Text status;
            public RawImage[] stars;
            public Texture unlockedPreview, lockedPreview;
        }
        [SerializeField] private LevelCard[] cards;
        [SerializeField] private Texture normalCard, selectedCard, lockedCard, goldStar, emptyStar;
        [SerializeField] private Button backButton, changeCharacterButton;
        [SerializeField] private CharacterData fallbackCharacter;
        [SerializeField] private Text characterName, ability, notice;
        [SerializeField] private RawImage portrait, traitIcon;
        [SerializeField, Min(1), Tooltip("Nina only: smallest allowed ability font size. The scene's font size remains the maximum.")]
        private int ninaMinimumAbilityFontSize = 8;
        private bool abilityLayoutCaptured, authoredAbilityBestFit;
        private int authoredAbilityFontSize, authoredAbilityMinSize, authoredAbilityMaxSize;
        private HorizontalWrapMode authoredAbilityWrap;
        private VerticalWrapMode authoredAbilityOverflow;
        private Vector2 authoredAbilitySizeDelta;
        private int selectedIndex;
        private bool navigating;
        public int SelectedLevel => selectedIndex + 1;

        public void Configure(LevelCard[] views, Texture normal, Texture selected, Texture locked,
            Texture gold, Texture empty, Button back, Button change, CharacterData fallback,
            Text nameLabel, Text abilityLabel, Text noticeLabel, RawImage photo, RawImage icon)
        {
            cards=views; normalCard=normal;selectedCard=selected;lockedCard=locked;goldStar=gold;emptyStar=empty;
            backButton=back;changeCharacterButton=change;fallbackCharacter=fallback;
            characterName=nameLabel;ability=abilityLabel;notice=noticeLabel;portrait=photo;traitIcon=icon;
        }
        private void Start()
        {
            for(int i=0;i<cards.Length;i++)
            {
                int index=i;
                cards[i].selectButton.onClick.AddListener(()=>SelectLevel(index));
                cards[i].startButton.onClick.AddListener(()=>PressStart(index));
            }
            backButton.onClick.AddListener(Back);
            changeCharacterButton.onClick.AddListener(ChangeCharacter);
            Refresh();
        }
        public void RefreshCharacter()
        {
            var character=GameSession.selectedCharacter != null ? GameSession.selectedCharacter : fallbackCharacter;
            if(character==null)return;
            characterName.text=character.displayName+" - "+character.archetype;
            // Keep the scene's authored layout; only replace the selected character's content.
            // Descriptions on the character-selection page contain manual line breaks.
            // Here, the footer's own text box decides where to wrap.
            ability.text=string.Join(" ",(character.traitDescription ?? "").Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
            FitAbilityForCharacter(character.id);
            portrait.texture=character.detailPortrait;portrait.uvRect=character.detailPortraitUV;
            traitIcon.texture=character.traitIcon;
            traitIcon.uvRect=new Rect(0,0,1,1);
            if(character.id=="nina") traitIcon.uvRect=new Rect(22f/256,46f/256,208f/256,171f/256);
        }
        private void FitAbilityForCharacter(string characterId)
        {
            if(!abilityLayoutCaptured)
            {
                authoredAbilityFontSize=ability.fontSize;
                authoredAbilityBestFit=ability.resizeTextForBestFit;
                authoredAbilityMinSize=ability.resizeTextMinSize;
                authoredAbilityMaxSize=ability.resizeTextMaxSize;
                authoredAbilityWrap=ability.horizontalOverflow;
                authoredAbilityOverflow=ability.verticalOverflow;
                authoredAbilitySizeDelta=ability.rectTransform.sizeDelta;
                abilityLayoutCaptured=true;
            }
            // Restore the authored settings when another character is selected.
            ability.fontSize=authoredAbilityFontSize;
            ability.resizeTextForBestFit=authoredAbilityBestFit;
            ability.resizeTextMinSize=authoredAbilityMinSize;
            ability.resizeTextMaxSize=authoredAbilityMaxSize;
            ability.horizontalOverflow=authoredAbilityWrap;
            ability.verticalOverflow=authoredAbilityOverflow;
            ability.rectTransform.sizeDelta=authoredAbilitySizeDelta;
            if(characterId!="nina")return;
            // The authored text box extends under the button. Reserve a gap for Nina's longer text.
            var buttonCorners=new Vector3[4];
            ((RectTransform)changeCharacterButton.transform).GetWorldCorners(buttonCorners);
            float buttonLeft=float.PositiveInfinity;
            foreach(var corner in buttonCorners)
                buttonLeft=Mathf.Min(buttonLeft,ability.rectTransform.InverseTransformPoint(corner).x);
            float availableWidth=Mathf.Max(1,buttonLeft-ability.rectTransform.rect.xMin-10);
            ability.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Min(ability.rectTransform.rect.width,availableWidth));
            ability.horizontalOverflow=HorizontalWrapMode.Wrap;
            ability.verticalOverflow=VerticalWrapMode.Truncate;
            int ninaMaximumSize=Mathf.Max(1,Mathf.FloorToInt(authoredAbilityFontSize*.85f));
            ability.resizeTextMinSize=Mathf.Clamp(ninaMinimumAbilityFontSize,1,ninaMaximumSize);
            ability.resizeTextMaxSize=ninaMaximumSize;
            ability.resizeTextForBestFit=true;
        }
        private void Update()
        {
            if(!navigating && Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
        }
        public void Refresh()
        {
            RefreshCharacter();
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i];bool unlocked=LevelProgress.IsUnlocked(i+1);int earned=LevelProgress.Stars(i+1);
                card.selectButton.interactable=unlocked;
                card.startButton.gameObject.SetActive(unlocked);
                card.lockedButton.SetActive(!unlocked);
                card.frame.texture=!unlocked?lockedCard:(i==selectedIndex?selectedCard:normalCard);
                card.preview.texture=unlocked?card.unlockedPreview:card.lockedPreview;
                card.status.text=!unlocked?"Locked":earned>0?"Completed":"Available";
                card.status.color=!unlocked?new Color32(105,83,68,255):earned>0?new Color32(55,110,38,255):new Color32(104,48,24,255);
                for(int j=0;j<card.stars.Length;j++) card.stars[j].texture=j<earned?goldStar:emptyStar;
            }
        }
        public void SelectLevel(int index)
        {
            if(navigating || index<0 || index>=cards.Length || !LevelProgress.IsUnlocked(index+1))return;
            selectedIndex=index;MenuClickAudio.Play();notice.text="";Refresh();
        }
        public void PressStart(int index)
        {
            if(navigating || index<0 || index>=cards.Length || !LevelProgress.IsUnlocked(index+1))return;
            selectedIndex=index;Refresh();
            float clickDuration=MenuClickAudio.Play();
            cards[index].startButton.GetComponent<ConfirmButtonVisual>().Commit();
            notice.text="";
            string sceneName=SceneForLevel(index+1);
            if(string.IsNullOrEmpty(sceneName))
            {
                notice.text="This level is not available yet.";
                return;
            }
            navigating=true;
            StartCoroutine(LeaveAfterClick(sceneName,clickDuration));
        }
        private static string SceneForLevel(int level)
        {
            if(level==1)return "Level1";
            if(level==2)return "L2_House";
            if(level==3)return "L3_Countermeasures";
            return null;
        }
        public void Back() => Navigate(backButton,"MainMenu");
        public void ChangeCharacter() => Navigate(changeCharacterButton,"CharacterSelection");
        private void Navigate(Button button,string destination)
        {
            if(navigating)return;navigating=true;
            button.GetComponent<ConfirmButtonVisual>()?.Commit();
            StartCoroutine(LeaveAfterClick(destination,Mathf.Max(.12f,MenuClickAudio.Play())));
        }
        private IEnumerator LeaveAfterClick(string destination,float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            LoadingScreenController.OpenLoadingScene(destination);
        }
    }
}
