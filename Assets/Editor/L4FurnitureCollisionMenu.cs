using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

internal static class L4FurnitureCollisionMenu
{
    private const string Toggle = "L4 Tools/Toggle Furniture Collisions &#c";
    private const string Show = "L4 Tools/Show All Furniture Collisions";
    private const string Hide = "L4 Tools/Hide All Furniture Collisions";

    [MenuItem(Toggle, true), MenuItem(Show, true), MenuItem(Hide, true)]
    private static bool CanEdit() =>
        !EditorApplication.isPlayingOrWillChangePlaymode &&
        (SceneManager.GetActiveScene().path == "Assets/Scenes/L4_Base.unity" ||
         SceneManager.GetActiveScene().path == "Assets/Scenes/L4_Main.unity");

    [MenuItem(Toggle, false, 1)]
    private static void ToggleAll() => SetVisible(null);

    [MenuItem(Show, false, 2)]
    private static void ShowAll() => SetVisible(true);

    [MenuItem(Hide, false, 3)]
    private static void HideAll() => SetVisible(false);

    private static void SetVisible(bool? requested)
    {
        if (!CanEdit()) return;
        var renderers = SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<L4FurnitureCollision>(true))
            .Select(marker => marker.GetComponent<TilemapRenderer>()).ToArray();
        bool visible = requested ?? !renderers.All(r => r.enabled);
        Undo.RecordObjects(renderers, "Toggle L4 furniture collisions");
        foreach (var renderer in renderers)
            renderer.enabled = visible;
        SceneView.RepaintAll();
    }
}