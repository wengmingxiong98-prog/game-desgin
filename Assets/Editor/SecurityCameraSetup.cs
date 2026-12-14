using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SecurityCameraSetup
{
    private const string ScenePath = "Assets/Scenes/CharacterTest.unity";
    private const string CameraFolder = "Assets/Characters/NPCs/SecurityCamera/";
    private const string PrefabPath = CameraFolder + "Interactable_Camera.prefab";
    private const string ArtworkGuid = "48935e1ebb6573a4493e924a0134bf20";

    [MenuItem("Tools/House Arrest/Install Camera In CharacterTest")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.OpenScene(ScenePath);
        if (scene.GetRootGameObjects().Any(root => root.GetComponentInChildren<SecurityCamera>(true) != null))
        {
            Debug.Log("CharacterTest already contains a security camera.");
            return;
        }

        var selector = scene.GetRootGameObjects()
            .Select(root => root.GetComponentInChildren<CharacterClickSelector>(true))
            .FirstOrDefault(item => item != null);
        if (selector == null)
            throw new System.InvalidOperationException("CharacterTest is missing its character selector.");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            prefab = CreatePrefab();

        var rootObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        rootObject.transform.SetPositionAndRotation(new Vector3(4f, 2f, 0f), Quaternion.Euler(0f, 0f, 22f));
        PrefabUtility.RecordPrefabInstancePropertyModifications(rootObject.transform);

        var demo = Undo.AddComponent<SecurityCameraDemo>(rootObject);
        var settings = new SerializedObject(demo);
        settings.FindProperty("securityCamera").objectReferenceValue = rootObject.GetComponent<SecurityCamera>();
        settings.FindProperty("cameraSprite").objectReferenceValue = rootObject.GetComponentInChildren<SpriteRenderer>();
        var source = new SerializedObject(selector).FindProperty("characters");
        var destination = settings.FindProperty("characters");
        destination.arraySize = source.arraySize;
        for (int i = 0; i < source.arraySize; i++)
            destination.GetArrayElementAtIndex(i).objectReferenceValue = source.GetArrayElementAtIndex(i).objectReferenceValue;
        settings.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.InvalidOperationException("Unity could not save CharacterTest.");
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = rootObject;
        Debug.Log("Security camera installed in CharacterTest.");
    }

    private static GameObject CreatePrefab()
    {
        var art = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(ArtworkGuid));
        if (art == null)
            throw new System.InvalidOperationException("Unity could not find the existing camera sprite.");

        var root = new GameObject("Interactable_Camera");
        try
        {
            var pivot = new GameObject("SweepPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localRotation = Quaternion.Euler(0f, 0f, 180f);

            var visual = new GameObject("CameraVisual").AddComponent<SpriteRenderer>();
            visual.transform.SetParent(pivot, false);
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            visual.transform.localPosition = new Vector3(-0.34f, 0.12f, 0f);
            visual.transform.localScale = Vector3.one * 0.12f;
            visual.sprite = art;
            visual.sortingOrder = 1;

            var settings = new SerializedObject(root.AddComponent<SecurityCamera>());
            settings.FindProperty("sweepPivot").objectReferenceValue = pivot;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
