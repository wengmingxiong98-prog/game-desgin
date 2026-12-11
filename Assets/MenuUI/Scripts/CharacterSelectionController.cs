using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    public sealed class CharacterSelectionController : MonoBehaviour
    {
        [Serializable]
        public sealed class CardView
        {
            public Button button;
            public RawImage frame;
            public RawImage selectionGlow;
            public RawImage badge;
        }

        [SerializeField] private CharacterData[] characters;
        [SerializeField] private CardView[] cards;
        [SerializeField] private Texture normalCard;
        [SerializeField] private Text characterName, archetype, traitDescription, difficultyTag, playstyle;
        [SerializeField] private RawImage detailPortrait, traitIcon;
        [SerializeField] private RawImage[] difficultyStars;
        [SerializeField] private Texture filledStar, emptyStar;
        [SerializeField] private Button backButton, confirmButton;
        [SerializeField] private string nextScene = "LevelSelection";
        [SerializeField] private int selectedIndex;
        private UnityAction[] clickHandlers;
        private bool isTransitioning;
        private Canvas canvas;
        private float lastScale = -1;

        public CharacterData SelectedCharacter => characters == null || characters.Length == 0 ? null : characters[selectedIndex];
        public string DisplayedName => characterName.text;
        public string DisplayedDescription => traitDescription.text;
        public string NextScene => nextScene;

        public void Configure(CharacterData[] data, CardView[] views, Texture normal, Texture selected,
            Text nameLabel, Text archetypeLabel, Text descriptionLabel, Text difficultyLabel, Text playstyleLabel,
            RawImage photo, RawImage abilityIcon, RawImage[] stars, Texture filled, Texture empty, Button back, Button confirm)
        {
            characters = data; cards = views; normalCard = normal;
            characterName = nameLabel; archetype = archetypeLabel; traitDescription = descriptionLabel;
            difficultyTag = difficultyLabel; playstyle = playstyleLabel; detailPortrait = photo; traitIcon = abilityIcon;
            difficultyStars = stars; filledStar = filled; emptyStar = empty; backButton = back; confirmButton = confirm;
            SelectCharacter(0, false);
        }

        private void OnEnable()
        {
            if (cards == null || cards.Length == 0) return;
            clickHandlers = new UnityAction[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                clickHandlers[i] = () => SelectCharacter(index, true);
                cards[i].button.onClick.AddListener(clickHandlers[i]);
            }
            backButton.onClick.AddListener(Back);
            confirmButton.onClick.AddListener(Confirm);
        }

        private void Start()
        {
            nextScene = MenuSceneNavigation.TakeDestination(nextScene);
            int restore = GameSession.selectedCharacter == null ? 0 : Array.FindIndex(characters, c => c.id == GameSession.selectedCharacter.id);
            SelectCharacter(Mathf.Max(0, restore), false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cards[selectedIndex].button.gameObject);
        }

        private void OnDisable()
        {
            if (clickHandlers == null) return;
            for (int i = 0; i < cards.Length; i++) cards[i].button.onClick.RemoveListener(clickHandlers[i]);
            backButton.onClick.RemoveListener(Back);
            confirmButton.onClick.RemoveListener(Confirm);
        }

        private void Update()
        {
            if (!isTransitioning && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
        }

        private void LateUpdate()
        {
            if (canvas == null) canvas = GetComponent<Canvas>();
            if (canvas == null || Mathf.Approximately(lastScale, canvas.scaleFactor)) return;
            lastScale = canvas.scaleFactor;
            foreach (var text in GetComponentsInChildren<Text>())
            {
                text.font.RequestCharactersInTexture(text.text, Mathf.CeilToInt(text.fontSize * lastScale), text.fontStyle);
                text.SetAllDirty();
            }
        }

        public void SelectCharacter(int index, bool playSound)
        {
            if (isTransitioning || characters == null || index < 0 || index >= characters.Length) return;
            if (playSound) MenuClickAudio.Play();
            selectedIndex = index;
            var data = characters[index];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].frame.texture = normalCard;
                if (cards[i].selectionGlow != null) cards[i].selectionGlow.gameObject.SetActive(i == index);
                if (cards[i].badge != null) cards[i].badge.gameObject.SetActive(i == index);
            }
            characterName.text = data.displayName.ToUpperInvariant();
            archetype.text = data.archetype;
            traitDescription.text = data.traitDescription;
            difficultyTag.text = "(" + data.difficultyTag + ")";
            playstyle.text = data.playstyle;
            detailPortrait.texture = data.detailPortrait;
            detailPortrait.uvRect = data.detailPortraitUV;
            var photoRect = detailPortrait.rectTransform;
            photoRect.anchorMin = photoRect.anchorMax = photoRect.pivot = new Vector2(.5f,.5f);
            photoRect.anchoredPosition = new Vector2(0,2);
            float aspect = data.detailPortrait.width * data.detailPortraitUV.width / (data.detailPortrait.height * data.detailPortraitUV.height);
            photoRect.sizeDelta = aspect >= 56f/53 ? new Vector2(56,56/aspect) : new Vector2(53*aspect,53);
            traitIcon.texture = data.traitIcon;
            traitIcon.uvRect = data.id == "nina" ? new Rect(22f/256, 46f/256, 208f/256, 171f/256) : new Rect(0,0,1,1);
            for (int i = 0; i < difficultyStars.Length; i++) difficultyStars[i].texture = i < data.difficultyStars ? filledStar : emptyStar;
        }

        public void Confirm()
        {
            if (isTransitioning || SelectedCharacter == null) return;
            confirmButton.GetComponent<ConfirmButtonVisual>()?.Commit();
            GameSession.selectedCharacter = SelectedCharacter;
            isTransitioning = true;
            StartCoroutine(NavigateAfterClick(true, MenuClickAudio.Play()));
        }

        public void Back()
        {
            if (isTransitioning) return;
            backButton.GetComponent<ConfirmButtonVisual>()?.Commit();
            isTransitioning = true;
            StartCoroutine(NavigateAfterClick(false, MenuClickAudio.Play()));
        }

        private IEnumerator NavigateAfterClick(bool startGame, float duration)
        {
            duration = Mathf.Max(duration, .12f);
            yield return new WaitForSecondsRealtime(duration);
            if (startGame) LoadingScreenController.OpenLoadingScene(nextScene);
            else LoadingScreenController.OpenLoadingScene("MainMenu");
        }
    }
}
