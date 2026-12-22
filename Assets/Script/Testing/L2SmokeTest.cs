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
        if (phase == "l2hud") GameSession.selectedCharacter = AssetDatabase.LoadAssetAtPath<CharacterData>("Assets/MenuUI/Data/Characters/Leo.asset");
        if (phase == "menu")
        {
            GameSession.selectedCharacter = AssetDatabase.LoadAssetAtPath<CharacterData>("Assets/MenuUI/Data/Characters/Leo.asset");
            hadStars = PlayerPrefs.HasKey(StarsKey); oldStars = PlayerPrefs.GetInt(StarsKey, 0);
            PlayerPrefs.SetInt(StarsKey, Mathf.Max(1, oldStars));
        }
        var go = new GameObject("L2SmokeTest"); DontDestroyOnLoad(go); go.AddComponent<L2SmokeTest>();
        log.AppendLine($"PHASE {phase}, character {(GameSession.selectedCharacter ? GameSession.selectedCharacter.id : "none")}, scene {SceneManager.GetActiveScene().name}");
    }

    void Start() { started = Time.realtimeSinceStartup; nextAt = 4; }
    bool pressed;

    void Update()
    {
        float t = Time.realtimeSinceStartup - started;
        string scene = SceneManager.GetActiveScene().name;
        if (phase == "l2win") { WinTest(t, scene); return; }
        if (phase == "l1hud") { HudL1(t); return; }
        if (phase == "l2hud") { HudL2(t, scene); return; }
        if (phase == "level1")
        {
            if (t > 6) Finish($"Level1 ran 6 s; player {(FindFirstObjectByType<PlayerMovement>() ? "ok" : "MISSING")}");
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
            var move = route ? route.GetComponent<PlayerMovement>() : null;
            Finish($"L2_House loaded via Level Selection; skin {(skin ? skin.AppliedId : "none")}, route {(route != null)}, physics movement {(move && move.UsePhysicsMovement)}");
            return;
        }
        if (t > 40) Finish($"TIMEOUT in scene {scene} (pressed {pressed})");
    }

    int step; int catches; float nextAt;
    static string HudState()
    {
        var b = LevelHUDBridge.Instance; if (b == null || b.Hud == null) return "no HUD";
        var h = b.Hud;
        return $"level '{h.CurrentLevelName}' badge '{h.levelBadge?.text}', objective '{h.objective?.text}', countdown '{h.countdown?.text}', character '{h.DisplayedCharacter?.id}', chances {h.RemainingStrikes}/{h.MaximumStrikes}, '{h.inventoryCount?.text}'";
    }
    void HudL1(float t)
    {
        if (step == 0 && t > 9) { log.AppendLine("  " + HudState()); LevelHUDBridge.Instance.Hud.OnPauseButtonClicked(); step = 1; nextAt = t + 1; }
        else if (step == 1 && t > nextAt)
        {
            var pm = LevelHUDBridge.Instance.Hud.GetComponent<HouseArrest.HUDUI.HUDPauseMenu>();
            log.AppendLine($"  pause open {pm.IsOpen}, timeScale {Time.timeScale}");
            pm.Resume(); step = 2; nextAt = t + 1;
        }
        else if (step == 2 && t > nextAt)
        {
            log.AppendLine($"  after resume: open {LevelHUDBridge.Instance.Hud.GetComponent<HouseArrest.HUDUI.HUDPauseMenu>().IsOpen}, timeScale {Time.timeScale}; {HudState()}");
            Finish("Level 1 HUD checked");
        }
    }
    void HudL2(float t, string scene)
    {
        if (scene == "GameOver") { if (t > nextAt) Finish($"Game Over scene opened after {catches} catches"); return; }
        if (scene != "L2_House" || LevelHUDBridge.Instance == null || !LevelHUDBridge.IsActive) { if (t > 60) Finish("TIMEOUT " + scene); return; }
        if (t < nextAt) return;
        var route = FindFirstObjectByType<L2FrontDoorRoute>();
        log.AppendLine($"  [{catches} catches] {HudState()}");
        route.Caught("Mom"); catches++;
        nextAt = t + 4;
        if (catches > 6) Finish("no Game Over after 6 catches");
    }

    int wstep, oldL2;
    void WinTest(float t, string scene)
    {
        if (wstep == 0 && scene == "L2_House" && t > 3)
        {
            oldL2 = PlayerPrefs.GetInt("HouseArrest.MenuUI.Level.2.Stars", 0); log.AppendLine($"  countdown before escape {LevelHUDBridge.Instance?.Countdown?.Invoke():0.0} s (elapsed {L2HUD.ElapsedSeconds:0.0})");
            var route = FindFirstObjectByType<L2FrontDoorRoute>();
            typeof(L2FrontDoorRoute).GetMethod("Escape", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(route, new object[] { "Escaped through the front door." });
            log.AppendLine($"  escaped: panel shown {L2LevelCompletePanel.Completed}, L2 stars saved {LevelProgress.Stars(2)}, L3 unlocked {LevelProgress.IsUnlocked(3)}");
            wstep = 1; started = Time.realtimeSinceStartup;
        }
        else if (wstep == 1 && t > 2)
        {
            var panel = FindFirstObjectByType<L2LevelCompletePanel>();
            log.AppendLine("  pressing 继续");
            typeof(L2LevelCompletePanel).GetMethod("Go", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(panel, new object[] { (System.Action)(() => LoadingScreenController.OpenLoadingScene("LevelSelection")) });
            wstep = 2; started = Time.realtimeSinceStartup;
        }
        else if (wstep == 2 && scene == "LevelSelection" && t > 2)
        {
            log.AppendLine($"  继续 -> {scene}; interaction unblocked {!SearchUIState.InteractionBlocked}");
            if (oldL2 > 0) PlayerPrefs.SetInt("HouseArrest.MenuUI.Level.2.Stars", oldL2); else PlayerPrefs.DeleteKey("HouseArrest.MenuUI.Level.2.Stars");
            PlayerPrefs.Save();
            Finish($"restored L2 stars to {LevelProgress.Stars(2)}");
        }
        else if (t > 40) Finish($"TIMEOUT at step {wstep} in {scene}");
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
