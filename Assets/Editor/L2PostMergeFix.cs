using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// After merging main into feature/level2: keep Level 2 working with main's shared prefabs.
//  * Player: physics movement (L2PlayerPhysics + Rigidbody2D + foot capsule),
//    and only one PlayerBackpack (main's prefab now brings its own; the scene's configured one stays).
//  * Wardrobes: main's prefab adds Level 1's searchable-cabinet script and a second prompt; Level 2 uses the
//    shared search container instead, so those two are removed on the Level 2 copies only.
[InitializeOnLoad]
public static class L2PostMergeFix
{
    const string Request = "Temp/L2PostMergeFix.request";
    const string LogPath = "Logs/L2PostMergeFix.txt";
    static L2PostMergeFix() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }
    [MenuItem("House Arrest/L2/Post-Merge Fix (player, wardrobes)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "L2_House") scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var log = new System.Text.StringBuilder("PASS\n");

        var player = GameObject.Find("L2_Player_Alex");
        var t = player.transform;
        var packs = player.GetComponents<PlayerBackpack>();
        if (packs.Length > 1)
        {
            var fromPrefab = packs.FirstOrDefault(p => !PrefabUtility.IsAddedComponentOverride(p));
            if (fromPrefab != null) { Undo.DestroyObjectImmediate(fromPrefab); log.AppendLine("removed duplicate PlayerBackpack from prefab"); }
        }
        if (player.GetComponent<L2PlayerPhysics>() == null) Undo.AddComponent<L2PlayerPhysics>(player);
        L2PlayerPhysics.Ensure(player);
        var skin = player.GetComponent<L2CharacterSkin>(); if (skin == null) skin = Undo.AddComponent<L2CharacterSkin>(player);
        skin.characterPrefabs = new[] { "Alex", "Leo", "Mia", "Nina" }
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Player_" + n + ".prefab")).Where(g => g != null).ToArray();
        EditorUtility.SetDirty(skin);
        log.AppendLine("character skins: " + string.Join(", ", skin.characterPrefabs.Select(g => g.name)));
        EditorUtility.SetDirty(player);
        log.AppendLine($"player scale {t.localScale}, backpacks {player.GetComponents<PlayerBackpack>().Length}, rb {player.GetComponent<Rigidbody2D>() != null}, solid {player.GetComponents<Collider2D>().Count(c => !c.isTrigger)}");

        foreach (var w in Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var go = w.gameObject; int removed = 0;
            foreach (var mb in go.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetType().Name == "L1SearchableCabinet") { Undo.DestroyObjectImmediate(mb); removed++; }
            var prompts = go.GetComponents<InteractablePromptEffect>();
            if (prompts.Length > 1)
                foreach (var p in prompts.Where(p => !PrefabUtility.IsAddedComponentOverride(p)).ToList()) { Undo.DestroyObjectImmediate(p); removed++; }
            log.AppendLine($"wardrobe {go.name}: removed {removed}; containers {go.GetComponents<SearchContainer>().Length}, prompts {go.GetComponents<InteractablePromptEffect>().Length}");
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
