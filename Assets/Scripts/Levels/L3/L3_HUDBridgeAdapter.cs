// SWE 305 House Arrest - Level 3
// Feeds Level 3 live state (countdown, objective, chances, notifications, detection flash,
// interaction prompt, hiding state) into the shared team HUD (LevelHUDBridge / HUD.prefab)
// without modifying any shared HUD script or prefab.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(LevelHUDBridge))]
    public sealed class L3_HUDBridgeAdapter : MonoBehaviour
    {
        private LevelHUDBridge _hudBridge;
        private L3_CoreBridge _coreBridge;
        private L3_LevelController _levelController;
        private L3_PlayerAgent _playerAgent;
        private string _lastPrompt = "";
        private string _lastObjective = "";
        private bool _wasChasing;

        private void Awake()
        {
            _hudBridge = GetComponent<LevelHUDBridge>();
            _coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            _levelController = FindFirstObjectByType<L3_LevelController>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();

            if (_hudBridge != null)
            {
                _hudBridge.Countdown = () => _coreBridge != null ? (double?)Mathf.Max(0f, _coreBridge.RemainingPartySeconds) : null;
            }
        }

        private void OnEnable()
        {
            if (_coreBridge == null) _coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_coreBridge != null)
            {
                _coreBridge.OnToastMessage += HandleToast;
                _coreBridge.OnAlertTriggered += HandleAlert;
                _coreBridge.OnPlayerCaught += HandleCaught;
            }
        }

        private void OnDisable()
        {
            if (_coreBridge != null)
            {
                _coreBridge.OnToastMessage -= HandleToast;
                _coreBridge.OnAlertTriggered -= HandleAlert;
                _coreBridge.OnPlayerCaught -= HandleCaught;
            }
        }

        private void Update()
        {
            if (_hudBridge == null || !LevelHUDBridge.IsActive) return;
            if (_coreBridge == null) _coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_levelController == null) _levelController = FindFirstObjectByType<L3_LevelController>();
            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();

            // Objective sync
            string obj = _levelController != null ? _levelController.CurrentObjective : "逃出家门，冲向派对";
            if (L3_FloorController.Instance != null)
            {
                string floorTag = L3_FloorController.CurrentFloor == L3_FloorId.Downstairs ? "[1F] " : "[2F] ";
                obj = floorTag + obj;
            }
            if (obj != _lastObjective)
            {
                _lastObjective = obj;
                _hudBridge.SetObjective(obj);
            }

            // Chase detection flash
            bool chasingNow = false;
            foreach (var p in FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None))
            {
                if (p != null && p.enabled && p.IsChasingOrAlert)
                {
                    chasingNow = true;
                    break;
                }
            }
            if (chasingNow && !_wasChasing)
            {
                _hudBridge.PlayDetected();
            }
            _wasChasing = chasingNow;

            // Hiding & interaction prompt sync onto shared HUDController
            var hud = _hudBridge.Hud;
            if (hud != null && _playerAgent != null)
            {
                if (_playerAgent.IsHidden)
                {
                    hud.SetHidingState(true);
                }

                string prompt = _playerAgent.CurrentPrompt ?? "";
                if (prompt != _lastPrompt)
                {
                    _lastPrompt = prompt;
                    if (string.IsNullOrWhiteSpace(prompt)) hud.HideInteractionPrompt();
                    else hud.ShowInteractionPrompt(prompt);
                }
            }
        }

        private void HandleToast(string msg)
        {
            _hudBridge?.Notify(msg, 3f);
        }

        private void HandleAlert(string source, Vector2 pos)
        {
            _hudBridge?.PlayDetected();
        }

        private void HandleCaught(string reason, bool isFinal)
        {
            // During automated verification, keep test in-scene without opening Game Over scene
            if (L3_AutoPlaytest.Instance != null && L3_AutoPlaytest.Instance.IsRunning) return;
            _hudBridge?.PlayDetected();
            _hudBridge?.LoseChance();
        }
    }
}
