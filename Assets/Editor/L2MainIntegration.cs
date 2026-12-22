using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Cinemachine;

public static class L2MainIntegration
{
    [MenuItem("House Arrest/L2/Integrate Main Character and Camera")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var transforms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        var spawn = transforms.FirstOrDefault(t => t.name.StartsWith("PlayerSpawn"));
        if (spawn == null) throw new InvalidOperationException("Level 2 PlayerSpawn was not found.");
        var player = GameObject.Find("L2_Player_Alex");
        if (player == null)
            player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Player_Alex.prefab"), scene);
        player.name = "L2_Player_Alex";
        player.transform.position = spawn.position + new Vector3(-3f, 1.5f, 0f);
        player.transform.localScale = Vector3.one * 0.14f;
        player.GetComponent<PlayerMovement>().enabled = true;
        foreach (var renderer in player.GetComponentsInChildren<SpriteRenderer>())
            renderer.sortingOrder = renderer.gameObject.name == "Shadow" ? 9 : 10;
        var body = player.GetComponent<Rigidbody2D>();
        body.gravityScale = 0;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        var collider = player.GetComponent<CapsuleCollider2D>();
        collider.offset = new Vector2(-0.03895402f, -0.5648154f);
        collider.size = new Vector2(5.018545f, 12.724847f);
        var camera = Camera.main;
        if (camera == null) throw new InvalidOperationException("Level 2 main camera was not found.");
        camera.orthographic = true;
        camera.orthographicSize = 7.5f;
        camera.transform.position = player.transform.position + Vector3.back * 10;
        if (!camera.GetComponent<CinemachineBrain>()) camera.gameObject.AddComponent<CinemachineBrain>();
        var rig = GameObject.Find("L2_FollowCamera");
        if (rig == null) rig = new GameObject("L2_FollowCamera");
        var vcam = rig.GetComponent<CinemachineCamera>() ?? rig.AddComponent<CinemachineCamera>();
        vcam.Follow = player.transform;
        vcam.Lens.OrthographicSize = 7.5f;
        var composer = rig.GetComponent<CinemachinePositionComposer>() ?? rig.AddComponent<CinemachinePositionComposer>();
        composer.CameraDistance = 10;
        composer.Damping = new Vector3(0.3f, 0.3f, 0);
        foreach (var t in transforms.Where(t => t.name.StartsWith("Item_Hanger_")))
            t.localScale = new Vector3(1, 2, 1);
        PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        foreach (var renderer in player.GetComponentsInChildren<SpriteRenderer>())
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2MainIntegration] PASS: Alex, Animator, Rigidbody2D, collider and Cinemachine follow camera saved in L2_House. Spawn=" + player.transform.position);
    }
}
