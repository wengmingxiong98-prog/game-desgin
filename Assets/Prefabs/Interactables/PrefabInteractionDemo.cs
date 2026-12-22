using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PrefabInteractionDemo : MonoBehaviour
{
    [SerializeField] private PlayerMovement[] characters;
    [SerializeField] private Wardrobe wardrobe;
    [SerializeField] private KitchenToolbox toolbox;
    [SerializeField, Min(0.1f)] private float range = 1.25f;

    private PlayerMovement current;
    private bool nearWardrobe;
    private bool nearToolbox;

    private void Update()
    {
        current = System.Array.Find(characters, player => player != null && player.isActiveAndEnabled);
        if (current == null)
            return;

        Vector2 position = current.transform.position;
        nearWardrobe = current.IsHiding ||
            Vector2.Distance(position, wardrobe.InteractionPosition) <= range;
        nearToolbox = !nearWardrobe && Vector2.Distance(position, toolbox.InteractionPosition) <= range;

        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (nearWardrobe)
        {
            if (keyboard.eKey.wasPressedThisFrame)
                wardrobe.TryInteract(current);
            else if (keyboard.fKey.wasPressedThisFrame && wardrobe.TryToggleDoors())
                current.PlayInteract();
        }
        else if (nearToolbox)
        {
            bool changed = keyboard.fKey.wasPressedThisFrame ? toolbox.TryUnlock()
                : keyboard.eKey.wasPressedThisFrame && toolbox.TryToggle();
            if (changed)
                current.PlayInteract();
        }
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply();
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (current == null || (!nearWardrobe && !nearToolbox))
            return;

        string prompt;
        if (nearWardrobe)
        {
            if (wardrobe.IsBusy)
                return;
            prompt = current.IsHiding ? "E: Exit wardrobe"
                : wardrobe.IsOpen ? "E: Hide   F: Close doors" : "E: Open wardrobe";
        }
        else
        {
            prompt = toolbox.IsLocked ? "F: Unlock (test lockpick)"
                : toolbox.IsOpen ? "E: Close toolbox" : "E: Open toolbox";
        }
        GUI.Box(new Rect(12f, 104f, 255f, 28f), prompt);
    }
}
