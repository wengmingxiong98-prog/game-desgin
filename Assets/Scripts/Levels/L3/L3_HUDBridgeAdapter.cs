// SWE 305 House Arrest - Level 3
// Feeds Level 3 live state (countdown, objective, chances, notifications, detection flash,
// interaction prompt, hiding state) into the shared team HUD (LevelHUDBridge / HUD.prefab)
// without modifying any shared HUD script or prefab.

using HouseArrest.MenuUI;
using HouseArrest.HUDUI;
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
        private L3_PickpocketWindowScheduler[] _cachedParents;
        private string _lastPrompt = "";
        private string _lastObjective = "";
        private bool _wasChasing;
        private L3_CharacterId? _lastSyncedChar;
        private int _lastSyncedRemaining = -1;
        private int _lastSyncedMax = -1;
        private bool? _lastSyncedTraitAvail;

        private void Awake()
        {
            _hudBridge = GetComponent<LevelHUDBridge>();
            _coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            _levelController = FindFirstObjectByType<L3_LevelController>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _cachedParents = FindObjectsByType<L3_PickpocketWindowScheduler>(FindObjectsSortMode.None);

            if (_hudBridge != null)
            {
                _hudBridge.Countdown = () => _coreBridge != null ? (double?)Mathf.Max(0f, _coreBridge.RemainingPartySeconds) : null;
                _hudBridge.IsPlayerHidden = () => _playerAgent != null && _playerAgent.IsHidden;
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

        private void LateUpdate()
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

            // Chase detection flash (use cached parent array to avoid per-frame scene scans)
            bool chasingNow = false;
            if (_cachedParents != null)
            {
                for (int i = 0; i < _cachedParents.Length; i++)
                {
                    var p = _cachedParents[i];
                    if (p != null && p.enabled && p.IsChasingOrAlert)
                    {
                        chasingNow = true;
                        break;
                    }
                }
            }
            if (chasingNow && !_wasChasing)
            {
                _hudBridge.PlayDetected();
            }
            _wasChasing = chasingNow;

            // Hiding, character portrait/chances/trait & interaction prompt sync onto shared HUDController
            var hud = _hudBridge.Hud;
            if (hud != null)
            {
                if (_coreBridge != null && _coreBridge.RemainingPartySeconds <= 0f && hud.countdown != null)
                {
                    hud.countdown.text = "Miss the Party";
                }
                if (_coreBridge != null)
                {
                    L3_CharacterId activeChar = _coreBridge.ActiveCharacter;
                    string wantId = activeChar.ToString().ToLowerInvariant();
                    bool charMismatch = hud.DisplayedCharacter == null
                        || !string.Equals(hud.DisplayedCharacter.id, wantId, System.StringComparison.OrdinalIgnoreCase);

                    if (charMismatch || !_lastSyncedChar.HasValue || _lastSyncedChar.Value != activeChar)
                    {
                        _lastSyncedChar = activeChar;
                        if (hud.characters != null)
                        {
                            for (int i = 0; i < hud.characters.Length; i++)
                            {
                                var c = hud.characters[i];
                                if (c != null && string.Equals(c.id, wantId, System.StringComparison.OrdinalIgnoreCase))
                                {
                                    GameSession.selectedCharacter = c;
                                    hud.UpdateCharacterDisplay(c);
                                    _lastSyncedTraitAvail = null; // force trait label refresh after character swap
                                    break;
                                }
                            }
                        }
                    }

                    bool traitAvail = activeChar != L3_CharacterId.Alex || _coreBridge.CanUseFreeBasicLockTrait();
                    if (!_lastSyncedTraitAvail.HasValue || _lastSyncedTraitAvail.Value != traitAvail)
                    {
                        _lastSyncedTraitAvail = traitAvail;
                        hud.UpdateTraitState(traitAvail);
                    }

                    int rem = _coreBridge.RemainingChances;
                    int max = _coreBridge.MaxChances;
                    if (hud.RemainingStrikes != rem || hud.MaximumStrikes != max || rem != _lastSyncedRemaining || max != _lastSyncedMax)
                    {
                        _lastSyncedRemaining = rem;
                        _lastSyncedMax = max;
                        hud.UpdateStrikeDisplay(rem, max);
                    }
                }

                if (_playerAgent != null)
                {
                    string prompt = _playerAgent.CurrentPrompt ?? "";
                    if (prompt != _lastPrompt)
                    {
                        _lastPrompt = prompt;
                        if (string.IsNullOrWhiteSpace(prompt)) hud.HideInteractionPrompt();
                        else
                        {
                            bool usesF = prompt.StartsWith("[F] ");
                            var key = hud.interactionPrompt?.transform.Find("Key_Text")?.GetComponent<UnityEngine.UI.Text>();
                            if (key != null) key.text = usesF ? "F" : "E";
                            hud.ShowInteractionPrompt(usesF || prompt.StartsWith("[E] ") ? prompt.Substring(4) : prompt);
                        }
                    }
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
            var hud = _hudBridge?.Hud;
            if (hud == null || _coreBridge == null) return;
            int remaining = _coreBridge.RemainingChances;
            hud.UpdateStrikeDisplay(remaining, _coreBridge.MaxChances);
            hud.PlayDetectionEffect();
            hud.PlayStrikeLostEffect(remaining);
            var runner = L3_AutoPlaytest.Instance;
            if (isFinal && (runner == null || !runner.IsRunning || runner.IsFailurePreview))
                GameOverScreen.OpenFor(gameObject.scene);
        }
    }
}
