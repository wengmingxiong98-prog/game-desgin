using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the Level 2 completion panel (same art as Level 1's) to L2_House's "Level HUD" object.
[InitializeOnLoad]
public static class L2CompletePanelSetup
{
    const string Request = "Temp/L2CompletePanel.request";
    static L2CompletePanelSetup() { EditorApplication.update += () => {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2CompletePanel.txt", "FAIL " + e); }
    }; }

    [MenuItem("House Arrest/L2/Add Level Complete Panel")]
    public static void Run()
    {
        EditorSceneManager.SaveOpenScenes();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var host = GameObject.Find("Level HUD");
        if (host == null) { File.WriteAllText("Logs/L2CompletePanel.txt", "FAIL no Level HUD object"); return; }
        var panel = host.GetComponent<L2LevelCompletePanel>() ?? host.AddComponent<L2LevelCompletePanel>();
        var so = new SerializedObject(panel);
        void Set(string field, string path) => so.FindProperty(field).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Set("panelTexture", "Assets/MenuUI/Resources/MenuUIExit/popup_panel.png");
        Set("normalButtonTexture", "Assets/MenuUI/Resources/MenuUIExit/normal_button.png");
        Set("selectedButtonTexture", "Assets/MenuUI/Resources/MenuUIExit/selected_button.png");
        Set("filledStarTexture", "Assets/MenuUI/Art/CharacterSelection/13_Filled_Star.png");
        Set("emptyStarTexture", "Assets/MenuUI/Art/CharacterSelection/14_Empty_Star.png");
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L2CompletePanel.txt", "PASS panel on " + host.name + ", textures " +
            (so.FindProperty("panelTexture").objectReferenceValue && so.FindProperty("filledStarTexture").objectReferenceValue ? "ok" : "MISSING"));
    }
}
