// SWE 305 House Arrest - Level 3
// Single integration bridge between L3 scripts and shared Core (HouseArrest).
// Currently runs in standalone whitebox mode so L3 can be compiled & playtested immediately.
// When Core is merged into main, wire the methods in this ONE file to:
//   HouseArrest.Inventory, HouseArrest.SafeBox, HouseArrest.CharacterTraitSystem,
//   HouseArrest.GameEvents, HouseArrest.LevelManager, HouseArrest.GameSession.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_CoreBridge : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private L3_LevelConfig config;

        [Header("Standalone Whitebox State (Used until Core merges)")]
        [SerializeField] private L3_CharacterId activeCharacter = L3_CharacterId.Alex;

        // Stackable inventory: same item stacks in one slot; clues/textbook take 0 slots.
        private readonly Dictionary<L3_ItemId, int> _inventory = new();
        private readonly Dictionary<L3_ItemId, int> _safeBox = new();
        private readonly Dictionary<L3_ItemId, int> _confiscatedSafe = new();
        private readonly HashSet<string> _flags = new();

        private int _remainingChances;
        private int _alexMischiefChargesRemaining;
        private float _remainingPartySeconds;
        private float _captureGraceUntil;
        private bool _levelCleared;

        public L3_LevelConfig Config => config;
        public L3_CharacterId ActiveCharacter => activeCharacter;
        public int RemainingChances => _remainingChances;
        public int MaxChances => activeCharacter == L3_CharacterId.Leo ? GetConfig().leoChances : GetConfig().baseChances;
        public int MaxInventorySlots => activeCharacter == L3_CharacterId.Nina ? GetConfig().ninaInventorySlots : GetConfig().baseInventorySlots;
        public int MaxSafeBoxSlots => activeCharacter == L3_CharacterId.Nina ? GetConfig().ninaSafeBoxSlots : GetConfig().baseSafeBoxSlots;
        public int AlexMischiefChargesRemaining => _alexMischiefChargesRemaining;
        public float RemainingPartySeconds => _remainingPartySeconds;
        public bool IsLevelCleared => _levelCleared;

        public IReadOnlyDictionary<L3_ItemId, int> InventorySnapshot => _inventory;
        public IReadOnlyDictionary<L3_ItemId, int> SafeBoxSnapshot => _safeBox;
        public IReadOnlyDictionary<L3_ItemId, int> ConfiscatedSnapshot => _confiscatedSafe;

        // Events (mirror GameEvents; subscribe in OnEnable, unsubscribe in OnDisable)
        public event Action<string> OnToastMessage;
        public event Action<string, Vector2> OnAlertTriggered;
        public event Action<string, bool> OnPlayerCaught; // (reason, isFinalCapture)
        public event Action<L3_ExitId, L3_EndingType> OnLevelCleared;
        public event Action<string> OnFlagChanged;
        public event Action OnInventoryChanged;
        public event Action<L3_CharacterId> OnCharacterChanged;

        private void Awake()
        {
            InitializeSessionState();
        }

        private void Update()
        {
            if (!_levelCleared && _remainingPartySeconds > 0f)
            {
                _remainingPartySeconds = Mathf.Max(0f, _remainingPartySeconds - Time.deltaTime);
            }
        }

        public L3_LevelConfig GetConfig()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<L3_LevelConfig>();
            }
            return config;
        }

        public void SetConfig(L3_LevelConfig levelConfig)
        {
            config = levelConfig;
            InitializeSessionState();
        }

        public void InitializeSessionState()
        {
            var cfg = GetConfig();
            _remainingChances = MaxChances;
            _alexMischiefChargesRemaining = activeCharacter == L3_CharacterId.Alex ? 1 : 0;
            _remainingPartySeconds = cfg.partyTimeLimitSeconds;
            _levelCleared = false;
            OnInventoryChanged?.Invoke();
        }

        public void ResetAllForRestart()
        {
            _inventory.Clear();
            _safeBox.Clear();
            _confiscatedSafe.Clear();
            _flags.Clear();
            InitializeSessionState();
            Notify("已重置 L3 关卡状态，重新开始挑战！");
        }

        public void SwitchCharacterForTesting(L3_CharacterId character)
        {
            activeCharacter = character;
            _remainingChances = MaxChances;
            _alexMischiefChargesRemaining = activeCharacter == L3_CharacterId.Alex ? 1 : 0;
            Notify($"已切换测试角色：{character}（机会 {MaxChances} / 背包 {MaxInventorySlots} / 安全箱 {MaxSafeBoxSlots}）");
            OnCharacterChanged?.Invoke(character);
            OnInventoryChanged?.Invoke();
        }

        #region Character Trait Queries (Never write `if (character == ...)` inside L3 gameplay scripts!)

        public bool IsImmuneToAliceAndDoge()
        {
            // Core integration: return CharacterTraitSystem.IsImmuneToAliceAndDoge();
            return activeCharacter == L3_CharacterId.Mia;
        }

        public bool CanUseFreeBasicLockTrait()
        {
            // Core integration: return CharacterTraitSystem.CanUseMischiefUnlock();
            return activeCharacter == L3_CharacterId.Alex && _alexMischiefChargesRemaining > 0;
        }

        public bool ConsumeFreeBasicLockTrait()
        {
            if (!CanUseFreeBasicLockTrait()) return false;
            _alexMischiefChargesRemaining--;
            Notify("发动【小捣蛋】特性：免道具打开基础锁！（本关剩余次数：0）");
            return true;
        }

        #endregion

        #region Inventory & SafeBox

        public int UsedInventorySlots
        {
            get
            {
                int used = 0;
                foreach (var kv in _inventory)
                {
                    if (kv.Value > 0 && !L3_Constants.IsZeroSlotNonConfiscatable(kv.Key))
                        used++;
                }
                return used;
            }
        }

        public int UsedSafeBoxSlots
        {
            get
            {
                int used = 0;
                foreach (var kv in _safeBox)
                {
                    if (kv.Value > 0) used++;
                }
                return used;
            }
        }

        public bool HasItem(L3_ItemId item)
        {
            return item != L3_ItemId.None && _inventory.TryGetValue(item, out int count) && count > 0;
        }

        public bool TryAddItem(L3_ItemId item, int amount = 1)
        {
            if (item == L3_ItemId.None || amount <= 0) return false;

            bool zeroSlot = L3_Constants.IsZeroSlotNonConfiscatable(item);
            bool alreadyHasStack = _inventory.TryGetValue(item, out int current) && current > 0;

            if (!zeroSlot && !alreadyHasStack && UsedInventorySlots >= MaxInventorySlots)
            {
                Notify($"背包已满（{UsedInventorySlots}/{MaxInventorySlots}），请先存入床底安全箱！");
                return false;
            }

            _inventory[item] = current + amount;
            Notify($"获得道具：{L3_Constants.GetItemDisplayName(item)}");
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool ConsumeItem(L3_ItemId item, int amount = 1)
        {
            if (!HasItem(item) || _inventory[item] < amount) return false;
            _inventory[item] -= amount;
            if (_inventory[item] <= 0) _inventory.Remove(item);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryStoreInSafeBox(L3_ItemId item)
        {
            if (!HasItem(item) || L3_Constants.IsZeroSlotNonConfiscatable(item)) return false;

            bool alreadyInSafe = _safeBox.TryGetValue(item, out int count) && count > 0;
            if (!alreadyInSafe && UsedSafeBoxSlots >= MaxSafeBoxSlots)
            {
                Notify($"床底安全箱已满（{UsedSafeBoxSlots}/{MaxSafeBoxSlots}）！");
                return false;
            }

            ConsumeItem(item, 1);
            _safeBox[item] = count + 1;
            Notify($"已存入安全箱：{L3_Constants.GetItemDisplayName(item)}");
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryWithdrawFromSafeBox(L3_ItemId item)
        {
            if (!_safeBox.TryGetValue(item, out int count) || count <= 0) return false;
            if (!TryAddItem(item, 1)) return false;

            _safeBox[item] = count - 1;
            if (_safeBox[item] <= 0) _safeBox.Remove(item);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public int RetrieveAllConfiscatedItems()
        {
            if (_confiscatedSafe.Count == 0) return 0;

            int recovered = 0;
            var items = new List<L3_ItemId>(_confiscatedSafe.Keys);
            foreach (var item in items)
            {
                int count = _confiscatedSafe[item];
                if (TryAddItem(item, count))
                {
                    _confiscatedSafe.Remove(item);
                    recovered += count;
                }
            }
            OnInventoryChanged?.Invoke();
            return recovered;
        }

        #endregion

        #region Flags, Alerts, Capture & Exit

        public bool GetFlag(string flagKey) => _flags.Contains(flagKey);

        public void SetFlag(string flagKey, bool value = true)
        {
            bool changed = value ? _flags.Add(flagKey) : _flags.Remove(flagKey);
            if (changed)
            {
                OnFlagChanged?.Invoke(flagKey);
            }
        }

        public void Notify(string message)
        {
            Debug.Log($"[HouseArrest.L3] {message}");
            OnToastMessage?.Invoke(message);
        }

        public void TriggerAlert(string source, Vector2 worldPosition)
        {
            Notify($"警报：{source} 发现了异常！");
            OnAlertTriggered?.Invoke(source, worldPosition);
        }

        public void TriggerCaught(string reason)
        {
            if (_levelCleared || Time.time < _captureGraceUntil) return;
            _captureGraceUntil = Time.time + 1.5f;

            _remainingChances = Mathf.Max(0, _remainingChances - 1);
            ConfiscateCarriedItems();

            bool isFinal = _remainingChances <= 0;
            Notify(isFinal
                ? $"被抓住了（{reason}）！机会耗尽，触发 {L3_Constants.CutsceneCaughtFinal} 重开本关。"
                : $"被抓住了（{reason}）！剩余机会：{_remainingChances}/{MaxChances}（安全箱与已开锁保留）。");

            OnPlayerCaught?.Invoke(reason, isFinal);
        }

        public void CompleteExit(L3_ExitId exitId)
        {
            if (_levelCleared) return;
            _levelCleared = true;

            L3_EndingType ending = _remainingPartySeconds > 0f
                ? L3_EndingType.Party
                : L3_EndingType.MissTheParty;

            string endingLabel = ending == L3_EndingType.Party
                ? "Party（准时赶上 Sam 的派对！）"
                : "Miss the Party（派对已经结束了…）";

            Notify($"通过出口【{exitId}】成功逃出！触发 {L3_Constants.CutsceneRunToParty} → 结局：{endingLabel}");
            OnLevelCleared?.Invoke(exitId, ending);
        }

        private void ConfiscateCarriedItems()
        {
            var toConfiscate = new List<L3_ItemId>();
            foreach (var kv in _inventory)
            {
                if (kv.Value > 0 && !L3_Constants.IsZeroSlotNonConfiscatable(kv.Key))
                {
                    toConfiscate.Add(kv.Key);
                }
            }

            bool moveToSafe = GetConfig().keepConfiscatedSafe;
            foreach (var item in toConfiscate)
            {
                int count = _inventory[item];
                _inventory.Remove(item);
                if (moveToSafe)
                {
                    _confiscatedSafe.TryGetValue(item, out int existing);
                    _confiscatedSafe[item] = existing + count;
                }
            }

            OnInventoryChanged?.Invoke();
        }

        #endregion
    }
}
