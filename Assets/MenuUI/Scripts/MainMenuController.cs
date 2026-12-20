using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    /// <summary>Presentation and integration hooks for the reference main menu.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [Serializable]
        public sealed class MenuEntry
        {
            public Button button;
            public RawImage background;
            public Text label;
            public UnityEvent onPressed = new UnityEvent();
        }

        [SerializeField] private MenuEntry[] entries;
        [SerializeField] private Texture normalTexture;
        [SerializeField] private Texture selectedTexture;
        [SerializeField] private RectTransform accent;
        [SerializeField] private int selectedIndex = -1;
        private UnityAction[] clickHandlers;
        private Canvas menuCanvas;
        private float lastCanvasScale = -1;
        private ExitConfirmation exitDialog;
        [SerializeField] private LoadingScreenController loadingScreen;
        [SerializeField] private CharacterData[] resumeCharacters;
        private bool isStartingGame;
        public bool IsLoading => isStartingGame || (loadingScreen != null && loadingScreen.IsLoading);
        public void ConfigureLoading(LoadingScreenController screen) => loadingScreen = screen;

        // Crop only the transparent padding through UVs; source artwork stays intact.
        private static readonly Rect NormalUV = new Rect(76f / 2172f, 128f / 724f, 2020f / 2172f, 468f / 724f);
        private static readonly Rect SelectedUV = new Rect(76f / 2172f, 120f / 724f, 2020f / 2172f, 486f / 724f);
        private static readonly Color Cream = new Color32(255, 232, 185, 255);

        public int SelectedIndex => selectedIndex;

        public void Configure(MenuEntry[] items, Texture normal, Texture selected, RectTransform marker)
        {
            entries = items;
            normalTexture = normal;
            selectedTexture = selected;
            accent = marker;
            Select(-1);
        }

        private void OnEnable()
        {
            if (entries == null || entries.Length == 0) return;
            clickHandlers = new UnityAction[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                int index = i;
                clickHandlers[i] = () => Press(index);
                entries[i].button.onClick.AddListener(clickHandlers[i]);
            }
            Select(-1);
            EnsureExitDialog();
        }

        private void Start()
        {
            EnsureExitDialog();
            if (entries.Length > 1 && !ExitSave.Available)
            {
                entries[1].button.interactable = false;
                entries[1].label.color = Color.gray;
            }
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void EnsureExitDialog()
        {
            if (exitDialog == null) exitDialog = GetComponent<ExitConfirmation>();
            if (exitDialog == null) exitDialog = gameObject.AddComponent<ExitConfirmation>();
            if (!exitDialog.IsInitialized)
                exitDialog.Initialize(this, entries[0].label.font, normalTexture, selectedTexture,
                    accent.GetComponent<RawImage>().texture, entries[4].button.gameObject);
        }

        private void LateUpdate()
        {
            if (menuCanvas == null) menuCanvas = GetComponent<Canvas>();
            if (menuCanvas == null || entries == null) return;
            float scale = menuCanvas.scaleFactor;
            if (Mathf.Approximately(scale, lastCanvasScale)) return;
            lastCanvasScale = scale;
            // Fixed-size children do not resize when CanvasScaler changes scale. Refresh
            // dynamic glyphs explicitly so a resized Game view never stretches old text.
            foreach (var text in GetComponentsInChildren<Text>())
            {
                text.font.RequestCharactersInTexture(text.text,
                    Mathf.CeilToInt(text.fontSize * scale), text.fontStyle);
                text.SetAllDirty();
            }
        }

        private void OnDisable()
        {
            if (entries == null || clickHandlers == null) return;
            // Remove only this controller's handlers, preserving Inspector integration events.
            for (int i = 0; i < entries.Length; i++)
                entries[i].button.onClick.RemoveListener(clickHandlers[i]);
        }

        public void Select(int index)
        {
            if (entries == null || index < -1 || index >= entries.Length) return;
            selectedIndex = index;
            for (int i = 0; i < entries.Length; i++)
            {
                bool selected = i == index;
                entries[i].background.texture = selected ? selectedTexture : normalTexture;
                entries[i].background.uvRect = selected ? SelectedUV : NormalUV;
                entries[i].label.color = entries[i].button.interactable ? Cream : Color.gray;
            }

            accent.gameObject.SetActive(index >= 0);
            if (index < 0) return;
            // Anchor to the button itself so canvas scaling cannot drift the marker.
            var row = (RectTransform)entries[index].button.transform;
            accent.SetParent(row, false);
            accent.anchorMin = accent.anchorMax = Vector2.one;
            accent.pivot = new Vector2(.5f, .5f);
            accent.sizeDelta = new Vector2(37.44f, 30.65f);
            accent.anchoredPosition = new Vector2(5, 3);
            accent.localRotation = Quaternion.Euler(0, 0, -28.87f);
            accent.SetAsLastSibling();
        }

        public void Press(int index)
        {
            if (IsLoading) return;
            if (index == 4) EnsureExitDialog();
            if (exitDialog != null && exitDialog.IsOpen) return;
            float clickDuration = MenuClickAudio.Play();
            Select(index);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(entries[index].button.gameObject);
            if (index == 0 && loadingScreen != null && Application.isPlaying)
            {
                isStartingGame = true;
                StartCoroutine(OpenCharacterSelectionAfterClick(clickDuration));
            }
            else if (index == 1 && Application.isPlaying)
            {
                if (ExitSave.Continue(resumeCharacters)) isStartingGame = true;
                else entries[1].button.interactable = false;
            }
            else if (index == 2 && Application.isPlaying) MenuSceneNavigation.OpenSettings();
            else if (index == 3 && Application.isPlaying && MenuSceneNavigation.CanLoadScene("Credits"))
            {
                isStartingGame = true;
                StartCoroutine(OpenCreditsAfterClick(clickDuration));
            }
            else if (index == 4 && exitDialog != null) exitDialog.Open();
            else entries[index].onPressed.Invoke();
        }

        private System.Collections.IEnumerator OpenCreditsAfterClick(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            MenuSceneNavigation.LoadSceneAsync("Credits");
        }

        private System.Collections.IEnumerator OpenCharacterSelectionAfterClick(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            ExitSave.Clear();
            LevelProgress.ResetForNewGame();
            MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
        }
    }
}
