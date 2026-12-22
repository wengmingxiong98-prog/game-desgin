using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    /// <summary>Menu-owned confirmation dialog. Only explicit EXIT terminates the game.
    /// A web page cannot close its own tab, so the Web build shows a goodbye screen instead.</summary>
    public sealed class ExitConfirmation : MonoBehaviour
    {
        private GameObject overlay, question, goodbye;
        private CanvasGroup menuGroup;
        private GameObject returnFocus;
        private Button exitButton, cancelButton, backButton;
        private RawImage exitArt, cancelArt;
        private Texture normal, selected;
        private MainMenuController menu;
        private bool isExiting;
        public bool IsInitialized { get; private set; }
        public bool IsOpen => overlay != null && overlay.activeSelf;
        private static readonly Color Cream = new Color32(255, 232, 185, 255);
        private static readonly Rect NormalUV = new Rect(76f/2172,128f/724,2020f/2172,468f/724);
        private static readonly Rect SelectedUV = new Rect(76f/2172,120f/724,2020f/2172,486f/724);

        public void Initialize(MainMenuController controller, Font font, Texture normalArt, Texture selectedArt, Texture accentArt, GameObject quit)
        {
            IsInitialized = false;
            var previous = controller.transform.Find("Exit Confirmation");
            if (previous != null)
            {
                previous.gameObject.SetActive(false);
                previous.name = "Retired Exit Confirmation";
                Destroy(previous.gameObject);
            }
            menu = controller;
            normal = Resources.Load<Texture2D>("MenuUIExit/normal_button");
            selected = Resources.Load<Texture2D>("MenuUIExit/selected_button");
            returnFocus = quit;
            // Use the actual button hierarchy, not an editable GameObject name.
            var design = quit.transform.parent as RectTransform;
            if (design == null) throw new System.InvalidOperationException("Quit needs a RectTransform parent.");
            menuGroup = design.GetComponent<CanvasGroup>();
            if (menuGroup == null) menuGroup = design.gameObject.AddComponent<CanvasGroup>();
            menuGroup.interactable = true;
            menuGroup.blocksRaycasts = true;

            var dim = new GameObject("Exit Confirmation", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(transform, false);
            overlay = dim;
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0, 0, 0, .72f);
            var panel = Panel("Dialog Layout", dim.transform, design.localScale);
            question = panel.gameObject;
            Label("Title", panel, font, "EXIT GAME", 300, 92, 300, 60, 32, Cream);
            // Reuse the menu's supplied exit icon without introducing a second icon style.
            var source = returnFocus.transform.Find("Icon").GetComponent<RawImage>();
            var icon = Art("Exit Icon", panel, source.texture, 302, 99, 42, 42);
            icon.uvRect = source.uvRect;
            Label("Question", panel, font, "Do you really want to exit?", 150, 206, 536, 48, 24, new Color32(55, 26, 12, 255));
            exitButton = Choice("EXIT", panel, font, 159, 288, true, out exitArt);
            cancelButton = Choice("CANCEL", panel, font, 437, 288, false, out cancelArt);
            exitButton.onClick.AddListener(ConfirmExit);
            cancelButton.onClick.AddListener(() => { MenuClickAudio.Play(); Close(); });
            exitButton.navigation = new Navigation { mode=Navigation.Mode.Explicit, selectOnRight=cancelButton, selectOnLeft=cancelButton };
            cancelButton.navigation = new Navigation { mode=Navigation.Mode.Explicit, selectOnRight=exitButton, selectOnLeft=exitButton };
            BuildGoodbye(dim.transform, design.localScale, font);
            overlay.SetActive(false);
            IsInitialized = true;
        }

        private void BuildGoodbye(Transform parent, Vector3 scale, Font font)
        {
            var ink = new Color32(55, 26, 12, 255);
            var panel = Panel("Goodbye Layout", parent, scale);
            goodbye = panel.gameObject;
            Label("Title", panel, font, "GOODBYE", 268, 92, 300, 60, 32, Cream);
            Label("Thanks", panel, font, "Thanks for playing!", 150, 188, 536, 44, 28, ink);
            Label("Hint", panel, font, "You can close this tab now.", 150, 232, 536, 36, 20, ink);
            var art = Art("BACK TO MENU", panel, selected, 278, 288, 280, 73);
            art.uvRect = SelectedUV; art.raycastTarget = true;
            Label("Label", art.transform, font, "BACK TO MENU", 0, 0, 280, 73, 24, Cream);
            backButton = art.gameObject.AddComponent<Button>();
            backButton.targetGraphic = art; backButton.transition = Selectable.Transition.None;
            backButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backButton.onClick.AddListener(() => { MenuClickAudio.Play(); Close(); });
            goodbye.SetActive(false);
        }

        private void ShowGoodbye()
        {
            isExiting = false;
            question.SetActive(false); goodbye.SetActive(true);
#if !UNITY_EDITOR
            Screen.fullScreen = false;   // makes the browser tab reachable again
#endif
            EventSystem.current.SetSelectedGameObject(backButton.gameObject);
        }

        private void Update()
        {
            if (menu != null && menu.IsLoading) return;
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (goodbye != null && goodbye.activeInHierarchy) { MenuClickAudio.Play(); Close(); }
            else if (IsOpen) ConfirmExit(); else Open();
        }

        public void Open()
        {
            if (overlay == null || IsOpen) return;
            menuGroup.interactable = false; menuGroup.blocksRaycasts = false;
            question.SetActive(true); goodbye.SetActive(false);
            overlay.SetActive(true); overlay.transform.SetAsLastSibling();
            EventSystem.current.SetSelectedGameObject(null);
            exitArt.texture = cancelArt.texture = normal;
            exitArt.uvRect = cancelArt.uvRect = NormalUV;
        }

        public void Close()
        {
            if (isExiting) return;
            overlay.SetActive(false);
            menuGroup.interactable = true; menuGroup.blocksRaycasts = true;
            EventSystem.current.SetSelectedGameObject(returnFocus);
        }

        public void Highlight(bool exit)
        {
            exitArt.texture = exit ? selected : normal; exitArt.uvRect = exit ? SelectedUV : NormalUV;
            cancelArt.texture = exit ? normal : selected; cancelArt.uvRect = exit ? NormalUV : SelectedUV;

        }

        public IEnumerator CapturePreview(string path)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
        }

        private void ConfirmExit()
        {
            if (!IsOpen || isExiting || goodbye.activeSelf) return;
            isExiting = true;
            StartCoroutine(QuitAfterClick(MenuClickAudio.Play()));
        }

        private IEnumerator QuitAfterClick(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
#if UNITY_WEBGL
            ShowGoodbye();   // Application.Quit would only freeze the page
#elif UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private Button Choice(string name, Transform parent, Font font, float x, float y, bool exit, out RawImage art)
        {
            art = Art(name, parent, normal, x, y, 240, 73);
            art.raycastTarget = true; art.uvRect = NormalUV;
            var button = art.gameObject.AddComponent<Button>();
            button.targetGraphic = art; button.transition = Selectable.Transition.None;
            art.gameObject.AddComponent<ExitDialogChoice>().Initialize(this, exit);
            Label("Label", art.transform, font, name, 0, 0, 240, 73, 24, Cream);
            return button;
        }

        /// <summary>Centred cream panel with the title banner, shared by both dialogs.</summary>
        private static RectTransform Panel(string name, Transform parent, Vector3 scale)
        {
            var panel = Rect(name, parent, 0, 0, 836, 470.5f);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.localScale = new Vector3(scale.x * .8f, scale.y * .8f, 1);
            Art("Cream Frame", panel, Resources.Load<Texture2D>("MenuUIExit/popup_panel"), 108, 112, 620, 315);
            var banner = Art("Exit Banner", panel, Resources.Load<Texture2D>("MenuUIExit/banner_frame"), 183, 72, 470, 105);
            banner.uvRect = new Rect(45f/2172, 124f/724, 2080f/2172, 490f/724);
            return panel;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent,false); rect.anchorMin=rect.anchorMax=new Vector2(0,1);
            rect.pivot=new Vector2(0,1); rect.anchoredPosition=new Vector2(x,-y); rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        private static RawImage Art(string name, Transform parent, Texture texture, float x,float y,float w,float h)
        {
            var art=Rect(name,parent,x,y,w,h).gameObject.AddComponent<RawImage>();
            art.texture=texture; art.raycastTarget=false; return art;
        }
        private static void Label(string name,Transform parent,Font font,string value,float x,float y,float w,float h,int size,Color color)
        {
            var text=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();
            text.font=font; text.text=value; text.fontSize=size; text.color=color;
            text.alignment=TextAnchor.MiddleCenter; text.raycastTarget=false;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
        }
    }

    public sealed class ExitDialogChoice : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        private ExitConfirmation dialog; private bool exit;
        public void Initialize(ExitConfirmation owner,bool isExit) {dialog=owner;exit=isExit;}
        public void OnSelect(BaseEventData data) => dialog.Highlight(exit);
        public void OnPointerEnter(PointerEventData data) => EventSystem.current.SetSelectedGameObject(gameObject);
    }

}
