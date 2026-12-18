using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Level 2: F hides in / leaves ANY wardrobe on the player's floor, including copies that don't carry their own
// L2BedroomWardrobeInput (those wardrobes keep using their own component, so one F press is never handled twice).
public sealed class L2WardrobeHideAnywhere : MonoBehaviour
{
    const float Range = 2.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded += (s, m) => Attach(s);
        Attach(SceneManager.GetActiveScene());
    }

    static void Attach(Scene s)
    {
        if (s.name != "L2_House" || FindFirstObjectByType<L2WardrobeHideAnywhere>() != null) return;
        new GameObject("L2 Wardrobe Hide (any wardrobe)").AddComponent<L2WardrobeHideAnywhere>();
    }

    void Update()
    {
        if (L2WardrobeLootUI.IsOpen || SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked ||
            Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame) return;
        var player = FindFirstObjectByType<AlexMovement>();
        if (player == null) return;
        Wardrobe best = null; float bestDist = Range;
        foreach (var w in FindObjectsByType<Wardrobe>(FindObjectsSortMode.None))
        {
            if (!w.isActiveAndEnabled || w.GetComponent<L2BedroomWardrobeInput>() != null) continue;
            if (w.IsOccupied) { best = w; break; }                       // F again = come out
            if (player.IsHiding || !L2Floors.CountsOn(w, L2Floors.Current)) continue;
            float d = Vector2.Distance(player.transform.position, w.InteractionPosition);
            if (d < bestDist) { bestDist = d; best = w; }
        }
        if (best != null) best.TryInteract(player);
    }
}
