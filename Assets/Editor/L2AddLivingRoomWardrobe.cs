using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Places one more hide-and-search wardrobe in the 1F living room (under the wall right of the stair exit, left of the grand piano), then runs the shared
// search/crafting setup so it gets SearchContainer + F-hide + pixel prompt like the other wardrobes.
[InitializeOnLoad]
public static class L2AddLivingRoomWardrobe
{
    const string Request = "Temp/L2AddLivingRoomWardrobe.v4.request";
    const string Name = "HidingSpot_Wardrobe_LivingRoom";
    static L2AddLivingRoomWardrobe() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2AddLivingRoomWardrobe.txt", "FAIL " + e); Debug.LogException(e); }
    }

    [MenuItem("House Arrest/L2/Living Room: Add Hiding Wardrobe")]
    public static void Run()
    {
        var floor = GameObject.Find("1F").transform;
        var parent = floor.Find("MeetingRoom");   // active parent (L2_Content/HidingSpots on 1F is switched off); not inside "Living Room Dressing", which the decor tool rebuilds
        // keep a wardrobe that is already there (and wherever it was moved to); only re-place it if missing
        Vector3? kept = null;
        foreach (var t in floor.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == Name) { kept = t.position; Undo.DestroyObjectImmediate(t.gameObject); }
        // the user's sprite-only copy of the wardrobe picture (no Wardrobe logic) is replaced by this real one
        var spriteCopy = floor.Find("Visual (1)");
        if (spriteCopy != null && spriteCopy.GetComponents<Component>().Length == 2 && spriteCopy.GetComponent<SpriteRenderer>() != null)
            Undo.DestroyObjectImmediate(spriteCopy.gameObject);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Interactables/HidingSpot_Wardrobe.prefab");
        var w = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(w, "Living room wardrobe");
        w.name = Name;
        // prefab ground point sits 1.4375 below its root; put the feet on the piano's foot line, left of the piano
        w.transform.position = kept ?? floor.TransformPoint(new Vector3(26.0f, -3.05f + 1.4375f, 0));
        // Y-sorted like the player, on the Characters layer so it draws above floor/wall tiles in the editor too
        foreach (var g in w.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true)) { g.sortingLayerName = L2Floors.CharacterLayer; PrefabUtility.RecordPrefabInstancePropertyModifications(g); }
        L2SharedSystemSetup.Run();   // adds SearchContainer (empty), L2BedroomWardrobeInput, prompt; saves the scene
        File.WriteAllText("Logs/L2AddLivingRoomWardrobe.txt", "PASS " + Name + " at " + floor.InverseTransformPoint(w.transform.position));
    }
}
