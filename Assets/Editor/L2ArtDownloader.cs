using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Downloads the third-party furniture art (OpenGameArt: CC-BY furniture, CC0 garden foliage / Kenney Tiny Town) into ArtSource/OGA/ (outside Assets, raw files kept for provenance).
[InitializeOnLoad]
public static class L2ArtDownloader
{
    const string Request = "Temp/L2ArtDownloader.garden.request";
    const string LogPath = "Logs/L2ArtDownloader.txt";
    static readonly string[,] Files =
    {
        { "https://opengameart.org/sites/default/files/decoration_8.png", "ArtSource/OGA/FroFox_VintageDecor/decoration_8.png" },
        { "https://opengameart.org/sites/default/files/saloon-pub_assets.zip", "ArtSource/OGA/LilPie_SaloonPub/saloon-pub_assets.zip" },
        { "https://opengameart.org/sites/default/files/idylwilds_foliage_pack.zip", "ArtSource/OGA/Idylwild_FoliagePack/idylwilds_foliage_pack.zip" },
        { "https://opengameart.org/sites/default/files/kenney_tiny-town.zip", "ArtSource/OGA/Kenney_TinyTown/kenney_tiny-town.zip" },
    };
    static L2ArtDownloader() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        Run();
    }
    [MenuItem("House Arrest/L2/Download Living Room Third-Party Art")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder();
        for (int i = 2; i < Files.GetLength(0); i++)   // first two were fetched earlier (living room)
        {
            using (var req = UnityWebRequest.Get(Files[i, 0]))
            {
                var op = req.SendWebRequest();
                var t = System.DateTime.Now;
                while (!op.isDone && (System.DateTime.Now - t).TotalSeconds < 60) System.Threading.Thread.Sleep(50);
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Files[i, 1]));
                    File.WriteAllBytes(Files[i, 1], req.downloadHandler.data);
                    log.AppendLine($"OK {Files[i, 1]} {req.downloadHandler.data.Length}");
                }
                else log.AppendLine($"FAIL {Files[i, 0]} {req.error}");
            }
        }
        File.WriteAllText(LogPath, log.ToString());
    }
}
