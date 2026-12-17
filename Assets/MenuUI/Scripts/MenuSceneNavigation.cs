using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.MenuUI
{
    public static class MenuSceneNavigation
    {
        private static string pendingDestination;

        public static void OpenCharacterSelection(string destination)
        {
            pendingDestination = destination;
            GameSession.BeginNewGame();
            LoadingScreenController.OpenLoadingScene("CharacterSelection");
        }

        public static string TakeDestination(string fallback)
        {
            string result = string.IsNullOrEmpty(pendingDestination) ? fallback : pendingDestination;
            pendingDestination = null;
            return result;
        }

        public static void OpenMainMenu() => Open("MainMenu");

        public static void OpenSettings() => Open("Settings");

        public static bool CanLoadScene(string sceneName)
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName)) return true;
#if UNITY_EDITOR
            return !string.IsNullOrEmpty(EditorScenePath(sceneName));
#else
            return false;
#endif
        }

        public static AsyncOperation LoadSceneAsync(string sceneName)
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            string path = EditorScenePath(sceneName);
            if (!string.IsNullOrEmpty(path))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    path, new LoadSceneParameters(LoadSceneMode.Single));
            Debug.LogError("Scene is not in Build Settings and could not be found in Assets: " + sceneName);
            return null;
#else
            return null;
#endif
        }

        private static void Open(string sceneName)
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                return;
            }
#if UNITY_EDITOR
            string path = EditorScenePath(sceneName);
            if (!string.IsNullOrEmpty(path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            Debug.LogError("Scene is not available. Add it to Build Settings: " + sceneName);
        }

#if UNITY_EDITOR
        private static string EditorScenePath(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return null;
            string[] candidates =
            {
                "Assets/MenuUI/Scenes/" + sceneName + ".unity",
                "Assets/Scenes/" + sceneName + ".unity"
            };
            for (int i = 0; i < candidates.Length; i++)
                if (System.IO.File.Exists(candidates[i]))
                    return candidates[i];
            return null;
        }
#endif
    }
}
