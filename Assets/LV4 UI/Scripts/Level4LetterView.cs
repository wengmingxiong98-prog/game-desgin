using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class Level4LetterView : MonoBehaviour
{
    [SerializeField] private Button closeButton;
    [SerializeField] private Camera previewCamera;
    [SerializeField] private EventSystem previewEventSystem;
    private bool closing;

    private void Awake()
    {
        if (SceneManager.sceneCount > 1)
            previewCamera.gameObject.SetActive(false);

        foreach (var eventSystem in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
        {
            if (eventSystem == previewEventSystem || !eventSystem.isActiveAndEnabled) continue;
            previewEventSystem.gameObject.SetActive(false);
            EventSystem.current = eventSystem;
            break;
        }
        closeButton.onClick.AddListener(Close);
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    private void Close()
    {
        if (closing) return;
        closing = true;
        closeButton.GetComponent<ConfirmButtonVisual>().Commit();
        StartCoroutine(CloseAfterClick(MenuClickAudio.Play()));
    }

    private IEnumerator CloseAfterClick(float duration)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(.12f, duration));
        if (SceneManager.sceneCount > 1)
            SceneManager.UnloadSceneAsync(gameObject.scene);
        else
            MenuSceneNavigation.LoadSceneAsync("LevelSelection");
    }
}
