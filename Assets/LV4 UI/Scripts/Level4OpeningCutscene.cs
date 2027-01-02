using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HouseArrest.MenuUI
{
    public sealed class Level4OpeningCutscene : MonoBehaviour
    {
        public const string SceneName = "LVL4 Opening Cutscene";
        public const string GameplayScene = "L4_Main";

        [SerializeField] private Button nextButton;
        private bool advancing;

        private void Awake() => nextButton.onClick.AddListener(Advance);

        private void Advance()
        {
            if (advancing) return;
            advancing = true;
            nextButton.GetComponent<ConfirmButtonVisual>().Commit();
            StartCoroutine(ContinueAfterClick(MenuClickAudio.Play()));
        }

        private IEnumerator ContinueAfterClick(float duration)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(.12f, duration));
            string destination = MenuSceneNavigation.CanLoadScene(GameplayScene)
                ? GameplayScene : "LevelSelection";
            MenuSceneNavigation.LoadSceneAsync(destination);
        }
    }
}
