using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Things that sort by their feet (GroundYSort: wardrobe, characters) go on the "Characters" sorting
// layer, above the map's walls and floors (all on Default). Play mode already does this (L2Floors);
// this makes the Scene view show the same thing, so walls stay behind them while editing too.
public static class L2CharacterLayer
{
    [MenuItem("House Arrest/L2/Put Y-Sorted Objects Above Walls")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying) { Debug.LogError("Stop Play mode first."); return; }
        int n = 0;
        foreach (var ysort in Object.FindObjectsByType<GroundYSort>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var group = ysort.GetComponent<SortingGroup>();
            if (group == null || group.sortingLayerName == L2Floors.CharacterLayer) continue;
            Undo.RecordObject(group, "Characters layer");
            group.sortingLayerName = L2Floors.CharacterLayer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            Debug.Log("Characters layer: " + ysort.name);
            n++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{n} y-sorted object(s) moved above the walls.");
    }
}
