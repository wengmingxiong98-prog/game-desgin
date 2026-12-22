using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class CharacterClickSelector : MonoBehaviour
{
    [SerializeField] private Camera gameCamera;
    [SerializeField] private PlayerMovement[] characters;
    [SerializeField] private PlayerMovement startingCharacter;

    private PlayerMovement selectedCharacter;

    private void Awake()
    {
        foreach (PlayerMovement character in characters)
        {
            if (character != null)
                character.enabled = false;
        }

        if (startingCharacter != null && Array.IndexOf(characters, startingCharacter) >= 0)
            SelectCharacter(startingCharacter);
    }

    private void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || gameCamera == null)
            return;

        Ray ray = gameCamera.ScreenPointToRay(mouse.position.ReadValue());
        var characterPlane = new Plane(Vector3.forward, Vector3.zero);

        if (!characterPlane.Raycast(ray, out float distance))
            return;

        Physics2D.SyncTransforms();
        Vector2 point = ray.GetPoint(distance);

        foreach (Collider2D hit in Physics2D.OverlapPointAll(point))
        {
            var character = hit.GetComponentInParent<PlayerMovement>();
            if (character == null || Array.IndexOf(characters, character) < 0)
                continue;

            SelectCharacter(character);
            return;
        }
    }

    private void SelectCharacter(PlayerMovement character)
    {
        if (character == selectedCharacter || (selectedCharacter != null && selectedCharacter.IsHiding))
            return;

        if (selectedCharacter != null)
        {
            selectedCharacter.enabled = false;

            // 松开旧角色的走路和潜行状态，让它回到待机。
            if (selectedCharacter.TryGetComponent(out Animator animator))
            {
                animator.SetBool("IsMoving", false);
                animator.SetBool("IsSneaking", false);
            }
        }

        selectedCharacter = character;
        selectedCharacter.enabled = true;
    }
}