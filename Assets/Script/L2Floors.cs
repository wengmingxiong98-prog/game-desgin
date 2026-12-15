using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Stacked floors (GF and 1F overlap in the scene). Only the floor the player is on exists for the player:
// the other floor is not drawn, does not collide, and its interactive parts are switched off — scripts
// (prompts, E/F interactions, OnGUI), UI canvases, 2D lights and sounds. Floor triggers on the stair
// landing switch it. NPC brains (Mom/Dad/Doge) keep running on their own floor; their own labels and
// catches already check the player's floor.
public sealed class L2Floors : MonoBehaviour
{
    public static readonly string[] FloorNames = { "GF", "1F" };
    public string startFloor = "GF";

    public static string Current { get; private set; } = "";
    public static event Action<string> Changed;
    static L2Floors instance;

    Collider2D player;
    readonly List<(string floor, Renderer renderer)> renderers = new List<(string, Renderer)>();
    readonly List<(string floor, Collider2D collider)> colliders = new List<(string, Collider2D)>();
    readonly List<(string floor, Behaviour behaviour)> behaviours = new List<(string, Behaviour)>();
    readonly HashSet<Behaviour> switchedOff = new HashSet<Behaviour>();   // only what this script turned off is turned back on
    public static int SwitchedOffCount => instance == null ? 0 : instance.switchedOff.Count;
    float nextRefresh;
    string lastLogged = "";

    // Floor of any object: a floor root it sits under, or an L2FloorMember on it / its parents. "" = shared.
    public static string FloorOf(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
        {
            var member = p.GetComponent<L2FloorMember>();
            if (member != null) return member.floor;
            if (p.parent == null && FloorNames.Contains(p.name)) return p.name;
        }
        return "";
    }

    // True when a collider belongs to the given floor or to nobody (shared stairs, player).
    public static bool CountsOn(Component c, string floor)
    {
        var f = FloorOf(c.transform);
        return f == "" || f == floor;
    }

    public static void Set(string floor)
    {
        if (instance == null || floor == Current) return;
        Current = floor;
        instance.Apply();
        Changed?.Invoke(floor);
    }

    void Awake()
    {
        instance = this;
        Current = startFloor;
    }

    // The team's characters sort by their feet (GroundYSort: order = -y * 100). On this map's
    // Default layer that puts them under the floor tiles, so in Level 2 their sorting groups go on
    // the "Characters" layer (above Default); GroundYSort still orders them among themselves.
    public const string CharacterLayer = "Characters";

    void Start()
    {
        foreach (var ysort in FindObjectsByType<GroundYSort>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var group = ysort.GetComponent<SortingGroup>();
            if (group != null) group.sortingLayerName = CharacterLayer;
        }
        var route = FindFirstObjectByType<L2FrontDoorRoute>();
        player = route != null ? route.GetComponent<Collider2D>() : null;
        Collect();
        Apply();
    }

    void Collect()
    {
        renderers.Clear(); colliders.Clear();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var f = FloorOf(r.transform);
            if (f != "") renderers.Add((f, r));
        }
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var f = FloorOf(c.transform);
            if (f != "") colliders.Add((f, c));
        }
        behaviours.Clear();
        foreach (var b in FindObjectsByType<Behaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!SwitchesWithFloor(b)) continue;
            var f = FloorOf(b.transform);
            if (f != "") behaviours.Add((f, b));
        }
    }

    // What belongs to "using" a floor: game scripts, UI, lights, sounds. Not the floor bookkeeping itself,
    // not engine parts that only draw/animate (renderers are hidden separately), not the NPCs.
    static bool SwitchesWithFloor(Behaviour b)
    {
        if (b is L2FloorMember || b is L2Floors) return false;
        if (b.GetComponentInParent<L2MomAI>(true) != null || b.GetComponentInParent<L2DadAI>(true) != null
            || b.GetComponentInParent<L2DogeAI>(true) != null) return false;
        if (b is MonoBehaviour) return !(b is UnityEngine.EventSystems.UIBehaviour) || b is UnityEngine.UI.Selectable;
        return b is Canvas || b is AudioSource || b is UnityEngine.Rendering.Universal.Light2D;
    }

    void Apply()
    {
        foreach (var (f, r) in renderers) if (r != null) r.forceRenderingOff = f != Current;
        foreach (var (f, b) in behaviours)
        {
            if (b == null) continue;
            if (f != Current) { if (b.enabled) { b.enabled = false; switchedOff.Add(b); } }
            else if (switchedOff.Remove(b)) b.enabled = true;
        }
#if UNITY_EDITOR
        if (Current != lastLogged)
        {
            lastLogged = Current;
            int hidden = 0; foreach (var (f, r) in renderers) if (r != null && r.forceRenderingOff) hidden++;
            var names = new System.Text.StringBuilder();
            foreach (var b in switchedOff) if (b != null) names.Append(' ').Append(b.GetType().Name).Append('@').Append(b.name).Append(';');
            System.IO.File.AppendAllText("Logs/L2Floors.txt", $"[{System.DateTime.Now:HH:mm:ss}] on {Current}: hidden renderers {hidden}, switched-off parts {switchedOff.Count}:{names}\n");
        }
#endif
        if (player == null) return;
        foreach (var (f, c) in colliders)
            if (c != null && c != player) Physics2D.IgnoreCollision(player, c, f != Current);
    }

    // Objects created at runtime (Mom's view cone) and colliders that were re-enabled (doors)
    // are picked up again now and then.
    void LateUpdate()
    {
        if (Time.time < nextRefresh) return;
        nextRefresh = Time.time + 1f;
        Collect();
        Apply();
    }
}
