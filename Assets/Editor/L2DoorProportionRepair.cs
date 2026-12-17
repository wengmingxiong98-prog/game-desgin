using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class L2DoorProportionRepair
{
    [MenuItem("House Arrest/L2/Restore Original Door Width")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        L2DoorPassageSetup.Apply(scene);
        foreach (var door in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)))
        {
            bool initialOpen = door.isOpen;
            bool front = door.name.StartsWith("Door_Front");
            door.isOpen = false; door.ApplyDoorState();
            var renderer = door.GetComponent<SpriteRenderer>();
            var closed = renderer.bounds.size;
            if (Mathf.Abs(closed.x - (front ? 3f : 0.5f)) > 0.01f || Mathf.Abs(closed.y - (front ? 0.5f : 3f)) > 0.01f)
                throw new Exception("Original door width was not restored: " + door.name + " " + closed);
            door.isOpen = true; door.ApplyDoorState();
            var opened = renderer.bounds.size;
            if (Mathf.Max(opened.x, opened.y) > 3.01f)
                throw new Exception("Open door is overstretched: " + door.name + " " + opened);
            Debug.Log("[L2DoorProportions] PASS " + door.name + " closed=" + closed + " opened=" + opened);
            door.isOpen = initialOpen; door.ApplyDoorState();
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.solidCollider);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2DoorProportions] SAVED original width, retained height and room floors.");
    }
}
