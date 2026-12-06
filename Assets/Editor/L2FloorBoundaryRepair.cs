using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class L2FloorBoundaryRepair
{
    public static void RunAndVerify() { Run(); L2CollisionVerification.Run(); }
    [MenuItem("House Arrest/L2/Fix Wall and Black Area Boundaries")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        L2DoorPassageSetup.Apply(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2FloorBoundary] SAVED upper boundary shifted one tile cell; helper lines hidden; door passages retained.");
    }
}
