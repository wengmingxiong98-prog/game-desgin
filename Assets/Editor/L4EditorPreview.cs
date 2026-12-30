using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// L4DepthSort only sorts in Play mode. This writes the same sorting into the scene for the
// workbench, so the Scene view shows it like the game does. Play mode still recomputes it.
public static class L4EditorPreview
{
    [MenuItem("L4 Tools/Show Workbench In Edit Mode", false, 42)]
    static void ShowWorkbench()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var desk = UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(p => p.name == "Workbench") ?? throw new InvalidOperationException("Workbench not found. Open L4_Main.");
        var group = desk.GetComponent<SortingGroup>() ?? throw new InvalidOperationException("Workbench has no SortingGroup.");

        float y;
        var foot = desk.transform.Find("GroundPoint");
        if (foot) y = foot.position.y;
        else
        {
            var sprites = desk.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.enabled && s.sprite).ToArray();
            y = sprites.Length > 0 ? sprites.Min(s => s.bounds.min.y) : desk.transform.position.y;
        }

        Undo.RecordObject(group, "Show workbench in edit mode");
        group.sortingLayerName = "Characters";
        group.sortingOrder = L4DepthSort.OrderAt(y, false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(group);
        EditorSceneManager.MarkSceneDirty(desk.gameObject.scene);
        Selection.activeGameObject = desk.gameObject;
        Debug.Log("[L4] Workbench now sorted on Characters/" + group.sortingOrder + " in edit mode. Save the scene to keep it.");
    }
}
