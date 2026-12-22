using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The screwdriver on the study desk opens the shared search panel ("Desk"), like the wardrobe and the bed,
// instead of being picked up straight away. Its picture disappears once the screwdriver is taken out.
[InitializeOnLoad]
public static class L2ScrewdriverDeskSearch
{
    const string Request = "Temp/L2ScrewdriverDeskSearch.request";
    const string LogPath = "Logs/L2ScrewdriverDeskSearch.txt";
    static L2ScrewdriverDeskSearch() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }
    [MenuItem("House Arrest/L2/Study Desk: Search Panel For Screwdriver")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        foreach (var p in Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.Kind != L2RoutePoint.Action.Screwdriver) continue;
            var c = p.GetComponent<SearchContainer>() ?? Undo.AddComponent<SearchContainer>(p.gameObject);
            var so = new SerializedObject(c);
            so.FindProperty("containerName").stringValue = "Desk";
            so.FindProperty("initializeWithHangers").boolValue = false;
            var slots = so.FindProperty("slots");
            for (int i = 0; i < slots.arraySize; i++) slots.GetArrayElementAtIndex(i).enumValueIndex = i == 0 ? (int)SearchItemType.Screwdriver : 0;
            so.ApplyModifiedProperties();
            var v = p.GetComponent<L2ContainerPickupVisual>() ?? Undo.AddComponent<L2ContainerPickupVisual>(p.gameObject);
            v.item = SearchItemType.Screwdriver;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(v);
            log.AppendLine($"{p.name} at {p.transform.position}: search container 书桌 with Screwdriver");
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
