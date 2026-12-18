// SWE 305 House Arrest - Level 3
// Editor menu entry for Plan A (live Play Mode auto-playthrough) and Plan B (Unity CLI -batchmode build & static audit).

#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseArrest.L3.Editor
{
    public static class L3_AutoPlaytestMenu
    {
        private const string TargetScenePath = "Assets/Scenes/L3_Countermeasures.unity";

        [MenuItem("HouseArrest/L3/Run Auto-Playtest (All 7 Routes Visual Showcase)", priority = 10)]
        public static void RunAutoPlaytestInPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                var runner = UnityEngine.Object.FindFirstObjectByType<L3_AutoPlaytest>();
                if (runner == null)
                {
                    var bridge = UnityEngine.Object.FindFirstObjectByType<L3_CoreBridge>();
                    if (bridge != null) runner = bridge.gameObject.AddComponent<L3_AutoPlaytest>();
                }
                if (runner != null) runner.StartAutoRun();
                return;
            }

            if (File.Exists(TargetScenePath) && SceneManager.GetActiveScene().path != TargetScenePath)
            {
                EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            L3_AutoPlaytest.AutoStartOnNextPlay = true;
            EditorApplication.isPlaying = true;
        }

        [MenuItem("HouseArrest/L3/Test Game Over and Retry", priority = 15)]
        public static void TestFailureModalInPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                var runner = UnityEngine.Object.FindFirstObjectByType<L3_AutoPlaytest>();
                if (runner == null)
                {
                    var bridge = UnityEngine.Object.FindFirstObjectByType<L3_CoreBridge>();
                    if (bridge != null) runner = bridge.gameObject.AddComponent<L3_AutoPlaytest>();
                }
                if (runner != null) runner.StartFailureModalTest();
                return;
            }

            if (File.Exists(TargetScenePath) && SceneManager.GetActiveScene().path != TargetScenePath)
            {
                EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            L3_AutoPlaytest.AutoTestFailureOnNextPlay = true;
            EditorApplication.isPlaying = true;
        }

        /// <summary>
        /// Full headless PlayMode runner for Unity CLI (invoke WITHOUT -quit):
        ///   Unity -batchmode -projectPath ... -executeMethod HouseArrest.L3.Editor.L3_AutoPlaytestMenu.BatchmodeBuildAndPlaytest
        /// Audits the checked-in scene, enters Play Mode, runs L3_AutoPlaytest to completion,
        /// and exits Unity with code 0 (PASS, 0 captures, 0 errors) or 1 (FAIL / timeout).
        /// </summary>
        public static void BatchmodeBuildAndPlaytest()
        {
            if (!AuditScene())
            {
                EditorApplication.Exit(1);
                return;
            }

            L3_AutoPlaytest.AutoStartOnNextPlay = true;
            L3_AutoPlaytest.ExitUnityWhenDone = true;

            double timeoutAt = EditorApplication.timeSinceStartup + 480.0;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup > timeoutAt)
                {
                    Debug.LogError("[L3_Batchmode] PlayMode test timed out after 480s!");
                    EditorApplication.Exit(2);
                }
            };

            EditorApplication.isPlaying = true;
        }

        /// <summary>
        /// Entry point for headless Unity CLI (-batchmode -quit -executeMethod HouseArrest.L3.Editor.L3_AutoPlaytestMenu.BatchmodeBuildAndAudit).
        /// Audits the saved L3 scene with the same build profile used to launch it.
        /// </summary>
        public static void BatchmodeBuildAndAudit()
        {
            if (!AuditScene()) EditorApplication.Exit(1);
        }

        private static bool AuditScene()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== L3 Scene Audit ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");
            bool ok = false;

            try
            {
                Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
                int buildIndex = SceneUtility.GetBuildIndexByScenePath(TargetScenePath);

                int missingScripts = CountMissingScripts(scene);
                var bridge = UnityEngine.Object.FindFirstObjectByType<L3_CoreBridge>();
                var controller = UnityEngine.Object.FindFirstObjectByType<L3_LevelController>();
                var agent = UnityEngine.Object.FindFirstObjectByType<L3_PlayerAgent>();
                var floorCtrl = UnityEngine.Object.FindFirstObjectByType<L3_FloorController>();
                var floorTriggers = UnityEngine.Object.FindObjectsByType<L3_FloorTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var pickups = UnityEngine.Object.FindObjectsByType<L3_ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var cameras = UnityEngine.Object.FindObjectsByType<L3_SecurityCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var parents = UnityEngine.Object.FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var doors = UnityEngine.Object.FindObjectsByType<L3_DoorAdapter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var searchUi = UnityEngine.Object.FindFirstObjectByType<SearchContainerUI>(FindObjectsInactive.Include);
                var craftUi = UnityEngine.Object.FindFirstObjectByType<CraftingUI>(FindObjectsInactive.Include);

                sb.AppendLine($"Scene: {scene.path}");
                sb.AppendLine($"Build index: {buildIndex}");
                sb.AppendLine($"Missing Scripts: {missingScripts}");
                sb.AppendLine($"L3_CoreBridge: {(bridge != null ? "OK" : "MISSING")}");
                sb.AppendLine($"L3_LevelController: {(controller != null ? "OK" : "MISSING")}");
                sb.AppendLine($"L3_PlayerAgent: {(agent != null ? "OK" : "MISSING")}");
                sb.AppendLine($"L3_FloorController: {(floorCtrl != null ? "OK" : "MISSING")}");
                sb.AppendLine($"L3_FloorTriggers (ZStairs): {floorTriggers.Length}");
                sb.AppendLine($"L3_ItemPickups: {pickups.Length}");
                sb.AppendLine($"L3_SecurityCameras: {cameras.Length}");
                sb.AppendLine($"L3_PickpocketWindowSchedulers (Mom/Dad): {parents.Length}");
                sb.AppendLine($"L3_DoorAdapters: {doors.Length}");
                sb.AppendLine($"SearchContainerUI: {(searchUi != null ? "OK" : "MISSING")}");
                sb.AppendLine($"CraftingUI: {(craftUi != null ? "OK" : "MISSING")}");

                ok = buildIndex >= 0 && missingScripts == 0 && bridge != null && controller != null && agent != null
                    && floorCtrl != null && floorTriggers.Length == 6 && cameras.Length == 3
                    && parents.Length == 2 && searchUi != null && craftUi != null;
                sb.AppendLine($"RESULT: {(ok ? "PASS" : "FAIL")}");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"EXCEPTION: {ex}");
                sb.AppendLine("RESULT: FAIL");
            }

            string logDir = Path.Combine(Application.dataPath, "..", "Logs");
            if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
            string reportPath = Path.Combine(logDir, "L3_Batchmode_Audit.txt");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
            return ok;
        }

        private static int CountMissingScripts(Scene scene)
        {
            int total = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                total += CountMissingRecursive(root);
            }
            return total;
        }

        private static int CountMissingRecursive(GameObject go)
        {
            if (go == null) return 0;
            int c = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            foreach (Transform child in go.transform)
                c += CountMissingRecursive(child.gameObject);
            return c;
        }
    }
}
#endif
