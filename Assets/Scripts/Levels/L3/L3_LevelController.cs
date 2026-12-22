// SWE 305 House Arrest - Level 3
// Orchestrates L3 flow: startup objective, capture respawn, item recovery on respawn, and ending dispatch.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace HouseArrest.L3
{
    public class L3_LevelController : MonoBehaviour, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(currentObjective), ref currentObjective);
            d.Field(nameof(_elapsedLevelSeconds), ref _elapsedLevelSeconds);
            if (d.reading) onObjectiveUpdated?.Invoke(currentObjective);
        }

        [Header("References")]
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bedroomSpawnPoint;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform momStairArrival;
        [SerializeField] private Transform momStairDoorway;

        [Header("Objective")]
        [SerializeField] private string currentObjective = "Escape the house and get to the party";

        [Header("UnityEvents (Hook Cutscenes / UI here)")]
        public UnityEvent<string> onObjectiveUpdated;
        public UnityEvent<L3_ExitId, L3_EndingType> onLevelCleared;
        public UnityEvent<string> onCaughtRespawn;
        public UnityEvent onCaughtRestartLevel;

        private readonly List<L3_ItemPickup> _registeredPickups = new();
        private float _elapsedLevelSeconds;

        public string CurrentObjective => currentObjective;
        public L3_CoreBridge Bridge => coreBridge;
        public float ElapsedLevelSeconds => _elapsedLevelSeconds;

        public void ConfigureReferences(L3_CoreBridge bridge, Transform player, Transform spawnPoint, Camera cam)
        {
            coreBridge = bridge;
            playerTransform = player;
            bedroomSpawnPoint = spawnPoint;
            mainCamera = cam;
        }

        public void ConfigureMomStairs(Transform arrival, Transform doorway)
        {
            momStairArrival = arrival;
            momStairDoorway = doorway;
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
                coreBridge.OnAlertTriggered += HandleAlertTriggered;
            }
        }

        private void OnDisable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnPlayerCaught -= HandlePlayerCaught;
                coreBridge.OnLevelCleared -= HandleLevelCleared;
                coreBridge.OnAlertTriggered -= HandleAlertTriggered;
            }
        }

        private void Start()
        {
            CollectibleTracker.ResetAll();
            _elapsedLevelSeconds = 0f;
            onObjectiveUpdated?.Invoke(currentObjective);
            coreBridge?.Notify($"L3 starts! Goal: {currentObjective}");
        }

        private void Update()
        {
            if (coreBridge != null && !coreBridge.IsLevelCleared && coreBridge.RemainingChances > 0)
            {
                _elapsedLevelSeconds += Time.deltaTime;
            }
        }

        private void CloseAllActiveModalsAndHide()
        {
            foreach (var kp in FindObjectsByType<L3_KeypadOverlay>(FindObjectsSortMode.None))
                kp?.Close();
            foreach (var sb in FindObjectsByType<L3_SafeBoxInteractable>(FindObjectsSortMode.None))
                sb?.ClosePanel();
            foreach (var cd in FindObjectsByType<L3_CraftingDesk>(FindObjectsSortMode.None))
                cd?.ClosePanel();
            if (SearchContainerUI.IsOpen && SearchContainerUI.Instance != null)
                SearchContainerUI.Instance.Close();
            if (CraftingUI.IsOpen && CraftingUI.Instance != null)
                CraftingUI.Instance.Close();

            var agent = playerTransform != null ? playerTransform.GetComponent<L3_PlayerAgent>() : FindFirstObjectByType<L3_PlayerAgent>();
            agent?.ForceExitHide();
        }

        private void HandleAlertTriggered(string source, Vector2 alertWorldPos)
        {
            // When an upstairs alert fires (2F Camera #1 or Alice shouting), dispatch Mom upstairs to patrol a loop!
            if (L3_FloorController.Instance == null || L3_FloorController.CurrentFloor != L3_FloorId.Upstairs)
                return;

            GameObject upstairsRoot = GameObject.Find("1F");
            if (upstairsRoot == null || upstairsRoot.transform.Find("PlayerRoom") == null)
                upstairsRoot = GameObject.Find("GF");
            if (upstairsRoot == null) return;

            Transform upstairsGameplay = upstairsRoot.transform.Find("L3_UpstairsGameplay") ?? upstairsRoot.transform;
            if (momStairArrival == null || momStairDoorway == null) return;

            foreach (var parent in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (parent != null && parent.Role == L3_ParentRole.Mom)
                {
                    parent.DispatchUpstairsPatrol(upstairsGameplay, momStairArrival.position,
                        momStairDoorway.position, alertWorldPos, durationSec: 14f);
                    break;
                }
            }
        }

        private void HandlePlayerCaught(string reason, bool isFinalCapture)
        {
            CloseAllActiveModalsAndHide();
            foreach (var parent in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                parent.ResetAfterCapture();
            FindFirstObjectByType<L3_AliceBribeInteractable>(FindObjectsInactive.Include)?.CancelReportAfterCapture();

            if (isFinalCapture)
            {
                // Pause and block search/backpack input so UI-11 Level Failed modal takes control
                Time.timeScale = 0f;
                SearchUIState.InteractionBlocked = true;
                onCaughtRestartLevel?.Invoke();
                return;
            }

            // Respawn player in bedroom (unlocked locks stay open!)
            MoveToBedroomSpawn();

            // Prevent soft-locks when ConfiscatedSafe is disabled: return confiscated pickups & container rewards,
            // while NEVER respawning items already safely stored in the Safe Box!
            if (coreBridge != null && !coreBridge.GetConfig().keepConfiscatedSafe)
            {
                // Sync any open/active SafeBox SearchContainer into coreBridge.SafeBoxSnapshot before checking
                foreach (var sb in FindObjectsByType<L3_SafeBoxInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var sc = sb != null ? (sb.GetComponent<SearchContainer>() ?? sb.GetComponentInChildren<SearchContainer>(true)) : null;
                    if (sc != null) coreBridge.SyncSafeBoxFrom(sc);
                }
                // The bedroom Safe Box is a section of the shared bed container, so read that section too.
                foreach (var sc in FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (sc.SafeBoxSection >= 0) coreBridge.SyncSafeBoxFrom(sc, sc.SafeBoxSection);

                foreach (var pickup in _registeredPickups)
                {
                    if (pickup != null) pickup.RespawnIfConfiscated(coreBridge);
                }
                // Textbooks are not confiscated: the count is kept and collected books stay collected.

                foreach (var cab in FindObjectsByType<L3_KitchenCabinet>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    cab?.RespawnRewardIfConfiscated(coreBridge);
                foreach (var safe in FindObjectsByType<L3_SafeCodePuzzle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    safe?.RespawnRewardIfConfiscated(coreBridge);
                foreach (var parentNpc in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    parentNpc?.RespawnRewardIfConfiscated(coreBridge);

                // Refill the bedroom wardrobe Hangers & kitchen fridge Cake (unless Cake is in SafeBox or Alice bribed)
                bool cakeInSafe = coreBridge.SafeBoxSnapshot.TryGetValue(L3_ItemId.Cake, out int cakeCnt) && cakeCnt > 0;
                foreach (var sc in FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (sc == null || sc.GetComponent<L3_SafeBoxInteractable>() != null || sc.GetComponent<L3_KitchenCabinet>() != null)
                        continue;
                    if (sc.gameObject.name == "Kitchen_Fridge_Cake")
                    {
                        if (!cakeInSafe && !coreBridge.HasItem(L3_ItemId.Cake) && !coreBridge.GetFlag(L3_Constants.FlagAliceBribed))
                        {
                            bool hasCake = false;
                            for (int i = 0; i < sc.Capacity; i++) if (sc.GetSlot(i) == SearchItemType.Cake) hasCake = true;
                            if (!hasCake) sc.TryAddItem(SearchItemType.Cake);
                        }
                    }
                    else if (sc.gameObject.name == "HidingSpot_Wardrobe")
                    {
                        // Only the player's own wardrobe starts with Hangers. Top it up to that number,
                        // counting the ones already kept in the Safe Box.
                        coreBridge.SafeBoxSnapshot.TryGetValue(L3_ItemId.Hanger, out int hangers);
                        for (int i = 0; i < sc.Capacity; i++)
                            if (sc.GetSlot(i) == SearchItemType.Hanger) hangers++;
                        for (int i = 0; i < sc.Capacity && hangers < sc.Capacity; i++)
                            if (sc.TryAddItemAt(i, SearchItemType.Hanger)) hangers++;
                    }
                }
            }

            // Re-sync floor visibility immediately so re-activated downstairs pickups never flash on Upstairs
            L3_FloorController.ForceRefresh();

            onCaughtRespawn?.Invoke(reason);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            SearchUIState.InteractionBlocked = false;
            _elapsedLevelSeconds = 0f;
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
                return;
            }

            ResetInPlaceWithoutReload();
        }

        /// <summary>
        /// Resets all L3 state, pickups, containers, NPCs, cameras, exits, and floor back to a fresh run
        /// without unloading the scene (used as Editor fallback and by automated multi-route tests).
        /// </summary>
        public void ResetInPlaceWithoutReload()
        {
            Time.timeScale = 1f;
            SearchUIState.InteractionBlocked = false;
            _elapsedLevelSeconds = 0f;

            if (coreBridge != null)
            {
                coreBridge.ResetAllForRestart();
            }

            CloseAllActiveModalsAndHide();
            MoveToBedroomSpawn();

            foreach (var pickup in _registeredPickups)
            {
                if (pickup != null)
                {
                    pickup.ResetForNewRun();
                }
            }

            CollectibleTracker.ResetAll();
            foreach (var col in FindObjectsByType<L3_CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                col?.ResetForNewRun();

            foreach (var cab in FindObjectsByType<L3_KitchenCabinet>(FindObjectsSortMode.None))
                cab?.ResetForNewRun();
            foreach (var safe in FindObjectsByType<L3_SafeCodePuzzle>(FindObjectsSortMode.None))
                safe?.ResetForNewRun();
            foreach (var parentNpc in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None))
                parentNpc?.ResetForNewRun();
            foreach (var cam in FindObjectsByType<L3_SecurityCamera>(FindObjectsSortMode.None))
                cam?.ResetForNewRun();
            foreach (var alice in FindObjectsByType<L3_AliceBribeInteractable>(FindObjectsSortMode.None))
                alice?.ResetForNewRun();
            foreach (var doge in FindObjectsByType<L3_DogeBribeInteractable>(FindObjectsSortMode.None))
                doge?.ResetForNewRun();
            foreach (var front in FindObjectsByType<L3_FrontDoorExit>(FindObjectsSortMode.None))
                front?.ResetForNewRun();
            foreach (var garage in FindObjectsByType<L3_GarageGateExit>(FindObjectsSortMode.None))
                garage?.ResetForNewRun();
            foreach (var yard in FindObjectsByType<L3_YardDoorExit>(FindObjectsSortMode.None))
                yard?.ResetForNewRun();

            // Reset all interior doors back to L2 initial closed / needsLockpick state
            foreach (var adapter in FindObjectsByType<L3_DoorAdapter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                adapter?.ResetToInitialState();
            }

            // Refill bedroom wardrobe's 4 Hangers so consecutive full runs start with identical L2 hanger budget
            foreach (var sc in FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sc == null || !sc.enabled || sc.UsesSections) continue;
                bool isBedroomWardrobe = sc.gameObject.name == "HidingSpot_Wardrobe"
                    || (sc.transform.parent != null && sc.transform.parent.name.Contains("PlayerRoom"));
                if (!isBedroomWardrobe) continue;
                int cap = sc.Capacity;
                for (int s = 0; s < cap; s++)
                {
                    if (sc.GetSlot(s) == SearchItemType.None)
                    {
                        sc.TryAddItemAt(s, SearchItemType.Hanger);
                    }
                }
            }

            FindFirstObjectByType<L3_WhiteboxHUD>()?.ResetOverlaysForRestart();
            L3_FloorController.ForceRefresh();

            currentObjective = "Escape the house and get to the party";
            onObjectiveUpdated?.Invoke(currentObjective);
        }

        private void MoveToBedroomSpawn()
        {
            L3_FloorController.SetFloor(L3_FloorId.Upstairs);
            if (playerTransform == null || bedroomSpawnPoint == null) return;

            Vector3 spawn = bedroomSpawnPoint.position;
            Vector3 delta = spawn - playerTransform.position;
            if (playerTransform.TryGetComponent(out L3_PlayerAgent agent))
                agent.WarpTo(spawn);
            else
                playerTransform.position = spawn;

            L3_StairTransition.NotifyCinemachineWarp(playerTransform, delta);
            if (mainCamera != null)
                mainCamera.transform.position = new Vector3(spawn.x, spawn.y, mainCamera.transform.position.z);
        }

        private void HandleLevelCleared(L3_ExitId exitId, L3_EndingType ending)
        {
            currentObjective = ending == L3_EndingType.Party
                ? "Ending: Party (you made it!)"
                : "Ending: Miss the Party (out of time)";
            onObjectiveUpdated?.Invoke(currentObjective);
            var rating = coreBridge.GetCompletionRating(ending);
            string breakdown = LevelRatingRules.FormatBreakdown(rating);
            coreBridge?.Notify($"Result: {breakdown} · {(ending == L3_EndingType.Party ? "Party" : "Miss the Party")}");
            onLevelCleared?.Invoke(exitId, ending);

            bool automatedRun = L3_AutoPlaytest.Instance != null && L3_AutoPlaytest.Instance.IsRunning;
            if (!automatedRun) StartCoroutine(PlayEscapeEnding(exitId, ending));
        }

        private IEnumerator PlayEscapeEnding(L3_ExitId exitId, L3_EndingType ending)
        {
            LevelHUDBridge.Instance?.Hud?.SetCutsceneState(true);
            if (playerTransform != null && playerTransform.TryGetComponent(out L3_PlayerAgent agent))
            {
                Vector2 direction = exitId switch
                {
                    L3_ExitId.L3_GarageGate => Vector2.left,
                    L3_ExitId.L3_YardDoor => Vector2.right,
                    _ => Vector2.up
                };
                yield return agent.RunOutOfHouse(direction);
            }

            if (ending == L3_EndingType.Party)
                HouseArrest.HUDUI.MissThePartyScreen.OpenPartyEnding();
            else
                HouseArrest.HUDUI.MissThePartyScreen.Open();
        }
    }
}
