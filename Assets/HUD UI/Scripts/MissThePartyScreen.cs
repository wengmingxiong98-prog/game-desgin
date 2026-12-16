using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.HUDUI
{
    public sealed class MissThePartyScreen : MonoBehaviour
    {
        private const string ScenePath = "Assets/HUD UI/Scenes/MissTheParty.unity";
        private bool navigating;

        public static void Open() => OpenScene(ScenePath);

        public static void OpenPartyEnding() => OpenScene("Assets/HUD UI/Scenes/PartyEnding.unity");

        public static void OpenGoodStudentEnding() => OpenScene("Assets/HUD UI/Scenes/GoodStudentEnding.unity");

        private static void OpenScene(string path)
        {
            var parameters = new LoadSceneParameters(LoadSceneMode.Single);
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            if (index >= 0)
            {
                Time.timeScale = 1;
                SceneManager.LoadSceneAsync(index, parameters);
                return;
            }
#if UNITY_EDITOR
            Time.timeScale = 1;
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, parameters);
#else
            Debug.LogError("Include " + path + " in the build profile.");
#endif
        }

        public void MainMenu()
        {
            if (navigating || !MenuSceneNavigation.CanLoadScene("MainMenu")) return;
            navigating = true;
            StartCoroutine(ReturnToMenu(MenuClickAudio.Play()));
        }

        private IEnumerator ReturnToMenu(float clickDuration)
        {
            if (clickDuration > 0) yield return new WaitForSecondsRealtime(clickDuration);
            MenuSceneNavigation.OpenMainMenu();
        }

        public void PlayAgain()
        {
            if (navigating) return;
            navigating = true;
            StartCoroutine(StartNewGame(MenuClickAudio.Play()));
        }

        private IEnumerator StartNewGame(float clickDuration)
        {
            if (clickDuration > 0) yield return new WaitForSecondsRealtime(clickDuration);
            MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
        }
    }
}
