using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.UI;

public sealed class Level4FinalDecision : MonoBehaviour
{
    public const string SceneName = "LVL4 Final Decision";
    private const string HomeScene = "GoHomeEnding";

    [SerializeField] private bool homeEnding;
    [SerializeField] private Font font;
    [SerializeField] private Texture background, panel, plaque, stats, divider;
    [SerializeField] private Texture partyIcon, homeIcon, hourglass, guard, laurel, fullStar, emptyStar;
    [SerializeField] private Texture normalButton, selectedButton;


    [SerializeField] private Button replayButton, menuButton;

    private readonly struct Result
    {
        public readonly double Seconds;
        public readonly int Catches;
        public readonly int Stars;

        public Result(double seconds, int catches, int stars)
        {
            Seconds = System.Math.Max(0, seconds);
            Catches = Mathf.Max(0, catches);
            Stars = Mathf.Clamp(stars, 0, 3);
        }
    }

    private static Result? pendingResult;
    private static bool opening;
    private bool navigating;
    private RectTransform layout;

    // Call from either successful exit with the result captured at the moment of escape.
    public static bool Show(double secondsRemaining, int timesCaught, int stars)
    {
        if (opening || double.IsNaN(secondsRemaining) || double.IsInfinity(secondsRemaining) ||
            !MenuSceneNavigation.CanLoadScene(SceneName)) return false;
        pendingResult = new Result(secondsRemaining, timesCaught, stars);
        opening = MenuSceneNavigation.LoadSceneAsync(SceneName) != null;
        if (!opening) pendingResult = null;
        return opening;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPendingResult()
    {
        opening = false;
        pendingResult = null;
    }

    private void Start()
    {
        var result = pendingResult;
        pendingResult = null;
        opening = false;
        Time.timeScale = 1;

        if (homeEnding)
        {
            replayButton.onClick.AddListener(() =>
            {
                if (navigating) return;
                replayButton.GetComponent<ConfirmButtonVisual>().Commit();
                Replay();
            });
            menuButton.onClick.AddListener(() =>
            {
                if (navigating) return;
                menuButton.GetComponent<ConfirmButtonVisual>().Commit();
                Navigate("MainMenu");
            });
            return;
        }

        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1670, 940);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        layout = Place("Layout", transform, 0, 0, 1670, 940);
        layout.anchorMin = layout.anchorMax = new Vector2(.5f, .5f);
        layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;

        Art("Scene background", background, 0, 0, 1670, 940);
        Art("Results panel", panel, 307, 215, 1056, 574);
        Art("Title plaque", plaque, 458, 145, 754, 190);

        Label("Title", "YOU ESCAPED!", 511, 166, 648, 78, 54, Cream);
        Art("Left laurel", laurel, 557, 226, 61, 76);
        var right = Art("Right laurel", laurel, 1051, 226, 61, 76);
        right.uvRect = new Rect(1, 0, -1, 1);
        for (int i = 0; i < 3; i++)
            Art($"Star {i + 1}", i < (result?.Stars ?? 0) ? fullStar : emptyStar, 696 + i * 103, 242, 71, 68);

        Art("Stats panel", stats, 385, 345, 900, 124);
        Art("Hourglass", hourglass, 434, 354, 34, 47);
        Art("Guard cap", guard, 424, 415, 55, 36);
        Label("Time label", "Time Remaining", 510, 350, 450, 53, 29, Ink, TextAnchor.MiddleLeft);
        Label("Caught label", "Times Caught", 510, 409, 450, 53, 29, Ink, TextAnchor.MiddleLeft);
        int seconds = (int)System.Math.Ceiling(result?.Seconds ?? 0);
        Label("Time value", result.HasValue ? $"{seconds / 60:00}:{seconds % 60:00}" : "â€”", 1050, 350, 197, 53, 30, Ink, TextAnchor.MiddleRight);
        Label("Caught value", result?.Catches.ToString() ?? "â€”", 1050, 409, 197, 53, 30, Ink, TextAnchor.MiddleRight);
        Label("Success message", "Youâ€™ve finally escaped the facility.", 420, 478, 830, 44, 30, Ink);
        Art("Divider", divider, 648, 528, 374, 29);
        Label("Decision prompt", "Where will you go now?", 420, 555, 830, 44, 32, Ink);
        if (!result.HasValue)
        {
            Choice("Main Menu", homeIcon, 620, 615, () => Navigate("MainMenu"));
            return;
        }

        Choice("Go to Party", partyIcon, 388, 615, () => Navigate(result.Value.Seconds > 0 ? "PartyEnding" : "MissTheParty"));
        Choice("Go Home", homeIcon, 852, 615, () => Navigate(HomeScene));
    }

    private static readonly Color Cream = new Color32(255, 234, 191, 255);
    private static readonly Color Ink = new Color32(62, 26, 22, 255);

    private void Choice(string caption, Texture icon, float x, float y, UnityEngine.Events.UnityAction action)
    {
        var image = Art(caption, normalButton, x, y, 430, 127);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(.82f, .92f, 1);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.72f, .83f, 1);
        button.colors = colors;
        var visual = image.gameObject.AddComponent<ConfirmButtonVisual>();
        visual.Configure(normalButton, selectedButton);
        var badge = Art(caption + " icon", icon, 0, 0, 70, 74);
        badge.rectTransform.SetParent(image.transform, false);
        badge.rectTransform.anchoredPosition = new Vector2(54, -25);
        var label = Label(caption + " text", homeEnding ? caption : caption.ToUpperInvariant(), 0, 0, 286, 115, 34, Cream);
        label.rectTransform.SetParent(image.transform, false);
        label.rectTransform.anchoredPosition = new Vector2(126, -5);
        button.onClick.AddListener(() =>
        {
            if (navigating) return;
            visual.Commit();
            action();
        });
    }

    private void Replay()
    {
        navigating = true;
        StartCoroutine(ReplayAfterClick(MenuClickAudio.Play()));
    }

    private IEnumerator ReplayAfterClick(float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(.12f, delay));
        MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
    }

    private void Navigate(string scene)
    {
        navigating = true;
        StartCoroutine(Leave(scene, MenuClickAudio.Play()));
    }

    private IEnumerator Leave(string scene, float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(.12f, delay));
        if (MenuSceneNavigation.LoadSceneAsync(scene) == null) navigating = false;
    }

    private RawImage Art(string name, Texture texture, float x, float y, float width, float height)
    {
        var image = Place(name, layout, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = texture;
        return image;
    }

    private Text Label(string name, string value, float x, float y, float width, float height, int size,
        Color color, TextAnchor alignment = TextAnchor.MiddleCenter, bool wrap = false)
    {
        var label = Place(name, layout, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Place(string name, Transform parent, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
