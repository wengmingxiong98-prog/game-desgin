using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Two L4-only fixes for the open L4_Main. Neither saves the scene.
public static class L4EditModeAndRecipes
{
    // L4DepthSort only runs in Play mode, so in the editor these props keep their prefab sorting
    // (Default layer) and disappear under floors and rugs. This writes the same layer and order
    // the script computes at runtime. Play mode still recomputes them every frame.
    [MenuItem("L4 Tools/Bake Depth Sort For Edit Mode", false, 60)]
    static void BakeDepthSort()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        var sorters = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4DepthSort>(true)).ToArray();
        int changed = 0;
        foreach (var s in sorters)
        {
            var group = s.GetComponent<SortingGroup>();
            if (!group) continue;
            var so = new SerializedObject(s);
            var foot = so.FindProperty("groundPoint")?.objectReferenceValue as Transform ?? s.transform.Find("GroundPoint");
            bool character = so.FindProperty("character")?.boolValue ?? false;
            float y;
            if (foot) y = foot.position.y;
            else
            {
                var sprites = s.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.enabled && r.sprite && r.gameObject.activeInHierarchy).ToArray();
                y = sprites.Length > 0 ? sprites.Min(r => r.bounds.min.y) : s.transform.position.y;
            }
            int order = L4DepthSort.OrderAt(y, character);
            if (group.sortingLayerName == "Characters" && group.sortingOrder == order) continue;
            Undo.RecordObject(group, "Bake L4 depth sort");
            group.sortingLayerName = "Characters";
            group.sortingOrder = order;
            PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            changed++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[L4] Baked edit-mode sorting on {changed} of {sorters.Length} L4DepthSort objects.");
    }

    // L4 only needs hanger -> lockpick. Bedsheet rope has no bedsheet in L4, and the lockpick kit
    // eats the screwdriver the boiler-room tool cabinet needs, which soft-locks route A.
    // This changes the CraftingUI inside L4_Main only; the shared prefab and L1-L3 keep all recipes.
    [MenuItem("L4 Tools/Crafting: Lockpick Recipe Only", false, 61)]
    static void LockpickOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        var ui = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CraftingUI>(true)).FirstOrDefault()
            ?? throw new InvalidOperationException("CraftingUI not found in this scene.");
        var so = new SerializedObject(ui);
        var list = so.FindProperty("recipes");
        if (list.arraySize == 0)
        {
            // Empty means "use the defaults" at runtime, so fill them in first.
            var defaults = CraftingUI.CreateDefaultRecipes();
            Undo.RecordObject(ui, "Fill default recipes");
            typeof(CraftingUI).GetField("recipes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(ui, defaults);
            EditorUtility.SetDirty(ui);
            so.Update();
        }
        int removed = 0;
        for (int i = list.arraySize - 1; i >= 0; i--)
        {
            var result = (SearchItemType)list.GetArrayElementAtIndex(i).FindPropertyRelative("result").intValue;
            if (result != SearchItemType.Lockpick) { list.DeleteArrayElementAtIndex(i); removed++; }
        }
        if (list.arraySize == 0) throw new InvalidOperationException("No lockpick recipe found; nothing changed.");
        so.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[L4] CraftingUI in L4_Main now has {list.arraySize} recipe(s); removed {removed}.");
    }
}
