using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Level 2 hanger budget: exactly 5 hangers in the level (4 Simple Lockpicks + 1 for the Lockpick Kit).
// Audit request lists every source; Apply request sets the budget.
[InitializeOnLoad]
public static class L2HangerBudget
{
    const string AuditReq = "Temp/L2HangerBudget.audit.request", ApplyReq = "Temp/L2HangerBudget.apply.request";
    const string LogPath = "Logs/L2HangerBudget.txt";
    static L2HangerBudget() { EditorApplication.update += Poll; }
    static void Poll()
    {
        bool a = File.Exists(AuditReq), b = File.Exists(ApplyReq);
        if ((!a && !b) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (a) File.Delete(AuditReq); if (b) File.Delete(ApplyReq);
        try { File.WriteAllText(LogPath, b ? Apply() : Audit()); }
        catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); }
    }
    static string P(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    static bool Live(Component c) => c.gameObject.activeInHierarchy;

    [MenuItem("House Arrest/L2/Hangers: Audit")]
    public static string Audit()
    {
        var log = new System.Text.StringBuilder("AUDIT\n"); int total = 0;
        foreach (var p in Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.Kind == L2RoutePoint.Action.Hanger) { log.AppendLine($"routepoint {(Live(p) ? "LIVE" : "off")} {P(p.transform)}"); if (Live(p)) total++; }
        foreach (var c in Object.FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(c); int n = 0; var slots = so.FindProperty("slots"); bool empty = true;
            for (int i = 0; i < slots.arraySize; i++) { int v = slots.GetArrayElementAtIndex(i).enumValueIndex; if (v != 0) empty = false; if (v == (int)SearchItemType.Hanger) n++; }
            bool fill = so.FindProperty("initializeWithHangers").boolValue; var secs = so.FindProperty("sections");
            if (secs.arraySize == 0 && fill && empty) n = slots.arraySize > 0 ? slots.arraySize : SearchContainer.SlotCount;
            for (int s = 0; s < secs.arraySize; s++) { var ss = secs.GetArrayElementAtIndex(s).FindPropertyRelative("slots"); for (int i = 0; i < ss.arraySize; i++) if (ss.GetArrayElementAtIndex(i).enumValueIndex == (int)SearchItemType.Hanger) n++; }
            log.AppendLine($"search {(Live(c) && c.enabled ? "LIVE" : "off")} {P(c.transform)} hangers={n} fill={fill} sections={secs.arraySize}");
            if (Live(c) && c.enabled) total += n;
        }
        foreach (var w in Object.FindObjectsByType<L2WardrobeSearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int n = 0; for (int i = 0; i < 4; i++) if (w.GetSlot(i) == L2BedroomItem.Hanger) n++;
            bool hasShared = w.GetComponent<SearchContainer>() != null;
            log.AppendLine($"l2wardrobe {(Live(w) && w.enabled ? "LIVE" : "off")} {P(w.transform)} hangers={n} sharedContainerToo={hasShared}");
            if (Live(w) && w.enabled && !hasShared) total += n;
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Item_Hanger")) log.AppendLine($"object {(t.gameObject.activeInHierarchy ? "LIVE" : "off")} {P(t)} comps={string.Join(",", t.GetComponents<Component>().Select(c => c.GetType().Name))}");
        log.AppendLine("TOTAL live hangers (approx) = " + total);
        return log.ToString();
    }
    public static string Apply() => "APPLY not set up yet\n" + Audit();
}
public static class L2RouteAudit
{
    [InitializeOnLoadMethod] static void Init() { EditorApplication.update += () => {
        const string R = "Temp/L2RouteAudit.request"; if (!File.Exists(R) || EditorApplication.isCompiling || EditorApplication.isPlaying) return; File.Delete(R);
        var log = new System.Text.StringBuilder();
        string Room(Vector3 w, string floor) {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.parent != null && t.parent.name == floor && t.GetComponentInChildren<UnityEngine.Tilemaps.Tilemap>() != null)
                    foreach (var m in t.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>())
                        if ((m.name == "Ground" || m.name.Contains("Floor")) && m.HasTile(m.WorldToCell(w))) return t.name;
            return "?"; }
        foreach (var p in Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { var f = p.transform.root.name; var fl = L2Floors.FloorOf(p.transform); log.AppendLine($"{p.Kind} {(p.gameObject.activeInHierarchy?"LIVE":"off")} {p.name} at {p.transform.position} floor={fl} room={Room(p.transform.position, fl)}"); }
        foreach (var c in Object.FindObjectsByType<SearchContainer>(FindObjectsSortMode.None)) { var fl = L2Floors.FloorOf(c.transform); log.AppendLine($"container {c.name} floor={fl} room={Room(c.transform.position, fl)}"); }
        foreach (var d in Object.FindObjectsByType<DoorController>(FindObjectsSortMode.None)) log.AppendLine($"door {d.name} at {d.transform.position} lockpick={d.needsLockpick}");
        File.WriteAllText("Logs/L2RouteAudit.txt", log.ToString()); };
    }
}
