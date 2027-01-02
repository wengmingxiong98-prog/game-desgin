using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// L4Level owns E/F in L4_Main. Kcin's bush/bin scripts (from level_4-map) read F and stock loot
// on their own, so they stay off here; L4_Base keeps them.
public static class L4DisableKcinInput
{
    [MenuItem("L4 Tools/Disable Kcin Bush & Bin Scripts In L4_Main")]
    static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.EndsWith("L4_Main.unity")) { Debug.LogError("[L4] Open L4_Main first"); return; }
        int hide = 0, loot = 0, prompt = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!mb || !mb.enabled) continue;
                bool off = mb is L4BushHiding || mb is L4BushLoot ||
                           (mb is InteractablePromptEffect && mb.GetComponent<L4Point>());
                if (!off) continue;
                Undo.RecordObject(mb, "Disable Kcin input");
                mb.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                if (mb is L4BushHiding) hide++; else if (mb is L4BushLoot) loot++; else prompt++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[L4] Disabled in L4_Main: L4BushHiding {hide}, L4BushLoot {loot}, duplicate prompts {prompt}. Saved.");
    }
}
