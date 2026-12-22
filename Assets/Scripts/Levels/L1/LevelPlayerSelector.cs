using System;
using HouseArrest.MenuUI;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Applies the character confirmed on the character-selection screen to the gameplay scene.
/// Alex uses the player already placed in the scene; other characters are spawned from their prefabs.
/// </summary>
public sealed class LevelPlayerSelector : MonoBehaviour
{
    [Serializable]
    public sealed class CharacterPrefab
    {
        public string characterId;
        public GameObject playerPrefab;
    }

    [SerializeField] private Transform defaultPlayer;
    [SerializeField] private CharacterPrefab[] characterPrefabs;
    [SerializeField] private CinemachineCamera followCamera;

    private Transform currentPlayer;
    private GameObject spawnedPlayer;

    public Transform CurrentPlayer => currentPlayer;

    private void Awake()
    {
        string selectedId = GameSession.selectedCharacter != null ? GameSession.selectedCharacter.id : null;
        ApplySelection(selectedId);
    }

    /// <summary>Switches the controlled player for the given character id (null/unknown falls back to Alex).</summary>
    public void ApplySelection(string characterId)
    {
        if (defaultPlayer == null)
        {
            var existing = FindFirstObjectByType<PlayerMovement>();
            if (existing != null)
                defaultPlayer = existing.transform;
        }
        if (defaultPlayer == null)
            return;

        string normalizedId = string.IsNullOrEmpty(characterId)
            ? string.Empty
            : characterId.Trim().ToLowerInvariant();

        GameObject prefab = null;
        if (!string.IsNullOrEmpty(normalizedId) && characterPrefabs != null)
        {
            for (int i = 0; i < characterPrefabs.Length; i++)
            {
                var entry = characterPrefabs[i];
                if (entry == null || entry.playerPrefab == null || string.IsNullOrEmpty(entry.characterId))
                    continue;
                if (entry.characterId.Trim().ToLowerInvariant() == normalizedId)
                {
                    prefab = entry.playerPrefab;
                    break;
                }
            }
        }

        if (prefab == null)
        {
            UseDefaultPlayer();
            return;
        }

        if (spawnedPlayer != null)
        {
            spawnedPlayer.SetActive(false);
            Destroy(spawnedPlayer);
            spawnedPlayer = null;
        }

        if (defaultPlayer.gameObject.activeSelf)
            defaultPlayer.gameObject.SetActive(false);

        var instance = Instantiate(prefab, defaultPlayer.position, defaultPlayer.rotation, defaultPlayer.parent);
        instance.transform.localScale = defaultPlayer.localScale;
        instance.name = prefab.name;
        spawnedPlayer = instance;
        currentPlayer = instance.transform;

        if (followCamera == null)
            followCamera = FindFirstObjectByType<CinemachineCamera>();
        if (followCamera != null)
            followCamera.Follow = currentPlayer;
    }

    private void UseDefaultPlayer()
    {
        if (spawnedPlayer != null)
        {
            spawnedPlayer.SetActive(false);
            Destroy(spawnedPlayer);
            spawnedPlayer = null;
        }

        if (!defaultPlayer.gameObject.activeSelf)
            defaultPlayer.gameObject.SetActive(true);
        currentPlayer = defaultPlayer;

        if (followCamera == null)
            followCamera = FindFirstObjectByType<CinemachineCamera>();
        if (followCamera != null)
            followCamera.Follow = currentPlayer;
    }

    private void OnDestroy()
    {
        if (spawnedPlayer != null)
            Destroy(spawnedPlayer);
    }
}
