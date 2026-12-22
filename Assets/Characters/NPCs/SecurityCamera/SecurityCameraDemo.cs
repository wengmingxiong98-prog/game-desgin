using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SecurityCameraDemo : MonoBehaviour
{
    [SerializeField] private SecurityCamera securityCamera;
    [SerializeField] private PlayerMovement[] characters;
    [SerializeField] private SpriteRenderer cameraSprite;
    [SerializeField] private float interactionRange = 1.5f;

    private PlayerMovement activeCharacter;
    private bool hasSock = true;

    private void Update()
    {
        if (securityCamera == null)
            return;

        PlayerMovement selected = System.Array.Find(characters, character => character != null && character.isActiveAndEnabled);
        if (selected != activeCharacter)
        {
            activeCharacter = selected;
            securityCamera.SetTarget(selected == null ? null : selected.transform);
        }

        if (Keyboard.current?.eKey.wasPressedThisFrame == true && hasSock && IsInRange() && securityCamera.TryBlind())
        {
            hasSock = false;
            activeCharacter.PlayInteract();
        }

        if (cameraSprite != null)
            cameraSprite.color = securityCamera.IsBlinded ? Color.gray : Color.white;
    }

    private bool IsInRange()
    {
        return activeCharacter != null && !activeCharacter.IsHiding &&
            Vector2.Distance(activeCharacter.transform.position, securityCamera.transform.position) <= interactionRange;
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply();
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (securityCamera == null)
            return;

        string state = securityCamera.IsBlinded
            ? $"Blinded ({Mathf.CeilToInt(securityCamera.BlindSecondsRemaining)} s)"
            : securityCamera.CanSeeTarget ? "Player detected" : "Scanning";
        GUILayout.BeginArea(new Rect(12f, 12f, 255f, 85f), GUI.skin.box);
        GUILayout.Label($"Security camera: {state}");
        GUILayout.Label(hasSock ? "Test inventory: 1 sock" : "Test inventory: 0 socks");
        if (hasSock && IsInRange())
            GUILayout.Label("E: Cover the camera with the sock");
        GUILayout.EndArea();
    }
}
