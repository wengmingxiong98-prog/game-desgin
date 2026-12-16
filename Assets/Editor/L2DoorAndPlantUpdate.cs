using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

[InitializeOnLoad]
public static class L2DoorAndPlantUpdate
{
    private const string ScenePath = "Assets/Scenes/L2_House.unity";
    private const string Request = "Temp/L2DoorAndPlantUpdate.request";
    private const string LogPath = "Logs/L2DoorAndPlantUpdate.txt";

    static L2DoorAndPlantUpdate() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorSceneManager.GetActiveScene().path != ScenePath) return;

        File.Delete(Request);
        try { Apply(); }
        catch (Exception exception)
        {
            File.WriteAllText(LogPath, exception.ToString());
            Debug.LogException(exception);
        }
    }

    [MenuItem("House Arrest/L2/Update Up-Down Doors and Living Room Plant")]
    public static void Apply()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlaying)
            throw new InvalidOperationException("Open Level 2 in edit mode.");

        var source = AssetDatabase.LoadAssetAtPath<DoorController>("Assets/Prefabs/Door-up_down.prefab");
        if (source == null || source.closedSprite == null || source.openSprite == null)
            throw new InvalidOperationException("The Main up/down door source is incomplete.");

        var livingRoom = scene.GetRootGameObjects().Single(o => o.name == "1F").transform
            .Find("MeetingRoom/Living Room Dressing");
        var plant = livingRoom.Find("BigPlant");
        var plantMap = plant.GetComponentInChildren<Tilemap>(true);
        var plantTile = AssetDatabase.LoadAssetAtPath<Tile>(
            "Assets/Art/L2/UserProvided/LivingRoomReference/Tile_LR_SmallPlant.asset");
        if (plantMap == null || plantTile == null)
            throw new InvalidOperationException("The living room plant is missing.");

        var changed = new System.Collections.Generic.List<string>();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Update Level 2 doors and plant");

        try
        {
            foreach (var door in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DoorController>(true)))
            {
                if (door.solidCollider is not BoxCollider2D solid) continue;
                Vector3 xEdge = solid.transform.TransformVector(Vector3.right * solid.size.x);
                Vector3 yEdge = solid.transform.TransformVector(Vector3.up * solid.size.y);
                float width = Mathf.Abs(xEdge.x) + Mathf.Abs(yEdge.x);
                float depth = Mathf.Abs(xEdge.y) + Mathf.Abs(yEdge.y);
                if (width <= depth) continue;

                var renderer = door.GetComponent<SpriteRenderer>();
                if (renderer == null) continue;
                var state = new SerializedObject(door);
                var closed = state.FindProperty("fittedClosedVisual");
                var open = state.FindProperty("compactOpenVisual");
                var oldOpen = open.objectReferenceValue as SpriteRenderer;
                var centre = solid.transform.TransformPoint(solid.offset);
                const float maxHeight = 2.5f;
                Vector3 sill = centre + Vector3.up * (depth * .5f);

                Undo.RecordObject(door, "Swap to Main door artwork");
                var closedRenderer = FitVisual(door.transform, "Main Up-Down Door Closed", source.closedSprite,
                    renderer, sill, width, maxHeight);
                var openRenderer = FitVisual(door.transform, "Main Up-Down Door Open", source.openSprite,
                    renderer, sill, width, maxHeight);
                if (oldOpen != null && oldOpen != openRenderer)
                {
                    Undo.RecordObject(oldOpen.gameObject, "Retire old open door artwork");
                    oldOpen.gameObject.SetActive(false);
                }
                closed.objectReferenceValue = closedRenderer;
                open.objectReferenceValue = openRenderer;
                state.FindProperty("closedSprite").objectReferenceValue = source.closedSprite;
                state.FindProperty("openSprite").objectReferenceValue = source.openSprite;
                state.ApplyModifiedProperties();
                door.ApplyDoorState();
                PrefabUtility.RecordPrefabInstancePropertyModifications(door);
                changed.Add(door.name);
            }
            if (changed.Count == 0) throw new InvalidOperationException("No horizontal doorway spans found.");

            Undo.RecordObject(plantMap, "Replace living room planter tile");
            plantMap.SetTile(Vector3Int.zero, plantTile);
            var oldFootprint = plant.GetComponentInChildren<BoxCollider2D>(true);
            if (oldFootprint != null)
            {
                Undo.RecordObject(oldFootprint, "Fit the planter footprint");
                oldFootprint.size = new Vector2(.7f, oldFootprint.size.y);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Level 2.");
            Undo.CollapseUndoOperations(group);
            File.WriteAllText(LogPath, $"PASS: {changed.Count} up/down doors: {string.Join(", ", changed)}. Living room planter replaced.");
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            throw;
        }
    }

    private static SpriteRenderer FitVisual(Transform parent, string name, Sprite sprite,
        SpriteRenderer style, Vector3 sill, float width, float height)
    {
        var child = parent.Find(name);
        var visual = child != null ? child.GetComponent<SpriteRenderer>() : null;
        if (visual == null)
        {
            var obj = new GameObject(name, typeof(SpriteRenderer));
            Undo.RegisterCreatedObjectUndo(obj, "Add fitted door artwork");
            obj.transform.SetParent(parent, false);
            visual = obj.GetComponent<SpriteRenderer>();
        }
        Undo.RecordObjects(new UnityEngine.Object[] { visual, visual.transform }, "Fit door artwork to opening");
        visual.sprite = sprite;
        visual.sharedMaterial = style.sharedMaterial;
        visual.sortingLayerID = style.sortingLayerID;
        visual.sortingOrder = style.sortingOrder;
        visual.color = style.color;
        visual.transform.SetPositionAndRotation(sill, Quaternion.identity);
        visual.transform.localScale = Vector3.one;
        Vector3 unitScale = visual.transform.lossyScale;
        Vector3 size = sprite.bounds.size;
        float visualWidth = width;
        float visualHeight = Mathf.Min(height, visualWidth * size.y / size.x);
        visual.transform.localScale = new Vector3(visualWidth / (size.x * Mathf.Abs(unitScale.x)),
            visualHeight / (size.y * Mathf.Abs(unitScale.y)), 1);
        var bounds = visual.bounds;
        visual.transform.position += new Vector3(sill.x - bounds.center.x, sill.y - bounds.min.y, 0);
        return visual;
    }
}
