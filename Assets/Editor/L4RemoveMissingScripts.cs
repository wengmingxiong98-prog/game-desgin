using UnityEditor;
using UnityEngine;

// L4CabinetInteraction.cs was deleted (L4Level owns E in Level 4). Its component is now a
// "missing script" on the three prefabs that carried it; this strips those empty slots.
public static class L4RemoveMissingScripts
{
    static readonly string[] Prefabs =
    {
        "Assets/Prefabs/L4/Props/L4_Wardrobe.prefab",
        "Assets/Prefabs/L4/Props/L4_ToolCabinet.prefab",
        "Assets/Prefabs/L4/Props/L4_ToolDrawer.prefab",
    };

    [MenuItem("L4 Tools/Remove Deleted Cabinet Script From Prefabs", false, 64)]
    static void Run()
    {
        foreach (var path in Prefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            int removed = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[L4] {path}: removed {removed} missing script component(s).");
        }
        AssetDatabase.SaveAssets();
    }
}
