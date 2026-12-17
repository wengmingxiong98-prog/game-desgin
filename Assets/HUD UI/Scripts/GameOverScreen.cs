using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.HUDUI
{
    public sealed class GameOverScreen : MonoBehaviour
    {
        private const string ScenePath = "Assets/HUD UI/Scenes/GameOver.unity";
        private const string PreviewRetryPath = "Assets/HUD UI/Scenes/HUD.unity";
        private static string retryPath;
        private bool navigating;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRetryPath() => retryPath = null;

        public static void OpenFor(Scene level)
        {
            if (retryPath != null || !level.IsValid() || string.IsNullOrEmpty(level.path) ||
                level.path == ScenePath)
                return;

            retryPath = level.path;
            if (LoadPath(ScenePath) == null)
                retryPath = null;
        }

        private void Start()
        {
            var clip = Resources.Load<AudioClip>("HUD/game_over_sfx");
            if (clip == null) return;

            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.ignoreListenerPause = true;
            source.volume = SettingsScreen.SfxVolume;
            source.clip = clip;
            source.Play();
        }

        public void RetryLevel()
        {
            if (navigating) return;
            navigating = LoadPath(retryPath ?? PreviewRetryPath) != null;
            if (navigating) MenuClickAudio.Play();
        }

        public void OpenLevelSelect() => OpenMenu("LevelSelection");
        public void OpenMainMenu() => OpenMenu("MainMenu");

        private void OpenMenu(string sceneName)
        {
            if (navigating || !MenuSceneNavigation.CanLoadScene(sceneName)) return;
            navigating = MenuSceneNavigation.LoadSceneAsync(sceneName) != null;
            if (!navigating) return;
            Time.timeScale = 1;
            MenuClickAudio.Play();
        }

        private void OnDestroy()
        {
            if (navigating) retryPath = null;
        }

        private static AsyncOperation LoadPath(string path)
        {
            var parameters = new LoadSceneParameters(LoadSceneMode.Single);
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            AsyncOperation operation = index >= 0 ? SceneManager.LoadSceneAsync(index, parameters) : null;
#if UNITY_EDITOR
            if (operation == null && System.IO.File.Exists(path))
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, parameters);
#endif
            if (operation != null)
                Time.timeScale = 1;
            else
                Debug.LogError("Scene unavailable: " + path);
            return operation;
        }
    }
}

