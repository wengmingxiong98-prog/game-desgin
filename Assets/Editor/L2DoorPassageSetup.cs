using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class L2DoorPassageSetup
{
    [MenuItem("House Arrest/L2/Connect Door Passages")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        Apply(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }
    public static void Apply(UnityEngine.SceneManagement.Scene scene)
    {
        L2DoorPassages.Apply(scene, AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/L2/Tiles/Tile_border_t.asset"));
        L2BoundaryFrames.Apply(scene);
        foreach (var door in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door);
            foreach (var collider in door.GetComponents<Collider2D>()) PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.GetComponent<SpriteRenderer>());
        }
    }
}
