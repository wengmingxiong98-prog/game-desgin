using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.HUDUI.Editor
{
    [InitializeOnLoad]
    internal static class PausePreviewSync
    {
        private const string HudPath = "Assets/HUD UI/Scenes/HUD.unity";
        private const string PausePath = "Assets/HUD UI/Scenes/Pause.unity";
        private static readonly Regex PreviewFlag = new(
            @"(?m)(^  m_EditorClassIdentifier: Assembly-CSharp::HouseArrest\.HUDUI\.HUDPauseMenu\r?\n)(?:  openOnStart: [01]\r?\n)?");

        static PausePreviewSync() => EditorSceneManager.sceneSaved += OnSceneSaved;

        private static void OnSceneSaved(Scene scene)
        {
            if (scene.path == HudPath)
                EditorApplication.delayCall += Sync;
        }

        [MenuItem("HouseArrest/HUD/Sync Pause Preview from HUD")]
        private static void Sync()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var pause = SceneManager.GetSceneByPath(PausePath);
            if (pause.IsValid() && pause.isDirty)
            {
                Debug.LogWarning("Pause preview sync skipped because Pause.unity has unsaved edits.");
                return;
            }

            string hud = File.ReadAllText(HudPath);
            if (!PreviewFlag.IsMatch(hud))
            {
                Debug.LogWarning("Pause preview sync skipped because HUD.unity has no HUDPauseMenu.");
                return;
            }

            string preview = PreviewFlag.Replace(hud, match =>
                match.Groups[1].Value + "  openOnStart: 1" +
                (match.Groups[1].Value.EndsWith("\r\n") ? "\r\n" : "\n"), 1);
            if (File.Exists(PausePath) && File.ReadAllText(PausePath) == preview) return;
            File.WriteAllText(PausePath, preview);
            AssetDatabase.ImportAsset(PausePath);
        }
    }
}
