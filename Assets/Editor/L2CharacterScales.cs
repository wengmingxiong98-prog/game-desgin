using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Level 2 sizes: player 0.18, Mom / Dad / Doge 0.5 (their NPC_* models inside the L2_* prefabs).
[InitializeOnLoad]
public static class L2CharacterScales
{
    const string Request = "Temp/L2CharacterScales.request";
    static L2CharacterScales() { EditorApplication.update += () => {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying) return;
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2CharacterScales.txt", "FAIL " + e); }
    }; }
    [MenuItem("House Arrest/L2/Set Character Sizes (player 0.18, NPC 0.5)")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        var t = GameObject.Find("L2_Player_Alex").transform;
        Undo.RecordObject(t, "Player size"); t.localScale = new Vector3(0.18f, 0.18f, t.localScale.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        L2PlayerPhysics.Ensure(t.gameObject);   // capsule keeps its world size
        log.AppendLine($"player {t.localScale}");
        foreach (var n in new[] { "NPC_Mom", "NPC_Dad", "NPC_Doge" })
            foreach (var m in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x.name == n))
            {
                if (Mathf.Abs(m.localScale.x - .5f) > .001f || Mathf.Abs(m.localScale.y - .5f) > .001f)
                {
                    Undo.RecordObject(m, "NPC size"); m.localScale = new Vector3(.5f, .5f, m.localScale.z);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(m);
                }
                log.AppendLine($"{m.parent?.name}/{n} {m.localScale} world {m.lossyScale}");
            }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L2CharacterScales.txt", log.ToString());
    }
}
