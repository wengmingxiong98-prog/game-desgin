using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = L2ScholarAndGarden.P;
using M = L2ScholarAndGarden.M;

// Backyard garden (GF/yard) built from Idylwild's Foliage Pack (OpenGameArt, CC0; see IdylwildFoliage/CREDITS.md).
// Trees along the fences, fruit trees and a flower border on the lower lawn. The strip between the back door and
// the yard exit (y -7.6 .. -2.4) is left empty so the escape route and Doge stay clear.
[InitializeOnLoad]
public static class L2IdylwildGarden
{
    const string Request = "Temp/L2IdylwildGarden.v2.request";
    const string LogPath = "Logs/L2IdylwildGarden.txt";
    const string D = "Assets/Art/L2/ThirdParty/OGA/IdylwildFoliage/ID_";
    static P T(string f, string n, float x, float y, float cw = 0, float ch = 0, float ppu = 16f, bool flip = false) => new P(D + f, n, ppu, x, y, cw, ch, M.Stand, flip);
    static readonly P[] Garden =
    {
        // upper lawn (above the back-door path)
        T("Tree_Slim", "Tree_Slim", 60.6f, 4.6f, 0.4f, 0.25f),
        T("Tree_Round", "Tree_Round_NW", 58.6f, 3.4f, 0.6f, 0.3f),
        T("Tree_Tall", "Tree_Tall_NE", 62.7f, 2.6f, 0.6f, 0.3f),
        T("Bush_Orange", "Bush_Orange", 61.2f, 0.0f, 1.6f, 0.4f),
        T("SmallBush_Berry", "SmallBush_Berry", 58.3f, 0.3f),
        T("Flower_Blue", "Flower_Blue_1", 58.4f, -1.8f),
        T("Flower_Yellow", "Flower_Yellow_1", 59.4f, -1.3f),
        T("Flower_Rose", "Flower_Rose_1", 60.3f, -1.7f),
        T("Flower_Lavender", "Flower_Lavender_1", 62.3f, -1.6f),
        T("Flower_Purple", "Flower_Purple_1", 63.2f, -1.2f),
        // lower part of the side lawn (below the path)
        T("Bush_Berry", "Bush_Berry", 58.6f, -10.2f, 1.6f, 0.4f),
        T("Flower_Orange", "Flower_Orange_1", 60.6f, -8.6f),
        T("Flower_Red", "Flower_Red_1", 61.4f, -9.0f),
        T("Tree_Autumn", "Tree_Autumn", 62.8f, -10.6f, 0.6f, 0.3f),
        // bottom lawn
        T("SmallBush_Green", "SmallBush_Green", 47.6f, -12.8f),
        T("FruitTree_Apple", "FruitTree_Apple", 49.0f, -15.0f, 0.6f, 0.3f, 18f),
        T("Basket_Orange", "FruitBasket", 50.9f, -15.4f),
        T("FruitTree_Pear", "FruitTree_Pear", 53.4f, -14.6f, 0.6f, 0.3f, 18f, true),
        T("Stump_Axe", "Stump_Axe", 56.4f, -13.8f, 0.9f, 0.35f),
        T("Tree_Round2", "Tree_Round_S", 60.2f, -13.8f, 0.6f, 0.3f),
        T("Bush_Green2", "Bush_Green_W", 47.9f, -16.6f, 1.6f, 0.4f),
        T("Bush_Green", "Bush_Green_E", 62.6f, -15.6f, 1.6f, 0.4f),
        T("Rocks", "Rocks", 57.4f, -17.4f, 1.6f, 0.4f),
        T("SmallBush_Orange", "SmallBush_Orange", 61.8f, -17.6f),
        T("Flower_BlueSmall", "Flower_Border_1", 49.4f, -17.6f),
        T("Flower_PurpleSmall", "Flower_Border_2", 50.3f, -17.4f),
        T("Flower_Yellow", "Flower_Border_3", 51.2f, -17.7f),
        T("Flower_Red", "Flower_Border_4", 52.2f, -17.5f),
        T("Flower_Lavender", "Flower_Border_5", 53.2f, -17.7f),
        T("Flower_Orange", "Flower_Border_6", 54.2f, -17.5f),
    };
    static L2IdylwildGarden() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }
    [MenuItem("House Arrest/L2/Garden: Furnish (Idylwild foliage)")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        L2ScholarAndGarden.Furnish("GF", "yard", "Garden Dressing", Garden, null, log);
        Physics2D.SyncTransforms();
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(LogPath, log.ToString());
    }
}
