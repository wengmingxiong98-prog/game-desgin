// SWE 305 House Arrest - Level 3
// Single integration bridge between L3 scripts and shared Core (HouseArrest).
// Currently runs in standalone whitebox mode so L3 can be compiled & playtested immediately.
// When Core is merged into main, wire the methods in this ONE file to:
//   HouseArrest.Inventory, HouseArrest.SafeBox, HouseArrest.CharacterTraitSystem,
//   HouseArrest.GameEvents, HouseArrest.LevelManager, HouseArrest.GameSession.

using System;
using System.Collections.Generic;
using HouseArrest.MenuUI;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_CoreBridge : MonoBehaviour, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(activeCharacter), ref activeCharacter);
            d.Field(nameof(_remainingChances), ref _remainingChances);
            d.Field(nameof(_alexMischiefChargesRemaining), ref _alexMischiefChargesRemaining);
            d.Field(nameof(_remainingPartySeconds), ref _remainingPartySeconds);
            d.Clock(nameof(_captureGraceUntil), ref _captureGraceUntil);
            d.Field(nameof(_pendingUpstairsAlert), ref _pendingUpstairsAlert);
            d.Clock(nameof(_upstairsAlertExpires), ref _upstairsAlertExpires);
            d.Items(nameof(_inventory), _inventory);
            d.Items(nameof(_safeBox), _safeBox);
            d.Items(nameof(_confiscatedSafe), _confiscatedSafe);
            var flags = new List<string>(_flags);
            d.Field("flags", ref flags);
            if (!d.reading) return;
            _flags.Clear();
            _flags.UnionWith(flags);
            foreach (var flag in flags) OnFlagChanged?.Invoke(flag);
        }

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
        private CharacterData _runtimeTestCharacterData;
        private string _pendingUpstairsAlert;
        private float _upstairsAlertExpires;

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
        internal L3_PickpocketWindowScheduler CapturingParent { get; set; }

        public event Action<string> OnToastMessage;
        public event Action<string, Vector2> OnAlertTriggered;
        public event Action<string, bool> OnPlayerCaught; // (reason, isFinalCapture)
        public event Action<L3_ExitId, L3_EndingType> OnLevelCleared;
        public event Action<string> OnFlagChanged;
        public event Action OnInventoryChanged;
        public event Action<L3_CharacterId> OnCharacterChanged;

        private void Awake()
        {
            SyncCharacterFromMenuSession();
            InitializeSessionState();
        }

        private void OnEnable() => L3_FloorController.OnFloorChanged += HandleFloorChanged;

        private void OnDisable() => L3_FloorController.OnFloorChanged -= HandleFloorChanged;

        private void SyncCharacterFromMenuSession()
        {
            if (GameSession.selectedCharacter == null || string.IsNullOrEmpty(GameSession.selectedCharacter.id))
                return;

            string id = GameSession.selectedCharacter.id.Trim().ToLowerInvariant();
            activeCharacter = id switch
            {
                "leo" => L3_CharacterId.Leo,
                "mia" => L3_CharacterId.Mia,
                "nina" => L3_CharacterId.Nina,
                _ => L3_CharacterId.Alex
            };
            OnCharacterChanged?.Invoke(activeCharacter);
        }

        private void Update()
        {
            if (!_levelCleared && _remainingChances > 0 && _remainingPartySeconds > 0f)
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
            _remainingPartySeconds = Mathf.Max(0f, cfg.partyTimeLimitSeconds);
            _levelCleared = false;
            _pendingUpstairsAlert = null;
            OnInventoryChanged?.Invoke();
        }

        public void ResetAllForRestart()
        {
            _inventory.Clear();
            _safeBox.Clear();
            _confiscatedSafe.Clear();
            _flags.Clear();
            ClearSharedBackpack(includeTextbook: true);
            _captureGraceUntil = -10f;
            SearchUIState.InteractionBlocked = false;
            InitializeSessionState();
            Notify("Level 3 reset. Try again!");
        }

        public void SwitchCharacterForTesting(L3_CharacterId character)
        {
            activeCharacter = character;
            _remainingChances = MaxChances;
            _alexMischiefChargesRemaining = activeCharacter == L3_CharacterId.Alex ? 1 : 0;

            // Before shrinking from Nina (6 slots) to a 4-slot character, rescue overflow slots 4..5 into _inventory
            if (PlayerBackpack.Instance != null && character != L3_CharacterId.Nina && PlayerBackpack.Instance.Capacity > GetConfig().baseInventorySlots)
            {
                int cap = PlayerBackpack.Instance.Capacity;
                for (int i = GetConfig().baseInventorySlots; i < cap; i++)
                {
                    if (PlayerBackpack.Instance.TryRemoveAt(i, out SearchItemType overflow) && TryMapFromSearchItem(overflow, out var l3Overflow))
                    {
                        _inventory.TryGetValue(l3Overflow, out int c);
                        _inventory[l3Overflow] = c + 1;
                    }
                }
            }

            // Sync with shared GameSession / CharacterRules so PlayerBackpack & SearchHud update (e.g. Nina 6 slots)
            if (_runtimeTestCharacterData == null)
            {
                _runtimeTestCharacterData = ScriptableObject.CreateInstance<CharacterData>();
            }
            _runtimeTestCharacterData.id = character.ToString().ToLowerInvariant();
            _runtimeTestCharacterData.displayName = character.ToString();
            GameSession.selectedCharacter = _runtimeTestCharacterData;
            if (PlayerBackpack.Instance != null)
            {
                PlayerBackpack.Instance.RefreshCapacity();
            }

            Notify($"Test character: {character} (Chances {MaxChances} / Bag {MaxInventorySlots} / Safe {MaxSafeBoxSlots})");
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
            Notify("Lock Trick used: basic lock opened for free! (0 left)");
            return true;
        }

        #endregion

        #region Inventory & SafeBox (Bridged with Shared PlayerBackpack)

        public static bool TryMapToSearchItem(L3_ItemId item, out SearchItemType searchType)
        {
            switch (item)
            {
                case L3_ItemId.Hanger: searchType = SearchItemType.Hanger; return true;
                case L3_ItemId.BasicLockpick: searchType = SearchItemType.Lockpick; return true;
                case L3_ItemId.Screwdriver: searchType = SearchItemType.Screwdriver; return true;
                case L3_ItemId.Crowbar: searchType = SearchItemType.Crowbar; return true;
                case L3_ItemId.Key1: searchType = SearchItemType.KeyBlue; return true;
                case L3_ItemId.Key2: searchType = SearchItemType.KeyRed; return true;
                case L3_ItemId.MomBackupKey: searchType = SearchItemType.KeyYellow; return true;
                case L3_ItemId.Snack: searchType = SearchItemType.Snack; return true;
                case L3_ItemId.Cake: searchType = SearchItemType.Cake; return true;
                case L3_ItemId.PremiumSausage: searchType = SearchItemType.Sausage; return true;
                case L3_ItemId.Sock: searchType = SearchItemType.Sock; return true;
                case L3_ItemId.Textbook: searchType = SearchItemType.Textbook; return true;
                case L3_ItemId.Bedsheet: searchType = SearchItemType.Bedsheet; return true;
                case L3_ItemId.BedsheetRope: searchType = SearchItemType.BedsheetRope; return true;
                case L3_ItemId.ReinforcedLockpickKit: searchType = SearchItemType.LockpickKit; return true;
                case L3_ItemId.YardKey: searchType = SearchItemType.YardKey; return true;
                case L3_ItemId.GarageRemote: searchType = SearchItemType.GarageRemote; return true;
                default: searchType = SearchItemType.None; return false;
            }
        }

        public int UsedInventorySlots
        {
            get
            {
                int used = PlayerBackpack.Instance != null ? PlayerBackpack.Instance.UsedSlots : 0;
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
                    if (kv.Value > 0) used += kv.Value;
                }
                return used;
            }
        }

        public bool HasItem(L3_ItemId item)
        {
            if (item == L3_ItemId.None) return false;
            if (PlayerBackpack.Instance != null && TryMapToSearchItem(item, out var st) && PlayerBackpack.Instance.CountOf(st) > 0)
                return true;
            return _inventory.TryGetValue(item, out int count) && count > 0;
        }

        public bool TryAddItem(L3_ItemId item, int amount = 1)
        {
            if (item == L3_ItemId.None || amount <= 0) return false;

            bool zeroSlot = L3_Constants.IsZeroSlotNonConfiscatable(item);

            // Route shared items directly into PlayerBackpack so they appear in SearchHud & Tab/B Backpack UI
            if (PlayerBackpack.Instance != null && TryMapToSearchItem(item, out var st))
            {
                // Enforce unified capacity across both PlayerBackpack AND L3-only items (e.g. GarageRemote)
                int freeUnified = zeroSlot ? amount : Mathf.Max(0, MaxInventorySlots - UsedInventorySlots);
                var backpack = PlayerBackpack.Instance;
                if (amount > freeUnified || amount > backpack.Capacity - backpack.UsedSlots)
                {
                    string fullMsg = $"Backpack full ({UsedInventorySlots}/{MaxInventorySlots}). Use the Safe Box first!";
                    backpack.ShowMessage(fullMsg);
                    Notify(fullMsg);
                    return false;
                }

                for (int i = 0; i < amount; i++) backpack.TryAddItem(st);
                string gainMsg = $"Got: {L3_Constants.GetItemDisplayName(item)}";
                backpack.ShowMessage(gainMsg);
                Notify(gainMsg);
                OnInventoryChanged?.Invoke();
                return true;
            }

            // L3-exclusive items (clues taking 0 slots, GarageRemote, etc.)
            bool alreadyHasStack = _inventory.TryGetValue(item, out int current) && current > 0;

            if (!zeroSlot && !alreadyHasStack && UsedInventorySlots >= MaxInventorySlots)
            {
                Notify($"Backpack full ({UsedInventorySlots}/{MaxInventorySlots}). Use the Safe Box under the bed!");
                return false;
            }

            _inventory[item] = current + amount;
            ItemPickupAudio.Play();
            Notify($"Got: {L3_Constants.GetItemDisplayName(item)}");
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool ConsumeItem(L3_ItemId item, int amount = 1)
        {
            if (item == L3_ItemId.None || amount <= 0) return false;

            if (PlayerBackpack.Instance != null && TryMapToSearchItem(item, out var st) && PlayerBackpack.Instance.CountOf(st) >= amount)
            {
                int removed = 0;
                int cap = PlayerBackpack.Instance.Capacity;
                for (int i = 0; i < cap && removed < amount; i++)
                {
                    if (PlayerBackpack.Instance.GetSlot(i) == st && PlayerBackpack.Instance.TryRemoveAt(i, out _))
                    {
                        removed++;
                    }
                }
                OnInventoryChanged?.Invoke();
                return removed == amount;
            }

            if (!_inventory.TryGetValue(item, out int count) || count < amount) return false;
            _inventory[item] = count - amount;
            if (_inventory[item] <= 0) _inventory.Remove(item);
            OnInventoryChanged?.Invoke();
            return true;
        }

        private void ClearSharedBackpack(bool includeTextbook)
        {
            var bp = PlayerBackpack.Instance;
            if (bp == null) return;
            bool moveToSafe = !includeTextbook && GetConfig().keepConfiscatedSafe;

            int cap = bp.Capacity;
            for (int i = 0; i < cap; i++)
            {
                SearchItemType st = bp.GetSlot(i);
                if (st == SearchItemType.None) continue;
                if (!includeTextbook && st == SearchItemType.Textbook) continue;

                if (bp.TryRemoveAt(i, out SearchItemType removed) && moveToSafe && TryMapFromSearchItem(removed, out var l3Item))
                {
                    _confiscatedSafe.TryGetValue(l3Item, out int existing);
                    _confiscatedSafe[l3Item] = existing + 1;
                }
            }
        }

        private static bool TryMapFromSearchItem(SearchItemType st, out L3_ItemId item)
        {
            switch (st)
            {
                case SearchItemType.Hanger: item = L3_ItemId.Hanger; return true;
                case SearchItemType.Lockpick: item = L3_ItemId.BasicLockpick; return true;
                case SearchItemType.Screwdriver: item = L3_ItemId.Screwdriver; return true;
                case SearchItemType.Crowbar: item = L3_ItemId.Crowbar; return true;
                case SearchItemType.KeyBlue: item = L3_ItemId.Key1; return true;
                case SearchItemType.KeyRed: item = L3_ItemId.Key2; return true;
                case SearchItemType.KeyYellow: item = L3_ItemId.MomBackupKey; return true;
                case SearchItemType.Snack: item = L3_ItemId.Snack; return true;
                case SearchItemType.Cake: item = L3_ItemId.Cake; return true;
                case SearchItemType.Sausage: item = L3_ItemId.PremiumSausage; return true;
                case SearchItemType.Sock: item = L3_ItemId.Sock; return true;
                case SearchItemType.Textbook: item = L3_ItemId.Textbook; return true;
                case SearchItemType.Bedsheet: item = L3_ItemId.Bedsheet; return true;
                case SearchItemType.BedsheetRope: item = L3_ItemId.BedsheetRope; return true;
                case SearchItemType.LockpickKit: item = L3_ItemId.ReinforcedLockpickKit; return true;
                case SearchItemType.YardKey: item = L3_ItemId.YardKey; return true;
                case SearchItemType.GarageRemote: item = L3_ItemId.GarageRemote; return true;
                default: item = L3_ItemId.None; return false;
            }
        }

        public List<L3_ItemId> GetAllCarriedStorableItems()
        {
            var result = new List<L3_ItemId>();
            if (PlayerBackpack.Instance != null)
            {
                int cap = PlayerBackpack.Instance.Capacity;
                for (int i = 0; i < cap; i++)
                {
                    var st = PlayerBackpack.Instance.GetSlot(i);
                    if (st != SearchItemType.None && st != SearchItemType.Textbook && TryMapFromSearchItem(st, out var l3Id) && !result.Contains(l3Id))
                        result.Add(l3Id);
                }
            }
            foreach (var kv in _inventory)
            {
                if (kv.Value > 0 && !L3_Constants.IsZeroSlotNonConfiscatable(kv.Key) && !result.Contains(kv.Key))
                    result.Add(kv.Key);
            }
            return result;
        }

        public bool TryStoreInSafeBox(L3_ItemId item)
        {
            if (!HasItem(item) || L3_Constants.IsZeroSlotNonConfiscatable(item)) return false;

            if (UsedSafeBoxSlots >= MaxSafeBoxSlots)
            {
                Notify($"Safe Box is full ({UsedSafeBoxSlots}/{MaxSafeBoxSlots})!");
                return false;
            }

            if (!ConsumeItem(item, 1)) return false;
            _safeBox.TryGetValue(item, out int count);
            _safeBox[item] = count + 1;
            Notify($"Stored in Safe Box: {L3_Constants.GetItemDisplayName(item)}");
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>Copies the L3 safe-box contents into a shared SearchContainer (one item per slot).</summary>
        public void LoadSafeBoxInto(SearchContainer container)
        {
            if (container == null) return;
            for (int s = 0; s < container.SectionCount; s++)
            {
                int cap = container.GetSectionCapacity(s);
                for (int i = 0; i < cap; i++)
                    container.TryRemoveAt(s, i, out _);
            }

            int section = 0;
            foreach (var kv in _safeBox)
            {
                if (kv.Value <= 0) continue;
                if (!TryMapToSearchItem(kv.Key, out SearchItemType st)) continue;
                for (int n = 0; n < kv.Value; n++)
                    if (!container.TryAddItem(section, st)) break;
            }
        }

        /// <summary>Rebuilds the L3 safe-box contents from a shared SearchContainer's first section.</summary>
        public void SyncSafeBoxFrom(SearchContainer container, int section = 0)
        {
            _safeBox.Clear();
            if (container != null)
            {
                int cap = container.GetSectionCapacity(section);
                for (int i = 0; i < cap; i++)
                {
                    SearchItemType st = container.GetSlot(section, i);
                    if (st == SearchItemType.None) continue;
                    if (!TryMapFromSearchItem(st, out L3_ItemId id)) continue;
                    if (L3_Constants.IsZeroSlotNonConfiscatable(id)) continue;
                    _safeBox.TryGetValue(id, out int count);
                    _safeBox[id] = count + 1;
                }
            }
            OnInventoryChanged?.Invoke();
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
                int remaining = _confiscatedSafe[item];
                while (remaining > 0 && TryAddItem(item, 1))
                {
                    remaining--;
                    recovered++;
                }

                if (remaining <= 0) _confiscatedSafe.Remove(item);
                else _confiscatedSafe[item] = remaining;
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
            // F1 test mode: NPC aggro off.
            if (GameTestMode.NpcAggroDisabled) return;
            Notify($"Alert! {source}");
            if (L3_FloorController.Instance != null && L3_FloorController.CurrentFloor == L3_FloorId.Upstairs)
            {
                _pendingUpstairsAlert = source;
                _upstairsAlertExpires = Time.time + 12f;
            }
            OnAlertTriggered?.Invoke(source, worldPosition);
        }

        private void HandleFloorChanged(L3_FloorId floor)
        {
            if (floor != L3_FloorId.Downstairs || _pendingUpstairsAlert == null) return;
            string source = _pendingUpstairsAlert;
            _pendingUpstairsAlert = null;
            if (Time.time > _upstairsAlertExpires || _levelCleared) return;

            foreach (var trigger in FindObjectsByType<L3_FloorTrigger>(FindObjectsSortMode.None))
            {
                if (!trigger.IsDownstairsEntrance) continue;
                OnAlertTriggered?.Invoke(source, trigger.Center);
                break;
            }
        }

        public void TriggerCaught(string reason)
        {
            // F1 test mode: NPC aggro off.
            if (GameTestMode.NpcAggroDisabled) return;
            if (_levelCleared || _remainingChances <= 0 || Time.time < _captureGraceUntil) return;
            _captureGraceUntil = Time.time + 1.5f;
            _pendingUpstairsAlert = null;

            _remainingChances = Mathf.Max(0, _remainingChances - 1);
            ConfiscateCarriedItems();

            bool isFinal = _remainingChances <= 0;
            Notify(isFinal
                ? $"{reason}! No chances left."
                : $"{reason}! Chances: {_remainingChances}/{MaxChances}. Safe Box and opened locks are kept.");

            OnPlayerCaught?.Invoke(reason, isFinal);
        }

        /// <summary>
        /// Full L3 rating breakdown using LevelRatingRules: collectibles (3), capture record from
        /// Chances lost, and time against the L3 12:00 set time. Missing the party (time out)
        /// gives 0 time points. Total 0–9 is converted to the 3-star rating.
        /// </summary>
        public LevelRatingRules.Result GetCompletionRating(L3_EndingType ending)
        {
            var cfg = GetConfig();
            float limit = Mathf.Max(0.01f, cfg.partyTimeLimitSeconds);
            float elapsed = Mathf.Clamp(limit - _remainingPartySeconds, 0f, limit);
            bool timedOut = ending == L3_EndingType.MissTheParty;
            int collectibles = CollectibleTracker.Count(SearchItemType.Textbook);
            int captures = Mathf.Max(0, MaxChances - _remainingChances);
            return LevelRatingRules.Evaluate(3, collectibles, captures, elapsed, limit, timedOut);
        }

        public int GetCompletionStars(L3_EndingType ending) => GetCompletionRating(ending).Stars;

        public void CompleteExit(L3_ExitId exitId)
        {
            if (_levelCleared) return;
            _levelCleared = true;
            LevelSuccessAudio.Play();
            SearchUIState.InteractionBlocked = true;

            L3_EndingType ending = _remainingPartySeconds > 0f
                ? L3_EndingType.Party
                : L3_EndingType.MissTheParty;

            // Report L3 completion to shared MenuUI progression (0-3 stars per rating rules)
            var rating = GetCompletionRating(ending);
            int stars = rating.Stars;
            if (L3_AutoPlaytest.Instance == null || !L3_AutoPlaytest.Instance.IsRunning)
                LevelProgress.CompleteLevel(3, stars);

            string endingLabel = ending == L3_EndingType.Party
                ? "Party (on time for Sam's party!)"
                : "Miss the Party (it is already over...)";

            Notify($"Escaped! Ending: {endingLabel}");
            OnLevelCleared?.Invoke(exitId, ending);
        }

        private void ConfiscateCarriedItems()
        {
            ClearSharedBackpack(includeTextbook: false);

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
