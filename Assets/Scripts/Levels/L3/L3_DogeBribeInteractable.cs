// SWE 305 House Arrest - Level 3
// Doge (Yard noise alarm & bribe helper).
// In L3, Doge only accepts Premium Sausage (#18) from the Kitchen Locked Cabinet.
// Hearing un-sneaked movement triggers barking alert unless bribed or player is Mia.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_DogeBribeInteractable : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_barkCooldownTimer), ref _barkCooldownTimer);
            d.Position(this);
            d.Field(nameof(_fetchingKey), ref _fetchingKey);
            d.Field(nameof(_bringingKey), ref _bringingKey);
            d.Field(nameof(_fetchHomePos), ref _fetchHomePos);
            d.Field(nameof(_bringTargetPos), ref _bringTargetPos);
            d.Clock(nameof(_fetchDeadline), ref _fetchDeadline);
            d.Field(nameof(_pendingItem), ref _pendingItem);
            if (!d.reading) return;
            _keyInMouth.sprite = carriedKey;
            _keyInMouth.enabled = (_bringingKey || _pendingItem == L3_ItemId.YardKey) && carriedKey != null;
            if (!_fetchingKey && !_bringingKey) return;

            _pendingBridge = FindFirstObjectByType<L3_CoreBridge>();
            _fetchMotor ??= new ParentMotor2D(gameObject, null);
            _fetchMotor.Reset(transform.position, resolveOverlap: false);
            L3_FloorController.ForceRefresh();
        }

        [SerializeField] private float barkCooldown = 4f;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color happyColor = new Color(0.45f, 0.85f, 0.55f);
        [SerializeField] private Sprite emoteBarkSprite;
        [SerializeField] private Sprite emoteHeartSprite;
        [SerializeField] private AudioClip barkClip;

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _player;
        private Animator _animator;
        private SpriteRenderer _emoteRenderer;
        private AudioSource _sfxSource;
        private Color _initialColor = Color.white;
        private readonly DogeReaction reaction = new DogeReaction();
        private float _barkCooldownTimer;
        private bool _fetchingKey;
        private ParentMotor2D _fetchMotor;
        [SerializeField] private Sprite carriedKey;
        private SpriteRenderer _keyInMouth;
        private Vector2 _restPosition;
        private float _fetchDeadline;
        private bool _bringingKey;
        private bool _returningToRest;
        private Vector2 _fetchHomePos;
        private Vector2 _bringTargetPos;
        private L3_CoreBridge _pendingBridge;
        private L3_ItemId _pendingItem;

        internal bool HasPendingItem => _pendingItem != L3_ItemId.None;
        internal string PendingItemPrompt => $"[E] Take {L3_Constants.GetItemDisplayName(_pendingItem)} from Doge";
        private float _emoteHideTime;

        public void ConfigureFeedback(Sprite barkSprite, Sprite heartSprite, AudioClip barkAudio, Sprite yardKeySprite = null)
        {
            carriedKey = yardKeySprite;
            emoteBarkSprite = barkSprite;
            emoteHeartSprite = heartSprite;
            barkClip = barkAudio;
        }

        private void Awake()
        {
            _restPosition = transform.position;
            var mouth = new GameObject("Carried Yard Key");
            mouth.transform.SetParent(transform, false);
            mouth.transform.localPosition = new Vector3(0.42f, 0.55f, 0f);
            _keyInMouth = mouth.AddComponent<SpriteRenderer>();
            _keyInMouth.sortingLayerName = "Characters";
            _keyInMouth.sortingOrder = 31500;
            _keyInMouth.enabled = false;
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            _animator = GetComponentInChildren<Animator>();
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null) _initialColor = bodyRenderer.color;

            var emoteGo = new GameObject("L3_DogeEmote");
            emoteGo.transform.SetParent(transform, false);
            float invScale = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;
            emoteGo.transform.localPosition = new Vector3(0f, 1.15f * invScale, 0f);
            _emoteRenderer = emoteGo.AddComponent<SpriteRenderer>();
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            _emoteRenderer.sortingLayerName = useCharLayer ? "Characters" : "Default";
            _emoteRenderer.sortingOrder = useCharLayer ? 32000 : 1525;
            _emoteRenderer.enabled = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
        }

        public void ResetForNewRun()
        {
            reaction.Cancel();
            _fetchingKey = _bringingKey = _returningToRest = false;
            _keyInMouth.enabled = false;
            _pendingBridge = null;
            _pendingItem = L3_ItemId.None;
            _fetchMotor?.Reset(_restPosition);
            _barkCooldownTimer = 0f;
            _emoteHideTime = 0f;
            if (_emoteRenderer != null) _emoteRenderer.enabled = false;
            if (bodyRenderer != null) bodyRenderer.color = _initialColor;
        }

        private void ShowEmote(Sprite sp, float seconds)
        {
            if (_emoteRenderer == null || sp == null) return;
            _emoteRenderer.sprite = sp;
            _emoteRenderer.enabled = true;
            _emoteHideTime = Time.time + seconds;
            float maxDim = Mathf.Max(0.01f, Mathf.Max(sp.bounds.size.x, sp.bounds.size.y));
            float invScale = Mathf.Abs(transform.lossyScale.x) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.x) : 1f;
            float s = (0.6f / maxDim) * invScale;
            _emoteRenderer.transform.localScale = new Vector3(s, s, 1f);
        }

        private void OnDisable()
        {
            reaction.Cancel();
            if (_sfxSource != null && _sfxSource.isPlaying) _sfxSource.Stop();
        }

        public void StartFetchYardKey(L3_CoreBridge bridge, Vector2 doorWorldPos)
        {
            if (bridge == null || HasPendingItem || _fetchingKey || _bringingKey || bridge.GetFlag(L3_Constants.FlagDogeBribed)) return;
            if (!bridge.HasItem(L3_ItemId.PremiumSausage)) return;

            bridge.ConsumeItem(L3_ItemId.PremiumSausage);
            _pendingBridge = bridge;
            _fetchMotor ??= new ParentMotor2D(gameObject, null);
            IgnorePlayerCollisionWithDoge();
            _fetchDeadline = Time.time + 20f;
            _fetchHomePos = transform.position;
            _bringTargetPos = doorWorldPos + new Vector2(1.4f, 0f);
            _fetchingKey = true;
            _bringingKey = false;
            _returningToRest = false;
            ShowEmote(emoteHeartSprite, 4.0f);
            bridge.Notify("Doge smells the Premium Sausage and runs to fetch the Yard Key...");
        }

        private void IgnorePlayerCollisionWithDoge()
        {
            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            GameObject playerGo = _playerAgent != null ? _playerAgent.gameObject : GameObject.FindWithTag(L3_Constants.PlayerTag);
            if (playerGo == null) return;
            var dogeCols = GetComponentsInChildren<Collider2D>(true);
            var playerCols = playerGo.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < dogeCols.Length; i++)
            {
                if (dogeCols[i] == null) continue;
                for (int j = 0; j < playerCols.Length; j++)
                {
                    if (playerCols[j] != null) Physics2D.IgnoreCollision(dogeCols[i], playerCols[j], true);
                }
            }
        }

        private void FixedUpdate() => _fetchMotor?.Tick();

        private void Update()
        {
            IgnorePlayerCollisionWithDoge();
            if (_returningToRest && !_fetchingKey && !_bringingKey && !HasPendingItem)
            {
                Vector2 deltaRest = _restPosition - (Vector2)transform.position;
                if (_fetchMotor == null || _fetchMotor.Seek(_restPosition, 2.2f, 0.35f) || Time.time >= _fetchDeadline)
                {
                    _returningToRest = false;
                    _fetchMotor?.Stop();
                    if (_animator != null && _animator.runtimeAnimatorController != null) _animator.SetFloat("Speed", 0f);
                }
                else
                {
                    if (Mathf.Abs(deltaRest.x) > 0.05f && bodyRenderer != null) bodyRenderer.flipX = deltaRest.x > 0f;
                    if (_animator != null && _animator.runtimeAnimatorController != null) _animator.SetFloat("Speed", 2.2f);
                }
                return;
            }

            if (_fetchingKey || _bringingKey)
            {
                if (Time.time >= _fetchDeadline)
                {
                    _fetchMotor.Stop();
                    _keyInMouth.enabled = false;
                    _fetchingKey = _bringingKey = false;
                    _pendingItem = L3_ItemId.PremiumSausage;
                    TryClaimPendingItem(_pendingBridge);
                    _pendingBridge.Notify(HasPendingItem
                        ? "Doge could not reach the door. Free a slot to take the sausage back."
                        : "Doge could not reach the door. Clear the way and try again.");
                    _pendingBridge = null;
                    if (_animator != null && _animator.runtimeAnimatorController != null) _animator.SetFloat("Speed", 0f);
                    return;
                }

                Vector2 target = _fetchingKey ? _fetchHomePos + new Vector2(1.2f, 0.8f) : _bringTargetPos;
                Vector2 pos = transform.position;
                Vector2 delta = target - pos;
                if (_fetchMotor.Seek(target, 2.4f, 0.35f))
                {
                    if (_fetchingKey)
                    {
                        _fetchingKey = false;
                        _bringingKey = true;
                        _keyInMouth.sprite = carriedKey;
                        _keyInMouth.enabled = carriedKey != null;
                    }
                    else
                    {
                        _bringingKey = false;
                        DeliverYardKey(_pendingBridge);
                        _pendingBridge = null;
                        if (bodyRenderer != null) bodyRenderer.color = Color.white;
                        ShowEmote(emoteHeartSprite, 3.0f);
                        if (!HasPendingItem)
                        {
                            // Trot back to the yard resting spot so Doge never lingers in front of Door_Backyard!
                            _returningToRest = true;
                            _fetchDeadline = Time.time + 12f;
                        }
                        else if (_animator != null && _animator.runtimeAnimatorController != null)
                        {
                            _animator.SetFloat("Speed", 0f);
                        }
                    }
                }
                else
                {
                    Vector2 dir = delta.normalized;

                    if (Mathf.Abs(dir.x) > 0.05f)
                    {
                        if (bodyRenderer != null) bodyRenderer.flipX = dir.x > 0f;
                        _keyInMouth.transform.localPosition = new Vector3(Mathf.Sign(dir.x) * 0.42f, 0.55f, 0f);
                    }
                    if (_animator != null && _animator.runtimeAnimatorController != null) _animator.SetFloat("Speed", 2.4f);
                }
                return;
            }
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            if (_emoteRenderer != null && _emoteRenderer.enabled && Time.time >= _emoteHideTime)
            {
                _emoteRenderer.enabled = false;
            }

            if (GameTestMode.NpcAggroDisabled) { reaction.Cancel(); return; }

            if (_barkCooldownTimer > 0f)
            {
                _barkCooldownTimer -= Time.deltaTime;
                return;
            }

            if (_bridge.GetFlag(L3_Constants.FlagDogeBribed) || _bridge.IsImmuneToAliceAndDoge())
            {
                reaction.Cancel();
                return;
            }

            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _player == null) _player = FindFirstObjectByType<L3_WhiteboxPlayer>();

            Transform playerTf = null;
            bool makingNoise = false;
            if (_playerAgent != null)
            {
                if (_playerAgent.IsHidden) { reaction.Cancel(); return; }
                playerTf = _playerAgent.transform;
                makingNoise = _playerAgent.IsMakingNoise;
            }
            else if (_player != null)
            {
                if (_player.IsHidden) { reaction.Cancel(); return; }
                playerTf = _player.transform;
                makingNoise = _player.IsMakingNoise;
            }
            if (playerTf == null) return;

            float dist = Vector2.Distance(transform.position, playerTf.position);
            bool animated = _animator != null && _animator.runtimeAnimatorController != null;
            if (!reaction.Pending && NpcHearing.Hears(makingNoise, dist, _bridge.GetConfig().dogeHearingRange))
            {
                reaction.Spot(Time.time, DogeReaction.SpotSeconds);
                if (animated) _animator.SetTrigger("Spot");
            }
            if (reaction.TryBark(Time.time))
            {
                _barkCooldownTimer = barkCooldown;
                if (animated) _animator.SetTrigger("Bark");
                ShowEmote(emoteBarkSprite, 2.2f);
                if (_sfxSource != null && barkClip != null
                    && (L3_FloorController.Instance == null || L3_FloorController.CurrentFloor == L3_FloorId.Downstairs))
                {
                    float sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat("HouseArrest.SfxVolume", 1f));
                    float falloff = Mathf.Clamp01(1f - dist / 12f) * sfxVol;
                    if (falloff > 0.01f) _sfxSource.PlayOneShot(barkClip, 1.0f * falloff);
                }
                _bridge.TriggerAlert("Doge heard you and is barking!", transform.position);
            }
        }

        private void DeliverYardKey(L3_CoreBridge bridge)
        {
            bridge.SetFlag(L3_Constants.FlagDogeBribed, true);
            _pendingItem = L3_ItemId.YardKey;
            if (TryClaimPendingItem(bridge))
            {
                bridge.Notify("Doge gave you the Yard Key! You can open the back door now.");
                return;
            }

            _keyInMouth.sprite = carriedKey;
            _keyInMouth.enabled = carriedKey != null;
            bridge.Notify("Doge has the Yard Key. Free a slot, then press E at the back door.");
        }

        internal bool TryClaimPendingItem(L3_CoreBridge bridge)
        {
            if (!HasPendingItem || !bridge.TryAddItem(_pendingItem)) return false;
            _pendingItem = L3_ItemId.None;
            _keyInMouth.enabled = false;
            if (_fetchMotor != null)
            {
                _returningToRest = true;
                _fetchDeadline = Time.time + 12f;
            }
            return true;
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (HasPendingItem) return PendingItemPrompt;
            if (bridge.GetFlag(L3_Constants.FlagDogeBribed))
                return "Doge (happily eating)";

            if (bridge.HasItem(L3_ItemId.PremiumSausage))
                return "[E] Feed Doge Premium Sausage";

            return bridge.IsImmuneToAliceAndDoge()
                ? "Doge (will not bark at Mia)"
                : "Doge (only wants Premium Sausage)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;
            if (HasPendingItem)
            {
                TryClaimPendingItem(bridge);
                return;
            }
            if (_fetchingKey || _bringingKey) return;

            if (bridge.GetFlag(L3_Constants.FlagDogeBribed))
            {
                bridge.Notify("Doge wags his tail and eats. No more barking.");
                return;
            }

            if (!bridge.HasItem(L3_ItemId.PremiumSausage))
            {
                bridge.Notify("Doge only wants the Premium Sausage from the locked kitchen cabinet!");
                return;
            }

            bridge.ConsumeItem(L3_ItemId.PremiumSausage);
            DeliverYardKey(bridge);
            if (bodyRenderer != null) bodyRenderer.color = Color.white;
            ShowEmote(emoteHeartSprite, 3.0f);
        }
    }
}
