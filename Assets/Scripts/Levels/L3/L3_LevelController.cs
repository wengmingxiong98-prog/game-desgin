// SWE 305 House Arrest - Level 3
// Orchestrates L3 flow: startup objective, capture respawn, item recovery on respawn, and ending dispatch.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace HouseArrest.L3
{
    public class L3_LevelController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bedroomSpawnPoint;
        [SerializeField] private Camera mainCamera;

        [Header("Objective")]
        [SerializeField] private string currentObjective = "逃出家门，冲向派对";

        [Header("UnityEvents (Hook Cutscenes / UI here)")]
        public UnityEvent<string> onObjectiveUpdated;
        public UnityEvent<L3_ExitId, L3_EndingType> onLevelCleared;
        public UnityEvent<string> onCaughtRespawn;
        public UnityEvent onCaughtRestartLevel;

        private readonly List<L3_ItemPickup> _registeredPickups = new();

        public string CurrentObjective => currentObjective;
        public L3_CoreBridge Bridge => coreBridge;

        public void ConfigureReferences(L3_CoreBridge bridge, Transform player, Transform spawnPoint, Camera cam)
        {
            coreBridge = bridge;
            playerTransform = player;
            bedroomSpawnPoint = spawnPoint;
            mainCamera = cam;
        }

        public void RegisterPickup(L3_ItemPickup pickup)
        {
            if (pickup != null && !_registeredPickups.Contains(pickup))
            {
                _registeredPickups.Add(pickup);
            }
        }

        private void Awake()
        {
            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (mainCamera == null) mainCamera = Camera.main;
        }

        private void OnEnable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnPlayerCaught += HandlePlayerCaught;
                coreBridge.OnLevelCleared += HandleLevelCleared;
            }
        }

        private void OnDisable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnPlayerCaught -= HandlePlayerCaught;
                coreBridge.OnLevelCleared -= HandleLevelCleared;
            }
        }

        private void Start()
        {
            onObjectiveUpdated?.Invoke(currentObjective);
            coreBridge?.Notify($"L3 道高一尺 开始！目标：{currentObjective}");
        }

        private void HandlePlayerCaught(string reason, bool isFinalCapture)
        {
            if (isFinalCapture)
            {
                onCaughtRestartLevel?.Invoke();
                RestartLevel();
                return;
            }

            // Respawn player in bedroom (unlocked locks stay open!)
            if (playerTransform != null && bedroomSpawnPoint != null)
            {
                Vector3 delta = bedroomSpawnPoint.position - playerTransform.position;
                playerTransform.position = bedroomSpawnPoint.position;
                L3_StairTransition.NotifyCinemachineWarp(playerTransform, delta);
                if (mainCamera != null)
                {
                    Vector3 camPos = mainCamera.transform.position;
                    mainCamera.transform.position = new Vector3(bedroomSpawnPoint.position.x, bedroomSpawnPoint.position.y, camPos.z);
                }
            }

            // Prevent soft-locks when ConfiscatedSafe is disabled: return confiscated pickups to their original spawns
            if (coreBridge != null && !coreBridge.GetConfig().keepConfiscatedSafe)
            {
                foreach (var pickup in _registeredPickups)
                {
                    if (pickup != null)
                    {
                        pickup.RespawnIfConfiscated(coreBridge);
                    }
                }
            }

            onCaughtRespawn?.Invoke(reason);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
                return;
            }

            // Fallback when L3_Countermeasures is played directly in Editor without being added to Build Settings
            if (coreBridge != null)
            {
                coreBridge.ResetAllForRestart();
            }

            if (playerTransform != null && bedroomSpawnPoint != null)
            {
                Vector3 delta = bedroomSpawnPoint.position - playerTransform.position;
                playerTransform.position = bedroomSpawnPoint.position;
                L3_StairTransition.NotifyCinemachineWarp(playerTransform, delta);
            }

            foreach (var pickup in _registeredPickups)
            {
                if (pickup != null)
                {
                    pickup.ResetForNewRun();
                }
            }

            foreach (var cab in FindObjectsByType<L3_KitchenCabinet>(FindObjectsSortMode.None))
                cab?.ResetForNewRun();
            foreach (var safe in FindObjectsByType<L3_SafeCodePuzzle>(FindObjectsSortMode.None))
                safe?.ResetForNewRun();
            foreach (var parentNpc in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None))
                parentNpc?.ResetForNewRun();

            currentObjective = "逃出家门，冲向派对";
            onObjectiveUpdated?.Invoke(currentObjective);
        }

        private void HandleLevelCleared(L3_ExitId exitId, L3_EndingType ending)
        {
            currentObjective = ending == L3_EndingType.Party
                ? "结局：Party（成功赶上派对！）"
                : "结局：Miss the Party（超时错过派对）";
            onObjectiveUpdated?.Invoke(currentObjective);
            onLevelCleared?.Invoke(exitId, ending);
        }
    }
}
