using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.U2D.Animation;

// Level 2 keeps one player object (it carries the level's route, inventory and camera links), so the character
// chosen on the selection screen is applied by swapping its look: sprite library, idle sprite, and the visual's
// scale/offset (other characters' art uses a different pixel density). Alex, or no selection, keeps the default.
[DefaultExecutionOrder(-900)]
public sealed class L2CharacterSkin : MonoBehaviour
{
    [Tooltip("Player prefabs named Player_<Id> (Player_Alex, Player_Leo, Player_Mia, Player_Nina).")]
    public GameObject[] characterPrefabs;

    public string AppliedId { get; private set; } = "alex";

    void Awake()
    {
        string id = GameSession.selectedCharacter != null ? GameSession.selectedCharacter.id : null;
        Apply(id);
    }

    public void Apply(string id)
    {
        id = string.IsNullOrWhiteSpace(id) ? "alex" : id.Trim().ToLowerInvariant();
        // All Level 2 characters share the same movement component.
        if (TryGetComponent<PlayerMovement>(out var movement))
            movement.ApplyCharacterSpeed(id == "mia");
        if (id == "alex" || characterPrefabs == null) return;
        GameObject prefab = null;
        foreach (var p in characterPrefabs)
            if (p != null && p.name.ToLowerInvariant() == "player_" + id) { prefab = p; break; }
        if (prefab == null) { Debug.LogWarning("L2CharacterSkin: no prefab for character " + id); return; }

        var lib = GetComponent<SpriteLibrary>(); var srcLib = prefab.GetComponent<SpriteLibrary>();
        if (lib != null && srcLib != null) lib.spriteLibraryAsset = srcLib.spriteLibraryAsset;

        var visual = transform.Find("visual"); var srcVisual = prefab.transform.Find("visual");
        if (visual != null && srcVisual != null)
        {
            float ratio = Mathf.Abs(prefab.transform.localScale.x) / Mathf.Max(1e-4f, Mathf.Abs(transform.localScale.x));
            visual.localScale = Vector3.Scale(srcVisual.localScale, new Vector3(ratio, ratio, 1f));
            visual.localPosition = srcVisual.localPosition * ratio;
            var sr = visual.GetComponent<SpriteRenderer>(); var srcSr = srcVisual.GetComponent<SpriteRenderer>();
            if (sr != null && srcSr != null) sr.sprite = srcSr.sprite;
            var resolver = visual.GetComponent<SpriteResolver>();
            if (resolver != null) resolver.ResolveSpriteToSpriteRenderer();
        }
        AppliedId = id;
    }
}
