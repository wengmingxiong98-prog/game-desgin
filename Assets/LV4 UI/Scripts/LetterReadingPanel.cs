using System.Collections;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class LetterReadingPanel : MonoBehaviour
{
    [SerializeField] private Text body;
    [SerializeField] private Button closeButton;
    [SerializeField, TextArea(4, 12)] private string[] letters;

    private readonly bool[] read = new bool[3];
    private float previousTimeScale;
    private bool reading;
    private bool closing;
    private GameObject previousSelection;

    public bool HasRead(int letterNumber) =>
        letterNumber >= 1 && letterNumber <= read.Length && read[letterNumber - 1];

    public void OpenLetter(int letterNumber)
    {
        if (reading || closing || letterNumber < 1 || letterNumber > letters.Length) return;

        body.text = letters[letterNumber - 1];
        read[letterNumber - 1] = true;
        previousTimeScale = Time.timeScale;
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        reading = true;
        Time.timeScale = 0;
        gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
    }

    public void ReopenLetter(int letterNumber)
    {
        if (HasRead(letterNumber)) OpenLetter(letterNumber);
    }

    private void Awake() => closeButton.onClick.AddListener(Close);

    private void Update()
    {
        if (reading && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    public void Close()
    {
        if (!reading || closing) return;
        closing = true;
        closeButton.GetComponent<ConfirmButtonVisual>()?.Commit();
        StartCoroutine(CloseAfterClick(MenuClickAudio.Play()));
    }

    private IEnumerator CloseAfterClick(float duration)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(.12f, duration));
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (!reading) return;
        reading = false;
        closing = false;
        Time.timeScale = previousTimeScale;
        if (previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }
}
