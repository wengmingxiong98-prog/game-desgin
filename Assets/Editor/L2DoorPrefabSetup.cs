using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class L2DoorPrefabSetup
{
    [MenuItem("House Arrest/L2/Replace Doors With Level 1 Prefab")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Door-left_right.prefab");
        if (prefab == null) throw new Exception("Level 1 Door.prefab missing");
        var originals = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name.StartsWith("Door_") && t.parent != null && t.parent.name == "Doors").ToArray();
        if (originals.Length != 6) throw new Exception("Expected exactly 6 original Level 2 doors, found " + originals.Length);
        foreach (var old in originals)
        {
            if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == prefab) continue;
            var oldRenderer = old.GetComponent<SpriteRenderer>();
            var centre = oldRenderer != null ? oldRenderer.bounds.center : old.position;
            float height = oldRenderer != null ? oldRenderer.bounds.size.y : 2;
            var door = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.parent);
            door.name = old.name;
            door.transform.SetSiblingIndex(old.GetSiblingIndex());
            var controller = door.GetComponent<DoorController>();
            controller.isOpen = false;
            controller.requiredItem = door.name.StartsWith("Door_Front") ? "Lockpick Kit" : door.name.StartsWith("Door_Backyard") ? "Yard Key" : "";
            controller.isLocked = controller.requiredItem.Length > 0 || door.name.Contains("未开放");
            controller.ApplyDoorState();
            var renderer = door.GetComponent<SpriteRenderer>();
            float scale = height / controller.closedSprite.bounds.size.y;
            door.transform.localScale = Vector3.one * scale;
            door.transform.position = centre;
            door.transform.position += centre - renderer.bounds.center;
            renderer.sortingOrder = oldRenderer != null ? oldRenderer.sortingOrder : 10;
            while (old.childCount > 0) old.GetChild(0).SetParent(door.transform, true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller.solidCollider);
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            Debug.Log("[L2Doors] Replaced " + door.name + ", locked=" + controller.isLocked + ", item=" + controller.requiredItem);
        }
        L2DoorPassageSetup.Apply(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        var doors = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)).ToArray();
        if (doors.Length != 6 || doors.Any(d => PrefabUtility.GetCorrespondingObjectFromSource(d.gameObject) != prefab || d.closedSprite == null || d.openSprite == null || d.solidCollider == null))
            throw new Exception("Door prefab reference validation failed");
        Debug.Log("[L2Doors] PASS: exactly six Level 1 prefab instances, sprite and collider references intact.");
    }
}
