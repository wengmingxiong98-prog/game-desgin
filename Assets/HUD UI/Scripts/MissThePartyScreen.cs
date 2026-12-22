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

        private static bool nextIsLevel2Timeout;
        private bool level2Timeout;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetContext() => nextIsLevel2Timeout = false;

        public static void OpenLevel2Timeout()
        {
            nextIsLevel2Timeout = true;
            OpenScene(ScenePath);
        }

        private void Awake()
        {
            level2Timeout = nextIsLevel2Timeout && gameObject.scene.path == ScenePath;
            nextIsLevel2Timeout = false;
            if (!level2Timeout) return;

            // The shared ending normally assumes the player already escaped.
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var label in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                switch (label.name)
                {
                    case "Ending Message": label.text = "Time ran out before you escaped.\nYou missed the party."; break;
                    case "Play Again Label": label.text = "Replay"; break;
                    case "Main Menu Label": label.text = "Exit"; break;
                }
            }
        }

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
            if (level2Timeout)
                MenuSceneNavigation.LoadSceneAsync("L2_House");
            else
                MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
        }
    }
}
