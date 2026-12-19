using System.Collections.Generic;
using HouseArrest.HUDUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Global runtime flags for the F1 Play-mode test panel. All flags default to false.
/// </summary>
public static class GameTestMode
{
    public static bool PanelVisible;
    public static bool NpcAggroDisabled;
    public static bool AllDoorsOpen;
    public static bool AllConditionsTrue;
    public static bool ShowInteractionPoints;

    public static void ResetCheats(bool closePanel = false)
    {
        NpcAggroDisabled = false;
        AllDoorsOpen = false;
        AllConditionsTrue = false;
        ShowInteractionPoints = false;
        InteractablePromptEffect.ForceShowAllForTesting = false;
        if (closePanel) PanelVisible = false;
    }
}

/// <summary>
/// Play-mode test/debug mode toggled with F1. Provides convenience switches for manual testing:
/// NPC aggro off, all doors open, all interaction conditions true, show all interaction points,
/// and HUD layout tuning mode.
/// </summary>
public sealed class GameTestModeController : MonoBehaviour
{
    private sealed class DoorSnapshot
    {
        public bool isLocked;
        public bool needsLockpick;
        public bool isOpen;
        public string requiredItem;
    }

    private sealed class RouteSnapshot
    {
        public bool front;
        public bool back;
    }

    private readonly Dictionary<DoorController, DoorSnapshot> doorSnaps = new Dictionary<DoorController, DoorSnapshot>();
    private readonly Dictionary<L1LockedDoor, bool> l1DoorSnaps = new Dictionary<L1LockedDoor, bool>();
    private readonly Dictionary<L2FrontDoorRoute, RouteSnapshot> routeSnaps = new Dictionary<L2FrontDoorRoute, RouteSnapshot>();
    private bool doorsApplied;
    private HUDLayoutTuner hudTuner;

    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle buttonStyle;
    private GUIStyle noteStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<GameTestModeController>() != null) return;
        var go = new GameObject("Game Test Mode (F1)");
        DontDestroyOnLoad(go);
        go.AddComponent<GameTestModeController>();
    }

    private void Awake()
    {
        GameTestMode.ResetCheats(true);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Old scene objects are gone; drop snapshots and start the new scene with cheats off.
        doorSnaps.Clear();
        l1DoorSnaps.Clear();
        routeSnaps.Clear();
        doorsApplied = false;
        hudTuner = null;
        GameTestMode.ResetCheats(false);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
            GameTestMode.PanelVisible = !GameTestMode.PanelVisible;

        InteractablePromptEffect.ForceShowAllForTesting = GameTestMode.ShowInteractionPoints;

        if (GameTestMode.AllDoorsOpen)
        {
            if (!doorsApplied) CaptureAndOpenAllDoors();
            EnforceAllDoorsOpen();
        }
        else if (doorsApplied)
        {
            RestoreAllDoors();
        }
    }

    // ---------- All doors open ----------

    private void CaptureAndOpenAllDoors()
    {
        doorSnaps.Clear();
        foreach (var door in UnityEngine.Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (door == null || door.UnavailableInLevel2) continue;
            doorSnaps[door] = new DoorSnapshot
            {
                isLocked = door.isLocked,
                needsLockpick = door.needsLockpick,
                isOpen = door.isOpen,
                requiredItem = door.requiredItem
            };
            door.isLocked = false;
            door.needsLockpick = false;
            door.requiredItem = string.Empty;
            door.isOpen = true;
            door.ApplyDoorState();
        }

        l1DoorSnaps.Clear();
        foreach (var door in UnityEngine.Object.FindObjectsByType<L1LockedDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (door == null) continue;
            l1DoorSnaps[door] = door.IsOpen;
            door.SetOpenForTest(true);
        }

        routeSnaps.Clear();
        foreach (var route in UnityEngine.Object.FindObjectsByType<L2FrontDoorRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (route == null) continue;
            routeSnaps[route] = new RouteSnapshot
            {
                front = route.FrontDoorUnlocked,
                back = route.BackDoorUnlocked
            };
            route.SetRouteDoorsForTest(true, true);
        }

        doorsApplied = true;
    }

    private void EnforceAllDoorsOpen()
    {
        foreach (var kv in doorSnaps)
        {
            var door = kv.Key;
            if (door == null) continue;
            if (!door.isOpen || door.isLocked || door.needsLockpick || !string.IsNullOrEmpty(door.requiredItem))
            {
                door.isLocked = false;
                door.needsLockpick = false;
                door.requiredItem = string.Empty;
                door.isOpen = true;
                door.ApplyDoorState();
            }
        }
        foreach (var kv in l1DoorSnaps)
        {
            var door = kv.Key;
            if (door != null && !door.IsOpen) door.SetOpenForTest(true);
        }
        foreach (var kv in routeSnaps)
        {
            var route = kv.Key;
            if (route != null && (!route.FrontDoorUnlocked || !route.BackDoorUnlocked))
                route.SetRouteDoorsForTest(true, true);
        }
    }

    private void RestoreAllDoors()
    {
        foreach (var kv in doorSnaps)
        {
            var door = kv.Key;
            if (door == null) continue;
            var s = kv.Value;
            door.isLocked = s.isLocked;
            door.needsLockpick = s.needsLockpick;
            door.requiredItem = s.requiredItem;
            door.isOpen = s.isOpen;
            door.ApplyDoorState();
        }
        foreach (var kv in l1DoorSnaps)
        {
            var door = kv.Key;
            if (door != null) door.SetOpenForTest(kv.Value);
        }
        foreach (var kv in routeSnaps)
        {
            var route = kv.Key;
            if (route != null) route.SetRouteDoorsForTest(kv.Value.front, kv.Value.back);
        }
        doorSnaps.Clear();
        l1DoorSnaps.Clear();
        routeSnaps.Clear();
        doorsApplied = false;
    }

    // ---------- HUD layout tuning mode ----------

    private HUDLayoutTuner FindHudTuner()
    {
        if (hudTuner == null)
            hudTuner = UnityEngine.Object.FindFirstObjectByType<HUDLayoutTuner>();
        return hudTuner;
    }

    private void ToggleHudTuner()
    {
        var tuner = FindHudTuner();
        if (tuner == null) return;
        tuner.SetTuning(!tuner.IsTuning);
    }

    private void CloseAllCheats()
    {
        GameTestMode.ResetCheats(false);
        if (doorsApplied) RestoreAllDoors();
        var tuner = FindHudTuner();
        if (tuner != null && tuner.IsTuning) tuner.SetTuning(false);
    }

    // ---------- Overlay ----------

    private void OnGUI()
    {
        if (!GameTestMode.PanelVisible) return;
        GUI.depth = -300;
        GameUIFont.Apply();

        float s = Mathf.Clamp(Screen.height / 720f, 0.8f, 2.2f);
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color32(255, 232, 185, 255) } };
            bodyStyle = new GUIStyle(GUI.skin.label) { normal = { textColor = new Color32(235, 225, 205, 255) } };
            noteStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color32(200, 190, 170, 255) } };
            buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
        }
        titleStyle.fontSize = Mathf.RoundToInt(17f * s);
        bodyStyle.fontSize = Mathf.RoundToInt(12f * s);
        noteStyle.fontSize = Mathf.RoundToInt(11f * s);
        buttonStyle.fontSize = Mathf.RoundToInt(14f * s);

        float w = 390f * s;
        GUILayout.BeginArea(new Rect(12f * s, 12f * s, w, 420f * s), GUI.skin.box);
        GUILayout.Label("测试模式 TEST MODE   [F1 开关]", titleStyle);
        EditorLabel("场景：" + SceneManager.GetActiveScene().name + "    玩家：" + PlayerInfo(), bodyStyle);
        GUILayout.Space(4f * s);

        if (ToggleButton(GameTestMode.NpcAggroDisabled, "关闭 NPC 索敌（不追不抓，仍巡逻）", s))
            GameTestMode.NpcAggroDisabled = !GameTestMode.NpcAggroDisabled;

        if (ToggleButton(GameTestMode.AllDoorsOpen, "开启所有门（解锁 + 打开，关闭恢复）", s))
            GameTestMode.AllDoorsOpen = !GameTestMode.AllDoorsOpen;

        if (ToggleButton(GameTestMode.AllConditionsTrue, "所有判断为 true（绕过锁/道具/材料/学习条件）", s))
            GameTestMode.AllConditionsTrue = !GameTestMode.AllConditionsTrue;

        if (ToggleButton(GameTestMode.ShowInteractionPoints, "交互点显示模式（显示全部交互提示）", s))
            GameTestMode.ShowInteractionPoints = !GameTestMode.ShowInteractionPoints;

        var tuner = FindHudTuner();
        bool tuning = tuner != null && tuner.IsTuning;
        if (ToggleButton(tuning, "UI 调整模式（HUD 调参，F2 也可退出）", s))
            ToggleHudTuner();

        GUILayout.Space(4f * s);
        if (GUILayout.Button("关闭全部测试选项并恢复门状态", buttonStyle, GUILayout.Height(28f * s)))
            CloseAllCheats();

        GUILayout.Space(3f * s);
        EditorLabel("F1 隐藏/显示面板。选项只在本次 Play 生效；切换场景自动关闭。", noteStyle);
        GUILayout.EndArea();
    }

    private static void EditorLabel(string text, GUIStyle style)
    {
        GUILayout.Label(text, style);
    }

    private static string PlayerInfo()
    {
        var player = UnityEngine.Object.FindFirstObjectByType<AlexMovement>();
        if (player == null) return "-";
        Vector3 p = player.transform.position;
        return "(" + p.x.ToString("0.0") + ", " + p.y.ToString("0.0") + ")";
    }

    private bool ToggleButton(bool active, string label, float s)
    {
        Color old = GUI.backgroundColor;
        GUI.backgroundColor = active ? new Color(0.48f, 0.95f, 0.55f, 1f) : Color.white;
        bool clicked = GUILayout.Button((active ? "[ON]  " : "[OFF] ") + label, buttonStyle, GUILayout.Height(28f * s));
        GUI.backgroundColor = old;
        return clicked;
    }
}
