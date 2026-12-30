using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Temporary look at the Level 1 crafting desk without leaving L4_Main.
public static class L4L1DeskPreview
{
    const string Level1 = "Assets/Scenes/Level1.unity";

    [MenuItem("L4 Tools/Preview Level 1 Crafting Desk", false, 44)]
    static void Open()
    {
        var l4 = SceneManager.GetActiveScene();
        var l1 = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(l4);
        foreach (var root in l4.GetRootGameObjects()) SceneVisibilityManager.instance.Hide(root, true);
        var desk = l1.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "L1_CraftingDesk");
        if (desk)
        {
            Selection.activeGameObject = desk.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view) { view.Frame(new Bounds(desk.position, new Vector3(8, 6, 1)), false); view.Repaint(); }
        }
    }

    [MenuItem("L4 Tools/Close Level 1 Preview", false, 45)]
    static void Close()
    {
        var l1 = SceneManager.GetSceneByPath(Level1);
        if (l1.IsValid() && l1.isLoaded) EditorSceneManager.CloseScene(l1, true);
        var l4 = SceneManager.GetActiveScene();
        foreach (var root in l4.GetRootGameObjects()) SceneVisibilityManager.instance.Show(root, true);
    }
}
