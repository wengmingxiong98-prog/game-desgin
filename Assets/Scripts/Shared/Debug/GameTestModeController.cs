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
    private Texture2D panelTexture;
    private Texture2D normalButtonTexture;
    private Texture2D selectedButtonTexture;
    private const float RefWidth = 560f;
    private const float RefHeight = 376f;
    private static readonly Color CreamText = new Color32(255, 232, 185, 255);
    private static readonly Color DarkBrown = new Color32(58, 37, 24, 255);
    private static readonly Color TitleBlue = new Color32(31, 78, 121, 255);
    private static readonly Rect NormalButtonUV = new Rect(76f / 2172f, 128f / 724f, 2020f / 2172f, 468f / 724f);
    private static readonly Rect SelectedButtonUV = new Rect(76f / 2172f, 120f / 724f, 2020f / 2172f, 486f / 724f);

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
            titleStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = TitleBlue }
            });
            bodyStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = DarkBrown }
            });
            noteStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.36f, 0.28f, 0.21f, 0.95f) }
            });
            buttonStyle = GameUIFont.KeepTextColor(new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = CreamText }
            });
        }
        titleStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(17f * s));
        bodyStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(11f * s));
        noteStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(10f * s));
        buttonStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(13f * s));

        if (panelTexture == null || normalButtonTexture == null || selectedButtonTexture == null)
        {
            if (panelTexture == null) panelTexture = Resources.Load<Texture2D>("MenuUIExit/popup_panel");
            if (normalButtonTexture == null) normalButtonTexture = Resources.Load<Texture2D>("MenuUIExit/normal_button");
            if (selectedButtonTexture == null) selectedButtonTexture = Resources.Load<Texture2D>("MenuUIExit/selected_button");
        }

        var panel = new Rect(12f * s, 12f * s, RefWidth * s, RefHeight * s);
        DrawPanel(panel, s);

        float x = panel.x + 66f * s;
        float contentW = panel.width - 132f * s;
        float y = panel.y + 42f * s;

        GUI.Label(new Rect(x, y, contentW, 24f * s), "TEST MODE   [F1 to toggle]", titleStyle);
        y += 24f * s;
        GUI.Label(new Rect(x, y, contentW, 18f * s), "Scene: " + SceneManager.GetActiveScene().name + "    Player: " + PlayerInfo(), bodyStyle);
        y += 26f * s;

        const float buttonH = 31f;
        const float buttonGap = 5f;
        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), ToggleLabel(GameTestMode.NpcAggroDisabled, "NPCs ignore player (still patrol)"), GameTestMode.NpcAggroDisabled, s))
            GameTestMode.NpcAggroDisabled = !GameTestMode.NpcAggroDisabled;
        y += (buttonH + buttonGap) * s;

        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), ToggleLabel(GameTestMode.AllDoorsOpen, "Open all doors"), GameTestMode.AllDoorsOpen, s))
            GameTestMode.AllDoorsOpen = !GameTestMode.AllDoorsOpen;
        y += (buttonH + buttonGap) * s;

        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), ToggleLabel(GameTestMode.AllConditionsTrue, "Skip all lock / item checks"), GameTestMode.AllConditionsTrue, s))
            GameTestMode.AllConditionsTrue = !GameTestMode.AllConditionsTrue;
        y += (buttonH + buttonGap) * s;

        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), ToggleLabel(GameTestMode.ShowInteractionPoints, "Show all interaction points"), GameTestMode.ShowInteractionPoints, s))
            GameTestMode.ShowInteractionPoints = !GameTestMode.ShowInteractionPoints;
        y += (buttonH + buttonGap) * s;

        var tuner = FindHudTuner();
        bool tuning = tuner != null && tuner.IsTuning;
        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), ToggleLabel(tuning, "HUD layout mode (F2 to exit)"), tuning, s))
            ToggleHudTuner();
        y += (buttonH + buttonGap) * s;

        if (DrawMenuButton(new Rect(x, y, contentW, buttonH * s), "Turn off all and restore doors", false, s))
            CloseAllCheats();
        y += (buttonH + 6f) * s;

        GUI.Label(new Rect(x, y, contentW, 32f * s),
            "F1 shows / hides this panel. Options reset when the scene changes.", noteStyle);
    }

    private void DrawPanel(Rect panel, float s)
    {
        if (panelTexture != null)
        {
            GUI.DrawTexture(panel, panelTexture, ScaleMode.StretchToFill, true);
            return;
        }
        Color old = GUI.color;
        GUI.color = new Color32(74, 45, 28, 255);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = new Color32(255, 243, 222, 255);
        GUI.DrawTexture(new Rect(panel.x + 4f * s, panel.y + 4f * s, panel.width - 8f * s, panel.height - 8f * s), Texture2D.whiteTexture);
        GUI.color = old;
    }

    private bool DrawMenuButton(Rect rect, string label, bool active, float s)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        bool highlight = active || hover;
        Texture2D tex = highlight && selectedButtonTexture != null ? selectedButtonTexture : normalButtonTexture;
        Color old = GUI.color;
        if (active) GUI.color = new Color(0.84f, 1f, 0.84f, 1f);
        if (tex != null)
            GUI.DrawTextureWithTexCoords(rect, tex, highlight ? SelectedButtonUV : NormalButtonUV, true);
        else
        {
            GUI.color = highlight ? new Color32(52, 118, 170, 255) : new Color32(40, 96, 146, 255);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
        GUI.color = old;
        GUI.Label(rect, label, buttonStyle);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private static string ToggleLabel(bool active, string label) => (active ? "[ON]  " : "[OFF] ") + label;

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

}
