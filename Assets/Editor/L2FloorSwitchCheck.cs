using System.IO;
using UnityEditor;
using UnityEngine;

// Test hook: while playing, Temp/L2FloorSwitch.<floor>.request switches the stacked floors (L2Floors logs what it hid).
[InitializeOnLoad]
public static class L2FloorSwitchCheck
{
    static L2FloorSwitchCheck() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!EditorApplication.isPlaying) return;
        foreach (var f in L2Floors.FloorNames)
        {
            var req = $"Temp/L2FloorSwitch.{f}.request";
            if (!File.Exists(req)) continue;
            File.Delete(req);
            L2Floors.Set(f);
        }
    }
}
