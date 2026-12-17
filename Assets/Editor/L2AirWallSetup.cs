using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class L2AirWallSetup
{
    [MenuItem("House Arrest/L2/Apply Floor Boundary Collision")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var tile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/L2/Tiles/Tile_border_t.asset");
        foreach (var ground in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).Where(t => t.name == "Ground").ToArray())
            L2AirWalls.Build(ground.transform.parent, tile);
        var player = GameObject.Find("L2_Player_Alex");
        var capsule = player.GetComponent<CapsuleCollider2D>();
        capsule.offset = new Vector2(-0.03895402f, -0.5648154f);
        capsule.size = new Vector2(5.018545f, 12.724847f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(capsule);
        L2DoorPassageSetup.Apply(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2AirWalls] Saved independent invisible air walls, floor-aligned boundary, full-body character capsule.");
    }
}
