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

        // Scene to replay when Level 1 or Level 2 runs out of time; null for the normal Level 3 ending.
        private static string nextTimeoutLevel;
        private string timeoutLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetContext() => nextTimeoutLevel = null;

        public static void OpenLevel1Timeout() => OpenTimeout("Level1");

        public static void OpenLevel2Timeout() => OpenTimeout("L2_House");

        private static void OpenTimeout(string level)
        {
            nextTimeoutLevel = level;
            OpenScene(ScenePath);
        }

        private void Awake()
        {
            timeoutLevel = gameObject.scene.path == ScenePath ? nextTimeoutLevel : null;
            nextTimeoutLevel = null;
            if (timeoutLevel == null) return;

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
            if (timeoutLevel != null)
                MenuSceneNavigation.LoadSceneAsync(timeoutLevel);
            else
                MenuSceneNavigation.OpenCharacterSelection("LevelSelection");
        }
    }
}
