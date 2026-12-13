using System.IO;
using UnityEditor;
using UnityEngine;

public static class L2AutoplayMenu
{
    [MenuItem("House Arrest/L2/Autoplay Test: Study Window")] static void Window() => Start("window");
    [MenuItem("House Arrest/L2/Autoplay Test: Shared Screwdriver")] static void Shared() => Start("shared");
    [MenuItem("House Arrest/L2/Autoplay Test: Front Door")] static void Front() => Start("front");
    [MenuItem("House Arrest/L2/Autoplay Test: Mom Catches Player")] static void Mom() => Start("mom");
    [MenuItem("House Arrest/L2/Autoplay Test: Mom Opens Closed Door")] static void Door() => Start("door");
    [MenuItem("House Arrest/L2/Autoplay Test: Backyard")] static void Yard() => Start("yard");

    static void Start(string scenario)
    {
        if (EditorApplication.isPlaying) return;
        EditorPrefs.SetString(L2Autoplay.PrefKey, scenario);
        EditorApplication.isPlaying = true;
    }
}
