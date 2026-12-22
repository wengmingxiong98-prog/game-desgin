using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using HouseArrest.MenuUI;
using HouseArrest.L3;

// Only explicitly registered gameplay data crosses scenes. No Unity object references enter the file.
internal interface IResumePart { void Transfer(ResumeRecord data); }

[Serializable]
internal sealed class ResumeRecord
{
    public string id;
    public List<string> names = new List<string>();
    public List<string> values = new List<string>();
    [NonSerialized] public bool reading;
    [Serializable] sealed class Box<T> { public T value; }

    public void Field<T>(string name, ref T value)
    {
        if (!reading)
        {
            names.Add(name);
            values.Add(JsonUtility.ToJson(new Box<T>{value = value}));
            return;
        }
        int index = names.IndexOf(name);
        if (index >= 0) value = JsonUtility.FromJson<Box<T>>(values[index]).value;
    }

    public void Clock(string name, ref float time)
    {
        float delta = float.IsFinite(time) ? time - Time.time : -100000f;
        Field(name, ref delta);
        if (reading) time = Time.time + delta;
    }

    public void Point(string name, ref Vector2? point)
    {
        bool set = point.HasValue;
        Vector2 p = point.GetValueOrDefault();
        Field(name + ".set", ref set);
        Field(name, ref p);
        if (reading) point = set ? p : (Vector2?)null;
    }

    public void Position(Component owner)
    {
        Vector3 p = owner.transform.position;
        Field("position", ref p);
        if (!reading) return;
        owner.transform.position = p;
        if (owner.TryGetComponent<Rigidbody2D>(out var body))
        {
            body.position = p;
            if (body.bodyType != RigidbodyType2D.Static) body.linearVelocity = Vector2.zero;
        }
    }

    public void Active(GameObject go)
    {
        bool active = go.activeSelf;
        Field("active", ref active);
        if (reading && go.activeSelf != active) go.SetActive(active);
    }

    public void Items(string name, Dictionary<L3_ItemId,int> counts)
    {
        var keys = new List<L3_ItemId>(counts.Keys);
        var amounts = keys.ConvertAll(k => counts[k]);
        Field(name, ref keys);
        Field(name + ".amounts", ref amounts);
        if (!reading) return;
        counts.Clear();
        for (int i = 0; i < keys.Count; i++) counts[keys[i]] = amounts[i];
    }
}

[DefaultExecutionOrder(10000)]
public sealed class ExitSave : MonoBehaviour
{
    [Serializable] sealed class Snapshot
    {
        public int version, completedLevel;
        public string scene, character, floor;
        public L3_FloorId floor3;
        public float bedroom, house, elapsed;
        public List<ResumeRecord> parts = new List<ResumeRecord>();
    }

    static Snapshot pending;
    static ExitSave live;
    bool ready;
    static string FileName => Path.Combine(Application.isBatchMode ? Application.dataPath + "/../Temp" : Application.persistentDataPath,
        Application.isBatchMode ? "resume-test.json" : "resume.json");
    // Browsers can lose files written just before a page reload. PlayerPrefs.Save is what already keeps
    // the volume settings across reloads, so the Web build stores the resume data there as well.
    const string WebKey = "HouseArrest.Resume";

    static string LoadText()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return PlayerPrefs.GetString(WebKey, null);
#else
        return File.Exists(FileName) ? File.ReadAllText(FileName) : null;
#endif
    }

    static void StoreText(string json)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        PlayerPrefs.SetString(WebKey, json);
        PlayerPrefs.Save();
#else
        string temp = FileName + ".tmp";
        File.WriteAllText(temp, json);
        if (File.Exists(FileName)) File.Replace(temp, FileName, null);
        else File.Move(temp, FileName);
#endif
    }

    static bool IsLevel(string name) => name == "Level1" || name == "L2_House" || name == "L3_Countermeasures";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        pending = null;
        live = null;
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;

    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InitialScene()
    {
        if (live == null) Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (live != null && live.gameObject.scene == scene) return;
        live = null;
        if (!IsLevel(scene.name)) return;
        live = new GameObject("ExitSave").AddComponent<ExitSave>();
    }

    System.Collections.IEnumerator Start()
    {
        // Wait for HUD, player selection, route setup and floor components to initialise.
        yield return null;
        yield return null;
        var snapshot = pending;
        pending = null;
        if (snapshot != null && snapshot.scene == gameObject.scene.name)
        {
            try { Apply(snapshot); }
            catch (Exception error) { Debug.LogException(error); yield break; }
        }
        ready = true;
    }

    static Snapshot Read()
    {
        try
        {
            string json = LoadText();
            if (string.IsNullOrEmpty(json)) return null;
            var s = JsonUtility.FromJson<Snapshot>(json);
            if (s == null || s.version != 1 || !IsLevel(s.scene) || s.parts == null || s.completedLevel < 0 || s.completedLevel > 3 || (s.completedLevel == 0 && s.parts.Count == 0)) return null;
            foreach (var r in s.parts)
                if (r == null || string.IsNullOrEmpty(r.id) || r.names == null || r.values == null || r.names.Count != r.values.Count) return null;
            return s;
        }
        catch (Exception e) { Debug.LogWarning(e.Message); return null; }
    }

    public static bool Available => Read() != null;
    public static void Clear()
    {
        pending = null;
#if UNITY_WEBGL && !UNITY_EDITOR
        PlayerPrefs.DeleteKey(WebKey);
        PlayerPrefs.Save();
#else
        if (File.Exists(FileName)) File.Delete(FileName);
#endif
    }

    public static bool Continue(CharacterData[] characters)
    {
        var s = Read();
        if (s == null || !MenuSceneNavigation.CanLoadScene(s.scene)) return false;
        var hero = Array.Find(characters ?? Array.Empty<CharacterData>(), c => c != null && c.id == s.character);
        if (hero == null && !string.IsNullOrEmpty(s.character)) return false;
        GameSession.BeginNewGame();
        GameSession.selectedCharacter = hero;
        GameSession.RecordLevelTime(1, s.bedroom);
        GameSession.RecordLevelTime(2, s.house);
        // A completion checkpoint starts a clean next level, never an escaped player.
        string destination = s.scene;
        if (s.completedLevel > 0)
        {
            int next = s.completedLevel + 1;
            destination = LevelProgress.IsUnlocked(next)
                ? (next == 2 ? "L2_House" : "L3_Countermeasures") : "LevelSelection";
        }
        pending = s.completedLevel == 0 ? s : null;
        Time.timeScale = 1;
        LoadingScreenController.OpenLoadingScene(destination);
        return true;
    }

    // Only count siblings of the same name so unrelated UI and effect spawns don't shift IDs.
    static string Id(MonoBehaviour part)
    {
        string result = ":" + part.GetType().Name;
        var home = (part as L3_PickpocketWindowScheduler)?.SaveHomeParent;
        var start = part.transform;
        for (var t = start; t != null; t = t == start && home != null ? home : t.parent)
        {
            int n = 0;
            if (t == start && home != null)
            {
                result = "/" + t.name + "#0" + result;
                continue;
            }
            if (t.parent != null)
                for (int i = 0; i < t.GetSiblingIndex(); i++)
                    if (t.parent.GetChild(i).name == t.name) n++;
            result = "/" + t.name + "#" + n + result;
        }
        return result;
    }

    IEnumerable<MonoBehaviour> Parts()
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (c is IResumePart || c is DoorController || c is L2RoutePoint || c is PlayerMovement ||
                    c is SearchContainer || c is PlayerBackpack) yield return c;
    }

    static void Transfer(MonoBehaviour c, ResumeRecord r)
    {
        if (c is IResumePart part) part.Transfer(r);
        else if (c is PlayerMovement) r.Position(c);
        else if (c is DoorController door)
        {
            r.Field("open", ref door.isOpen);
            r.Field("locked", ref door.isLocked);
            r.Field("pick", ref door.needsLockpick);
            if (r.reading) door.ApplyDoorState();
        }
        else if (c is L2RoutePoint point)
        {
            r.Active(point.gameObject);
            if (point.StateVisual != null)
            {
                bool visible = point.StateVisual.activeSelf;
                r.Field("visual", ref visible);
                if (r.reading) point.StateVisual.SetActive(visible);
            }
        }
        else if (c is PlayerBackpack bag)
        {
            for (int i=0; i<bag.Capacity; i++)
            {
                var item = bag.GetSlot(i);
                r.Field(i.ToString(), ref item);
                if (!r.reading || item == bag.GetSlot(i)) continue;
                bag.TryRemoveAt(i, out _);
                if (item != SearchItemType.None) bag.TryAddItemAt(i, item);
            }
        }
        else if (c is SearchContainer box)
        {
            for (int j=0; j<box.SectionCount; j++)
            for (int i=0; i<box.GetSectionCapacity(j); i++)
            {
                var item = box.GetSlot(j,i);
                r.Field(j+"."+i, ref item);
                if (!r.reading || item == box.GetSlot(j,i)) continue;
                box.TryRemoveAt(j,i,out _);
                if (item != SearchItemType.None) box.TryAddItemAt(j,i,item);
            }
        }
    }

    void OnApplicationQuit()
    {
        if (live == this) Save();
    }

    public static void Save()
    {
        if (live == null || !live.ready) return;
        try { live.Write(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    void Write()
    {
        string scene = gameObject.scene.name;
        if ((scene == "Level1" && L1LevelCompletePanel.Completed) ||
            (scene == "L2_House" && L2LevelCompletePanel.Completed) ||
            (LevelHUDBridge.Instance != null && LevelHUDBridge.Instance.IsGameOver)) return;
        var s = new Snapshot { version=1, scene=scene, character=GameSession.selectedCharacter?.id,
            floor=L2Floors.Current, floor3=L3_FloorController.CurrentFloor,
            bedroom=GameSession.BedroomSeconds, house=GameSession.HouseSeconds,
            elapsed=scene=="Level1" ? L1LevelStats.ElapsedSeconds : L2HUD.ElapsedSeconds };
        foreach (var c in Parts())
        {
            if (c is L3_CoreBridge core && (core.IsLevelCleared || core.RemainingChances <= 0)) return;
            var r = new ResumeRecord {id=Id(c)};
            Transfer(c,r);
            s.parts.Add(r);
        }
        Persist(s);
    }

    public static void SaveCompletion(int level)
    {
        if (live == null || level < 1 || level > 3) return;
        var scene = live.gameObject.scene.name;
        if (scene != (level == 1 ? "Level1" : level == 2 ? "L2_House" : "L3_Countermeasures")) return;
        try
        {
            Persist(new Snapshot { version = 1, completedLevel = level, scene = scene,
                character = GameSession.selectedCharacter?.id, bedroom = GameSession.BedroomSeconds,
                house = GameSession.HouseSeconds });
            live.ready = false;
        }
        catch (Exception error) { Debug.LogException(error); }
    }

    static void Persist(Snapshot s)
    {
        StoreText(JsonUtility.ToJson(s));
        Debug.Log("[Continue] Saved " + s.scene + " completed=" + s.completedLevel);
    }

    void Apply(Snapshot s)
    {
        if (s.scene=="L2_House") { L2Floors.Set(s.floor); L2HUD.RestoreTime(s.elapsed); }
        if (s.scene=="Level1") L1LevelStats.RestoreTime(s.elapsed);
        if (s.scene=="L3_Countermeasures") L3_FloorController.SetFloor(s.floor3);
        var rows = new Dictionary<string,ResumeRecord>();
        foreach (var r in s.parts) rows[r.id] = r;
        var parts = new List<MonoBehaviour>(Parts());
        // Restore hiding after the player and ordinary transforms.
        parts.Sort((a,b) => (a is Wardrobe || a is L3_PlayerAgent).CompareTo(b is Wardrobe || b is L3_PlayerAgent));
        foreach (var c in parts)
        {
            if (!rows.TryGetValue(Id(c), out var r)) continue;
            r.reading = true;
            Transfer(c,r);
        }
        Physics2D.SyncTransforms();
        Debug.Log("[Continue] Restored " + s.scene);
    }
}
