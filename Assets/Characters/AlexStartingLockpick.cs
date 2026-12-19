using System.Collections;
using UnityEngine;

/// <summary>
/// Gives Alex one starting item (default: Basic Lockpick) when a level starts.
/// Only runs for Alex (selected character "alex" or direct-play default), and does not re-grant
/// after a heart-loss respawn: L3 respawns in place, while L2 reloads the scene after a catch,
/// which is suppressed for that reload only. A fresh level start (replay / Game Over retry) grants again.
/// Attached to Assets/Characters/Player_Alex.prefab.
/// </summary>
public sealed class AlexStartingLockpick : MonoBehaviour
{
    [SerializeField] private SearchItemType startingItem = SearchItemType.Lockpick;

    private static bool suppressNextGrant;
    private static string suppressedScenePath = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        suppressNextGrant = false;
        suppressedScenePath = "";
    }

    private void OnEnable()
    {
        L2FrontDoorRoute.PlayerWasCaught += HandleL2PlayerCaught;
    }

    private void OnDisable()
    {
        L2FrontDoorRoute.PlayerWasCaught -= HandleL2PlayerCaught;
    }

    private void Awake()
    {
        if (!string.Equals(CharacterRules.SelectedCharacterId, "alex", System.StringComparison.OrdinalIgnoreCase))
            return;

        string scenePath = gameObject.scene.path;
        if (suppressNextGrant && suppressedScenePath == scenePath)
        {
            suppressNextGrant = false;
            suppressedScenePath = "";
            return;
        }

        var backpack = GetComponent<PlayerBackpack>();
        if (backpack == null) backpack = GetComponentInChildren<PlayerBackpack>(true);
        if (backpack == null || startingItem == SearchItemType.None) return;
        if (backpack.CountOf(startingItem) == 0)
            backpack.TryAddItem(startingItem);
    }

    private void HandleL2PlayerCaught()
    {
        StartCoroutine(MarkRespawnReloadIfNeeded());
    }

    private IEnumerator MarkRespawnReloadIfNeeded()
    {
        yield return null;
        var bridge = LevelHUDBridge.Instance;
        // Last chance goes to Game Over (retry is a fresh level start), so only suppress a heart-loss reload.
        if (bridge != null && bridge.IsGameOver) yield break;
        suppressNextGrant = true;
        suppressedScenePath = gameObject.scene.path;
    }
}
