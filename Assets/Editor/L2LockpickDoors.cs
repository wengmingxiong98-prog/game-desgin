using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Room doors that the player must open once with a Simple Lockpick (简易开锁器). The lockpick is used up and the door
// is free to open and close afterwards. Player only: NPCs ignore needsLockpick. Front door and backyard door are not included.
[InitializeOnLoad]
public static class L2LockpickDoors
{
    const string Request = "Temp/L2LockpickDoors.request";
    const string LogPath = "Logs/L2LockpickDoors.txt";
    static readonly (string prefix, string newName)[] Doors =
    {
        ("Door_StudyRoom", null),
        ("Door_DadTVRoom", null),
        ("Door_ParentsRoom", "Door_ParentsRoom (主卧 · 需简易开锁器)"),
        ("Door_AliceRoom", "Door_AliceRoom (需简易开锁器)"),
        ("Door_Kitchen", null),
        ("Door_Bathroom1F", "Door_Bathroom1F (需简易开锁器)"),
    };
    static L2LockpickDoors() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }
    [MenuItem("House Arrest/L2/Doors: Need Simple Lockpick")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        var all = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var (prefix, newName) in Doors)
        {
            int n = 0;
            foreach (var d in all)
            {
                if (!d.name.StartsWith(prefix)) continue;
                Undo.RecordObject(d, "Lockpick door"); Undo.RecordObject(d.gameObject, "Lockpick door");
                d.needsLockpick = true; d.isLocked = false; d.requiredItem = ""; d.isOpen = false; d.ApplyDoorState();
                if (newName != null) d.gameObject.name = newName;
                PrefabUtility.RecordPrefabInstancePropertyModifications(d);
                PrefabUtility.RecordPrefabInstancePropertyModifications(d.gameObject);
                log.AppendLine($"{d.name} [{d.transform.root.name}] needsLockpick");
                n++;
            }
            if (n == 0) log.AppendLine("MISSING " + prefix);
        }
        foreach (var d in all)
            if (!d.needsLockpick) log.AppendLine($"unchanged: {d.name} locked={d.isLocked} item={d.requiredItem}");
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
