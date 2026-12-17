using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Downloads the CC0 sounds used by Level 2 characters (credits: Assets/Audio/L2/ThirdParty/CREDITS.md).
// Files are saved unchanged; only renamed.
public static class L2SoundDownloader
{
    const string Folder = "Assets/Audio/L2/ThirdParty";

    [MenuItem("House Arrest/L2/Download CC0 Sounds (OpenGameArt + Kenney)")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        var log = new StringBuilder();
        Save(log, "dog_bark.wav", Get("https://opengameart.org/sites/default/files/dog_barking_mono.wav"));
        Save(log, "tv_static.wav", Get("https://opengameart.org/sites/default/files/radio_noise_loop.wav"));
        Save(log, "snore.ogg", FromZip(Get("https://opengameart.org/sites/default/files/80-CC0-creature-SFX_0.zip"), "snore.ogg"));
        // Kenney's RPG Audio, as uploaded by Kenney to OpenGameArt ("50 RPG sound effects").
        Save(log, "footstep.ogg", FromZip(Get("https://opengameart.org/sites/default/files/RPGsounds_Kenney.zip"), "footstep00.ogg"));
        AssetDatabase.Refresh();
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2SoundDownload.txt")), log.ToString());
        Debug.Log("CC0 sounds:\n" + log);
    }

    static byte[] Get(string url)
    {
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = 60;
            var op = req.SendWebRequest();
            while (!op.isDone) System.Threading.Thread.Sleep(20);
            if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"Download failed {url}: {req.error}"); return null; }
            return req.downloadHandler.data;
        }
    }

    static byte[] FromZip(byte[] zip, string entryName)
    {
        if (zip == null) return null;
        using (var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
        {
            var entry = archive.Entries.FirstOrDefault(e => e.FullName.Replace('\\', '/').EndsWith(entryName, StringComparison.OrdinalIgnoreCase));
            if (entry == null) return null;
            using (var s = entry.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
    }

    static void Save(StringBuilder log, string name, byte[] data)
    {
        if (data == null || data.Length == 0) { log.AppendLine($"{name}: FAILED"); return; }
        File.WriteAllBytes(Path.Combine(Folder, name), data);
        log.AppendLine($"{name}: {data.Length} bytes");
    }
}
