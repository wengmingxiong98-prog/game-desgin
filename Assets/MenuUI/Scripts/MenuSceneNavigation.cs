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
            return System.IO.File.Exists("Assets/MenuUI/Scenes/" + sceneName + ".unity");
#else
            return false;
#endif
        }

        public static AsyncOperation LoadSceneAsync(string sceneName)
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/MenuUI/Scenes/" + sceneName + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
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
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/MenuUI/Scenes/" + sceneName + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError("Include " + sceneName + " in this player's build profile scene list.");
#endif
        }
    }
}
