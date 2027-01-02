using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    /// <summary>Serialized loading UI; progress reveals one supplied blue segment at a time.</summary>
    public sealed class LoadingScreenController : MonoBehaviour
    {
        [SerializeField] private string nextScene = "SampleScene";
        [SerializeField, Min(.5f)] private float minimumDuration = 1.5f;
        [SerializeField] private RawImage[] blueSegments;
        [SerializeField] private Text status;
        [SerializeField] private bool startWhenSceneOpens;
        private static string pendingDestination;
        private const string LoadingScenePath = "Assets/MenuUI/Scenes/Loading.unity";
        private CanvasGroup menuGroup;
        private bool previousBackgroundMode;
        private bool backgroundModeChanged;
        private AsyncOperation loadingOperation;
        public float SceneProgress => loadingOperation == null ? 0 : loadingOperation.progress;
        public bool IsLoading { get; private set; }
        public int FilledSegments { get; private set; }
        public int SegmentCount => blueSegments.Length;
        public string NextScene => nextScene;

        public void Configure(RawImage[] segments, Text label, bool autoStart)
        {
            blueSegments = segments; status = label; startWhenSceneOpens = autoStart;
            ResetProgress();
        }

        private void Start()
        {
            if (startWhenSceneOpens && !IsLoading)
            {
                if (!string.IsNullOrEmpty(pendingDestination)) nextScene = pendingDestination;
                pendingDestination = null;
                BeginLoading();
            }
        }

        public static void OpenLoadingScene(string destination)
        {
            pendingDestination = destination;
            if (Application.CanStreamedLevelBeLoaded("Loading"))
            {
                SceneManager.LoadScene("Loading", LoadSceneMode.Single);
                return;
            }
#if UNITY_EDITOR
            // Editor preview works without changing shared project Build Settings.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                LoadingScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError("Include Assets/MenuUI/Scenes/Loading.unity in the player's scene list.");
#endif
        }

        public void BeginLoading()
        {
            if (IsLoading) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ResetProgress();
            if (nextScene == Level4OpeningCutscene.GameplayScene)
                nextScene = Level4OpeningCutscene.SceneName;
            if (!MenuSceneNavigation.CanLoadScene(nextScene))
            {
                status.text = "Unable to load. Please return to the menu.";
                Debug.LogError("Loading destination is not available: " + nextScene, this);
                gameObject.SetActive(false);
                return;
            }
            var menu = GetComponentInParent<MainMenuController>();
            if (menu != null)
            {
                menuGroup = menu.GetComponent<CanvasGroup>();
                if (menuGroup == null) menuGroup = menu.gameObject.AddComponent<CanvasGroup>();
                menuGroup.interactable = false;
            }
            previousBackgroundMode = Application.runInBackground;
            Application.runInBackground = true;
            backgroundModeChanged = true;
            IsLoading = true;
            StartCoroutine(LoadNextScene());
        }

        private void ResetProgress()
        {
            FilledSegments = 0;
            foreach (var segment in blueSegments) segment.enabled = false;
            status.text = "LOADING...";
        }

        private IEnumerator LoadNextScene()
        {
            // Load actual scene data behind the screen and hold activation until the bar is full.
            var operation = MenuSceneNavigation.LoadSceneAsync(nextScene);
            loadingOperation = operation;
            operation.allowSceneActivation = false;
            float interval = minimumDuration / blueSegments.Length;
            for (int i = 0; i < blueSegments.Length; i++)
            {
                yield return new WaitForSecondsRealtime(interval);
                float requiredProgress = (i + 1f) / blueSegments.Length;
                while (operation.progress / .9f + .001f < requiredProgress) yield return null;
                blueSegments[i].enabled = true;
                FilledSegments = i + 1;
            }
            // A full bar must be visibly rendered before changing scenes.
            yield return new WaitForSecondsRealtime(.125f);
            operation.allowSceneActivation = true;
        }

        private void OnDisable()
        {
            IsLoading = false;
            if (backgroundModeChanged)
            {
                Application.runInBackground = previousBackgroundMode;
                backgroundModeChanged = false;
            }
            if (menuGroup != null) menuGroup.interactable = true;
        }
    }
}
