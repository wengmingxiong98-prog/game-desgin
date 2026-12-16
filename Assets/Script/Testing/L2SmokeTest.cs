#if UNITY_EDITOR
using System.IO;
using System.Linq;
using HouseArrest.MenuUI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-only smoke test after the main merge.
//  "level1": play Level1 for a few seconds and record errors.
//  "menu":   Level Selection with Leo chosen -> press Start on Level 2 -> L2_House loads with Leo's look.
// Results go to Logs/L2SmokeTest.txt. PlayerPrefs touched for the unlock are restored afterwards.
public sealed class L2SmokeTest : MonoBehaviour
{
    public const string PrefKey = "HouseArrest.L2Smoke";
    const string StarsKey = "HouseArrest.MenuUI.Level.1.Stars";
    static string phase; static int errors; static System.Text.StringBuilder log = new System.Text.StringBuilder();
    static bool hadStars; static int oldStars; float started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        phase = EditorPrefs.GetString(PrefKey, "");
        if (phase == "") return;
        EditorPrefs.DeleteKey(PrefKey);
        errors = 0; log.Clear();
        Application.logMessageReceived += (msg, st, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            { errors++; if (errors <= 15) log.AppendLine($"  {type}: {msg.Split('\n')[0]}"); }
        };
        if (phase == "menu")
        {
            GameSession.selectedCharacter = AssetDatabase.LoadAssetAtPath<CharacterData>("Assets/MenuUI/Data/Characters/Leo.asset");
            hadStars = PlayerPrefs.HasKey(StarsKey); oldStars = PlayerPrefs.GetInt(StarsKey, 0);
            PlayerPrefs.SetInt(StarsKey, Mathf.Max(1, oldStars));
        }
        var go = new GameObject("L2SmokeTest"); DontDestroyOnLoad(go); go.AddComponent<L2SmokeTest>();
        log.AppendLine($"PHASE {phase}, character {(GameSession.selectedCharacter ? GameSession.selectedCharacter.id : "none")}, scene {SceneManager.GetActiveScene().name}");
    }

    void Start() { started = Time.realtimeSinceStartup; }
    bool pressed;

    void Update()
    {
        float t = Time.realtimeSinceStartup - started;
        string scene = SceneManager.GetActiveScene().name;
        if (phase == "level1")
        {
            if (t > 6) Finish($"Level1 ran 6 s; player {(FindFirstObjectByType<AlexMovement>() ? "ok" : "MISSING")}");
            return;
        }
        if (!pressed && scene == "LevelSelection" && t > 2)
        {
            var c = FindFirstObjectByType<LevelSelectionController>();
            log.AppendLine($"  Level 2 unlocked {LevelProgress.IsUnlocked(2)}; pressing Start on Level 2");
            c.SelectLevel(1); c.PressStart(1); pressed = true; started = Time.realtimeSinceStartup;
            return;
        }
        if (pressed && scene == "L2_House" && t > 8)
        {
            var skin = FindFirstObjectByType<L2CharacterSkin>();
            var route = FindFirstObjectByType<L2FrontDoorRoute>();
            var move = route ? route.GetComponent<AlexMovement>() : null;
            Finish($"L2_House loaded via Level Selection; skin {(skin ? skin.AppliedId : "none")}, route {(route != null)}, physics movement {(move && move.UsePhysicsMovement)}");
            return;
        }
        if (t > 40) Finish($"TIMEOUT in scene {scene} (pressed {pressed})");
    }

    void Finish(string line)
    {
        log.AppendLine("  " + line);
        log.AppendLine($"  errors: {errors}");
        if (phase == "menu") { if (hadStars) PlayerPrefs.SetInt(StarsKey, oldStars); else PlayerPrefs.DeleteKey(StarsKey); PlayerPrefs.Save(); }
        File.AppendAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2SmokeTest.txt")), log.ToString());
        enabled = false;
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }
}
#endif
