// SWE 305 House Arrest - Level 3
// Schedules L3's signature pickpocket windows for Mom (Kitchen cooking -> MomBackupKey #13)
// and Dad (Living Room TV/dozing -> GarageRemote #17).
// 4-state AI: Patrol -> MovingToWindow (vision active) -> AtWindowSpot (full window timer starts on arrival!)
// plus Investigating state reacting to OnAlertTriggered (cameras, Alice, Doge, hearing, failed pickpockets).

using UnityEngine;

namespace HouseArrest.L3
{
    public enum L3_ParentRole
    {
        Mom, // Kitchen cooking window -> MomBackupKey (13)
        Dad  // Living Room TV/dozing window -> GarageRemote (17)
    }

    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Collider2D))]
    public class L3_PickpocketWindowScheduler : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Position(this);
            d.Field(nameof(_waypointIndex), ref _waypointIndex);
            d.Field(nameof(_phase), ref _phase);
            d.Field(nameof(_inPickpocketWindow), ref _inPickpocketWindow);
            d.Field(nameof(_hasReachedWindowDoorway), ref _hasReachedWindowDoorway);
            d.Field(nameof(_returningViaDoorway), ref _returningViaDoorway);
            d.Field(nameof(_alreadyPickpocketed), ref _alreadyPickpocketed);
            d.Field(nameof(_stateTimer), ref _stateTimer);
            d.Field(nameof(_movingToWindowElapsed), ref _movingToWindowElapsed);
            d.Field(nameof(_hearingCooldownTimer), ref _hearingCooldownTimer);
            d.Field(nameof(_sightResumeGraceTimer), ref _sightResumeGraceTimer);
            d.Field(nameof(_investigateTarget), ref _investigateTarget);
            d.Field(nameof(_facingDirection), ref _facingDirection);
            pursuit.Transfer(d);
            d.Field(nameof(_isDispatchedUpstairs), ref _isDispatchedUpstairs);
            d.Field(nameof(_upstairsDispatchTimer), ref _upstairsDispatchTimer);
            d.Field(nameof(_homeReturnPos), ref _homeReturnPos);
            d.Field(nameof(_upstairsStairTop), ref _upstairsStairTop);
            if (!d.reading) return;
            if (_phase == ParentPhase.Catch) PlayCaptureAnimation();
            if (!_isDispatchedUpstairs) return;

            _homeParent = transform.parent;
            var upstairs = GameObject.Find("1F");
            if (upstairs != null) transform.SetParent(upstairs.transform, true);
            enabled = true;
            foreach (var collider in GetComponentsInChildren<Collider2D>(true)) collider.enabled = true;
            L3_FloorController.ForceRefresh();
        }

        internal Transform SaveHomeParent => _isDispatchedUpstairs ? _homeParent : null;

        private enum ParentPhase
        {
            Patrol,
            MovingToWindow,
            AtWindowSpot,
            Investigating,
            Alert,
            Chase,
            Catch,
            ArrivingUpstairs
        }

        [Header("Role & Loot")]
        [SerializeField] private L3_ParentRole parentRole = L3_ParentRole.Mom;
        [SerializeField] private L3_ItemId pickpocketReward = L3_ItemId.MomBackupKey;

        [Header("Patrol & Window Points")]
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private Transform windowDoorway;
        [SerializeField] private Transform windowSpot;
        [SerializeField] private Vector2 windowFacingDirection = Vector2.up;
        [SerializeField] private float moveSpeed = 1.8f;
        [SerializeField] private float chaseSpeed = 2.3f;

        [Header("Detection & Chase (Aligned with L2)")]
        [SerializeField] private float visionRange = 3.8f;
        [SerializeField] private float visionHalfAngle = 45f;
        [SerializeField] private float momHearingRange = 5.5f;
        [SerializeField] private float hearingAlertCooldown = 4f;
        [SerializeField] private float alertPauseDuration = 0.5f;
        [SerializeField] private float loseSightDuration = 2.0f;
        [SerializeField] private float catchDistance = 0.8f;
        [SerializeField] private float alertInvestigateDuration = 4.5f;
        [SerializeField] private float sightResumeGraceSeconds = 0.8f;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private LineRenderer visionConeLine;
        [SerializeField] private Color patrolColor = Color.white;
        [SerializeField] private Color windowOpenColor = new Color(1f, 0.9f, 0.55f);
        [SerializeField] private Color patrolConeColor = new Color(1f, 0.42f, 0.22f, 0.72f);
        [SerializeField] private Color alertConeColor = new Color(1f, 0.15f, 0.15f, 0.88f);

        [Header("Emotes & Audio Feedback")]
        [SerializeField] private Sprite emoteAlertSprite;
        [SerializeField] private Sprite emoteQuestionSprite;
        [SerializeField] private Sprite emoteSleepSprite;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip snoreClip;
        [SerializeField] private AudioClip tvStaticClip;

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _player;
        private Animator _animator;
        private Material _runtimeConeMat;
        private readonly RaycastHit2D[] _sightHits = new RaycastHit2D[8];
        private ContactFilter2D _sightFilter;
        private Vector3 _initialPosition;
        private int _waypointIndex;
        private ParentPhase _phase = ParentPhase.Patrol;
        private bool _inPickpocketWindow; // Mirrors (_phase == ParentPhase.AtWindowSpot) for external inspection
        private bool _hasReachedWindowDoorway;
        private bool _returningViaDoorway;
        private bool _alreadyPickpocketed;
        private float _stateTimer;
        private float _movingToWindowElapsed;
        private ParentMotor2D motor;
        private float _hearingCooldownTimer;
        private float _sightResumeGraceTimer;
        private float _currentMoveSpeed;
        private readonly ParentPursuit pursuit = new ParentPursuit();
        private float _nextStepSoundTime;
        private float _lastAlertNotifyTime = -99f;
        private Vector2 _investigateTarget;
        private bool _isDispatchedUpstairs;
        private float _upstairsDispatchTimer;
        private Transform _homeParent;
        private Vector3 _homeReturnPos;
        private Vector2 _upstairsStairTop;
        private Vector2 _upstairsStairArrival;
        private bool _returningDownstairs;
        private bool _reachedStairTopForReturn;
        private float _returnDownstairsTimeout;
        private float ViewRange => ParentPursuit.Range(visionRange, _phase == ParentPhase.Chase);
        private Vector2 _facingDirection = Vector2.down;
        private SpriteRenderer _emoteRenderer;
        private AudioSource _sfxSource;
        private AudioSource _loopSource;

        internal L3_ParentRole Role => parentRole;
        public bool IsPickpocketWindowActive => _phase == ParentPhase.AtWindowSpot && !_alreadyPickpocketed;
        public bool IsChasingOrAlert => _phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch;
        public Vector2 FacingDirection => _facingDirection;
        public AudioClip FootstepClip => footstepClip;

        public void Configure(L3_ParentRole role, L3_ItemId reward, Transform[] waypoints, Transform spot, Vector2 spotFacing, Transform doorway = null)
        {
            parentRole = role;
            pickpocketReward = reward;
            patrolWaypoints = waypoints;
            windowDoorway = doorway;
            windowSpot = spot;
            windowFacingDirection = spotFacing.sqrMagnitude > 0.001f ? spotFacing.normalized : Vector2.up;

            // Differentiate Mom (hearing patrol: narrow 50-deg cone, wide 7u hearing) vs Dad (vision patrol: wide 100-deg cone, 5u sight)
            if (role == L3_ParentRole.Mom)
            {
                visionRange = 4.0f;
                visionHalfAngle = 25f;
                momHearingRange = 7.0f;
                moveSpeed = 1.7f;
                chaseSpeed = 2.3f;
            }
            else
            {
                visionRange = 5.0f;
                visionHalfAngle = 50f;
                moveSpeed = 1.55f;
                chaseSpeed = 2.2f;
            }
        }

        public void ConfigureFeedback(Sprite alertSprite, Sprite questionSprite, Sprite sleepSprite, AudioClip stepAudio, AudioClip snoreAudio = null, AudioClip tvAudio = null)
        {
            emoteAlertSprite = alertSprite;
            emoteQuestionSprite = questionSprite;
            emoteSleepSprite = sleepSprite;
            footstepClip = stepAudio;
            snoreClip = snoreAudio;
            tvStaticClip = tvAudio;
        }

        private void Awake()
        {
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            _animator = GetComponentInChildren<Animator>();
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            _initialPosition = transform.position;
            // Mom's 512 px patrol frames span rows 43..493 at 100 PPU.
            // Use one stable body for movement and casts, independent of the pickpocket trigger.
            if (parentRole == L3_ParentRole.Mom)
            {
                Vector3 scale = transform.lossyScale;
                var size = new Vector2(1.8f * Mathf.Abs(scale.x), 4.5f * Mathf.Abs(scale.y));
                var offset = new Vector2(0f, -.125f * scale.y);
                motor = new ParentMotor2D(gameObject, null, size, offset, null);
            }
            else
            {
                var scale = transform.lossyScale;
                motor = new ParentMotor2D(gameObject, null, DadStandingSize(scale), DadStandingOffset(scale), null);
            }
            _sightFilter = new ContactFilter2D { useTriggers = false };
            SetupVisionConeRenderer();
            SetupEmoteAndAudio();
            L3_FloorController.OnFloorChanged += HandleFloorChanged;
        }

        private void SetupEmoteAndAudio()
        {
            var emoteGo = new GameObject("L3_EmoteBubble");
            emoteGo.transform.SetParent(transform, false);
            float invScale = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;
            emoteGo.transform.localPosition = new Vector3(0f, 1.35f * invScale, 0f);
            _emoteRenderer = emoteGo.AddComponent<SpriteRenderer>();
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            _emoteRenderer.sortingLayerName = useCharLayer ? "Characters" : "Default";
            _emoteRenderer.sortingOrder = useCharLayer ? 32000 : 1525;
            _emoteRenderer.enabled = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.loop = true;
            _loopSource.playOnAwake = false;
            _loopSource.spatialBlend = 0f;
        }

        private void OnEnable()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge != null)
            {
                _bridge.OnAlertTriggered -= HandleAlertTriggered;
                _bridge.OnAlertTriggered += HandleAlertTriggered;
            }
        }

        private void OnDisable()
        {
            ReleaseCapture();
            motor?.Stop();
            if (_bridge != null)
            {
                _bridge.OnAlertTriggered -= HandleAlertTriggered;
            }
            if (_loopSource != null && _loopSource.isPlaying) _loopSource.Stop();
            if (_sfxSource != null && _sfxSource.isPlaying) _sfxSource.Stop();
        }

        private void HandleFloorChanged(L3_FloorId floor)
        {
            if (floor == L3_FloorId.Downstairs)
                ReturnToHomeFloorIfDispatched();
        }

        private void OnDestroy()
        {
            L3_FloorController.OnFloorChanged -= HandleFloorChanged;
            if (_runtimeConeMat != null) Destroy(_runtimeConeMat);
        }

        private void SetupVisionConeRenderer()
        {
            if (visionConeLine == null)
            {
                visionConeLine = GetComponent<LineRenderer>();
                if (visionConeLine == null) visionConeLine = gameObject.AddComponent<LineRenderer>();
            }
            visionConeLine.useWorldSpace = true;
            visionConeLine.loop = true;
            visionConeLine.startWidth = 0.045f;
            visionConeLine.endWidth = 0.045f;
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            visionConeLine.sortingLayerName = useCharLayer ? "Characters" : "Default";
            visionConeLine.sortingOrder = useCharLayer ? 31000 : 1510;
            if (visionConeLine.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _runtimeConeMat = new Material(shader);
                    visionConeLine.sharedMaterial = _runtimeConeMat;
                }
            }
            visionConeLine.positionCount = 0;
        }

        private void Start()
        {
            _stateTimer = GetPatrolDuration();
            UpdateColor();
        }

        private void HandleAlertTriggered(string source, Vector2 alertWorldPos)
        {
            if (!enabled || _bridge == null || _bridge.IsLevelCleared) return;
            if (_phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch ||
                _phase == ParentPhase.ArrivingUpstairs) return;

            // Respond to alerts by aborting current window/patrol and investigating the alert position
            bool wasInKitchen = (_phase == ParentPhase.AtWindowSpot || _phase == ParentPhase.MovingToWindow) && _hasReachedWindowDoorway;
            _phase = ParentPhase.Investigating;
            _inPickpocketWindow = false;
            _returningViaDoorway = wasInKitchen && windowDoorway != null;
            _investigateTarget = alertWorldPos;
            _stateTimer = alertInvestigateDuration;
            _sightResumeGraceTimer = 0.25f;

            Vector2 toAlert = alertWorldPos - (Vector2)transform.position;
            if (toAlert.sqrMagnitude > 0.01f) _facingDirection = toAlert.normalized;

            SetBoolIfExists("IsCooking", false);
            SetBoolIfExists("IsWatchingTV", false);
            SetBoolIfExists("IsDozing", false);
            SetBoolIfExists("IsChasing", false);
            TriggerIfExists("Investigate");
            UpdateColor();
        }

        public void ResetForNewRun()
        {
            _alreadyPickpocketed = false;
            ResetAfterCapture();
        }

        internal void ResetAfterCapture()
        {
            ReleaseCapture();
            ReturnToHomeFloorIfDispatched();
            ResetMotorAt(_initialPosition, resolveOverlap: true);
            _facingDirection = Vector2.down;
            _waypointIndex = 0;
            _phase = ParentPhase.Patrol;
            _inPickpocketWindow = false;
            _hasReachedWindowDoorway = false;
            _returningViaDoorway = false;
            _stateTimer = GetPatrolDuration();
            _movingToWindowElapsed = 0f;
            _hearingCooldownTimer = 0f;
            _sightResumeGraceTimer = 0f;
            pursuit.Reset();
            _lastAlertNotifyTime = -99f;
            _currentMoveSpeed = 0f;
            if (_loopSource != null && _loopSource.isPlaying) _loopSource.Stop();
            if (_emoteRenderer != null) _emoteRenderer.enabled = false;
            SetBoolIfExists("IsCooking", false);
            SetBoolIfExists("IsWatchingTV", false);
            SetBoolIfExists("IsDozing", false);
            SetBoolIfExists("IsChasing", false);
            SetFloatIfExists("Speed", 0f);
            UpdateColor();
            UpdateVisionConeVisual();
        }

        public void RespawnRewardIfConfiscated(L3_CoreBridge bridge)
        {
            if (!_alreadyPickpocketed || bridge == null) return;
            bool inSafe = bridge.SafeBoxSnapshot.TryGetValue(pickpocketReward, out int cnt) && cnt > 0;
            if (!bridge.HasItem(pickpocketReward) && !inSafe)
            {
                _alreadyPickpocketed = false;
                UpdateColor();
            }
        }

        /// <summary>
        /// Dispatches this parent upstairs (2F) to patrol after a 2F camera or Alice alert,
        /// then returns them cleanly to their downstairs home floor.
        /// </summary>
        public void DispatchUpstairsPatrol(Transform upstairsParent, Vector2 stairArrival, Vector2 stairDoorway,
            Vector2 alertWorldPos, float durationSec = 14f)
        {
            if ((_bridge != null && _bridge.IsLevelCleared) || _phase == ParentPhase.Catch) return;
            bool arriving = !_isDispatchedUpstairs;
            _upstairsDispatchTimer = Mathf.Max(_upstairsDispatchTimer, durationSec);
            _investigateTarget = alertWorldPos;
            if (!arriving && (_phase == ParentPhase.ArrivingUpstairs || _phase == ParentPhase.Alert ||
                _phase == ParentPhase.Chase)) return;
            if (arriving)
            {
                _homeParent = transform.parent;
                _homeReturnPos = transform.position;
                _upstairsStairTop = stairDoorway;
                _upstairsStairArrival = stairArrival;
                if (upstairsParent != null) transform.SetParent(upstairsParent, true);
                _isDispatchedUpstairs = true;
            }
            _returningDownstairs = false;
            _reachedStairTopForReturn = false;
            _returnDownstairsTimeout = 0f;

            gameObject.SetActive(true);
            enabled = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (var c in GetComponentsInChildren<Collider2D>(true)) c.enabled = true;
            if (arriving) ResetMotorAt(stairArrival, resolveOverlap: false);

            _returningViaDoorway = false;
            _hasReachedWindowDoorway = false;
            _phase = arriving ? ParentPhase.ArrivingUpstairs : ParentPhase.Investigating;
            _inPickpocketWindow = false;
            _investigateTarget = alertWorldPos;
            _stateTimer = durationSec;
            _sightResumeGraceTimer = 0.2f;
            SetBoolIfExists("IsChasing", false);
            TriggerIfExists("Investigate");
            UpdateColor();
        }

        public void ReturnToHomeFloorIfDispatched()
        {
            if (!_isDispatchedUpstairs) return;
            ReleaseCapture();
            _isDispatchedUpstairs = false;
            _upstairsDispatchTimer = 0f;
            _returningDownstairs = false;
            _reachedStairTopForReturn = false;
            _returnDownstairsTimeout = 0f;
            if (_homeParent != null) transform.SetParent(_homeParent, true);
            ResetMotorAt(_homeReturnPos, resolveOverlap: false);
            _phase = ParentPhase.Patrol;
            _stateTimer = GetPatrolDuration();
            SetBoolIfExists("IsChasing", false);
            UpdateColor();
            L3_FloorController.ForceRefresh();
        }

        private void ResetMotorAt(Vector2 position, bool resolveOverlap)
        {
            // Keep the visible transform and the physics body on the same side of the stairs.
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            motor.Reset(position, resolveOverlap);
        }

        // Patrol frames: 512 px, opaque rows 11..477 at 100 PPU. Keep strides stable.
        private static Vector2 DadStandingSize(Vector3 s) =>
            new Vector2(2f * Mathf.Abs(s.x), 4.67f * Mathf.Abs(s.y));
        private static Vector2 DadStandingOffset(Vector3 s) => new Vector2(0, .115f * s.y);

        private void LateUpdate()
        {
            if (parentRole != L3_ParentRole.Dad || motor == null) return;
            var scale = transform.lossyScale;
            // During transitions the animator can still show the seated frame after patrol starts.
            var sprite = bodyRenderer != null ? bodyRenderer.sprite : null;
            bool seated = sprite != null ? sprite.rect.size == new Vector2(1145, 1374) : _phase == ParentPhase.AtWindowSpot;
            if (!seated)
            {
                motor.SetFootprint(DadStandingSize(scale), DadStandingOffset(scale));
                return;
            }

            // TV and doze use the same 1145x1374 canvas at 225 PPU, slightly off centre.
            float side = bodyRenderer != null && bodyRenderer.flipX ? 1f : -1f;
            motor.SetFootprint(new Vector2(2.2f * Mathf.Abs(scale.x), 4.14f * Mathf.Abs(scale.y)),
                new Vector2(side * .0933f * scale.x, .02f * scale.y));
        }

        private void FixedUpdate() => motor.Tick();

        private void Update()
        {
            motor.Stop();
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared)
            {
                ParentDetectionWarning.Report(this, false);
                return;
            }

            // F1 test mode: NPC aggro off — drop any active alert/chase and keep patrolling.
            if (GameTestMode.NpcAggroDisabled && (_phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch))
            {
                ReleaseCapture();
                _phase = ParentPhase.Patrol;
                _inPickpocketWindow = false;
                _stateTimer = GetPatrolDuration();
                SetBoolIfExists("IsChasing", false);
                UpdateColor();
            }

            if (_isDispatchedUpstairs)
            {
                if (L3_FloorController.Instance != null && L3_FloorController.CurrentFloor != L3_FloorId.Upstairs)
                {
                    ReturnToHomeFloorIfDispatched();
                    return;
                }

                if (!_returningDownstairs)
                {
                    _upstairsDispatchTimer -= Time.deltaTime;
                    if (_upstairsDispatchTimer <= 0f && _phase != ParentPhase.Alert && _phase != ParentPhase.Chase && _phase != ParentPhase.Catch)
                    {
                        _returningDownstairs = true;
                        _reachedStairTopForReturn = false;
                        _returnDownstairsTimeout = 12f;
                        _phase = ParentPhase.Investigating;
                        SetBoolIfExists("IsChasing", false);
                        UpdateColor();
                    }
                }
                else if (_phase != ParentPhase.Alert && _phase != ParentPhase.Chase && _phase != ParentPhase.Catch)
                {
                    _returnDownstairsTimeout -= Time.deltaTime;
                    Vector2 dest = _reachedStairTopForReturn ? _upstairsStairArrival : _upstairsStairTop;
                    if (MoveStepToward(dest, moveSpeed))
                    {
                        if (!_reachedStairTopForReturn)
                        {
                            _reachedStairTopForReturn = true;
                        }
                        else
                        {
                            ReturnToHomeFloorIfDispatched();
                            return;
                        }
                    }
                    if (_returnDownstairsTimeout <= 0f)
                    {
                        ReturnToHomeFloorIfDispatched();
                        return;
                    }
                    CheckActiveDetection();
                    UpdateAnimatorAndFacing();
                    UpdateEmoteAndAudioFeedback();
                    UpdateVisionConeVisual();
                    return;
                }
            }

            if (_sightResumeGraceTimer > 0f)
            {
                _sightResumeGraceTimer = Mathf.Max(0f, _sightResumeGraceTimer - Time.deltaTime);
            }

            _currentMoveSpeed = 0f;
            bool seesPlayer = false;

            switch (_phase)
            {
                case ParentPhase.ArrivingUpstairs:
                    if (MoveStepToward(_upstairsStairTop, moveSpeed))
                    {
                        _phase = ParentPhase.Investigating;
                        _stateTimer = _upstairsDispatchTimer;
                    }
                    break;

                case ParentPhase.Patrol:
                    _stateTimer -= Time.deltaTime;
                    if (_isDispatchedUpstairs)
                    {
                        MoveStepToward(_upstairsStairTop, moveSpeed);
                    }
                    else if (_stateTimer <= 0f && windowSpot != null)
                    {
                        _phase = ParentPhase.MovingToWindow;
                        _inPickpocketWindow = false;
                        _hasReachedWindowDoorway = windowDoorway == null;
                        _returningViaDoorway = false;
                        _movingToWindowElapsed = 0f;
                        UpdateColor();
                    }
                    else
                    {
                        PatrolStep();
                    }
                    seesPlayer = CheckActiveDetection();
                    break;

                case ParentPhase.MovingToWindow:
                    _movingToWindowElapsed += Time.deltaTime;
                    if (MoveTowardWindowSpotStep())
                    {
                        // Start the FULL cooking/dozing pickpocket window ONLY upon arrival at stove/TV!
                        _phase = ParentPhase.AtWindowSpot;
                        _inPickpocketWindow = true;
                        _stateTimer = GetWindowDuration();
                        _movingToWindowElapsed = 0f;
                        _facingDirection = windowFacingDirection.normalized;
                        UpdateColor();

                        if (!_alreadyPickpocketed)
                        {
                            string hint = parentRole == L3_ParentRole.Mom
                                ? "Mom is busy cooking! Sneak (Shift) behind her and press E to steal Key #2."
                                : "Dad is dozing at the TV! Sneak (Shift) behind him and press E to steal Key #2.";
                            _bridge.Notify(hint);
                        }
                    }
                    else if (_movingToWindowElapsed > 26f)
                    {
                        Debug.LogWarning($"[L3] {parentRole} timed out heading to {windowSpot.position} at {transform.position}");
                        _phase = ParentPhase.Patrol;
                        _inPickpocketWindow = false;
                        _returningViaDoorway = _hasReachedWindowDoorway && windowDoorway != null;
                        _stateTimer = GetPatrolDuration();
                        _movingToWindowElapsed = 0f;
                        UpdateColor();
                    }
                    else
                    {
                        // Still walking in hallway/kitchen — vision & hearing remain active!
                        seesPlayer = CheckActiveDetection();
                    }
                    break;

                case ParentPhase.AtWindowSpot:
                    _facingDirection = windowFacingDirection.normalized;
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _phase = ParentPhase.Patrol;
                        _inPickpocketWindow = false;
                        _returningViaDoorway = windowDoorway != null;
                        _stateTimer = GetPatrolDuration();
                        _sightResumeGraceTimer = sightResumeGraceSeconds;
                        UpdateColor();
                    }
                    break;

                case ParentPhase.Investigating:
                    _stateTimer -= Time.deltaTime;
                    InvestigateStep();
                    seesPlayer = CheckActiveDetection();
                    if (_stateTimer <= 0f)
                    {
                        if (_isDispatchedUpstairs)
                        {
                            // Never switch to 1F Patrol waypoints while upstairs; walk back to stairs instead
                            _returningDownstairs = true;
                            _reachedStairTopForReturn = false;
                            _returnDownstairsTimeout = 12f;
                        }
                        else
                        {
                            _phase = ParentPhase.Patrol;
                            _stateTimer = GetPatrolDuration();
                        }
                        SetBoolIfExists("IsChasing", false);
                        UpdateColor();
                    }
                    break;

                case ParentPhase.Alert:
                    _stateTimer -= Time.deltaTime;
                    seesPlayer = CanSeePlayer(out Vector2 alertSeenPos);
                    if (seesPlayer)
                    {
                        pursuit.Observe(alertSeenPos, Time.time);
                        Vector2 toP = alertSeenPos - (Vector2)transform.position;
                        if (toP.sqrMagnitude > 0.01f) _facingDirection = toP.normalized;
                    }
                    if (_stateTimer <= 0f)
                    {
                        if (pursuit.ConfirmAlert(Time.time))
                        {
                            EnterChase();
                        }
                        else
                        {
                            _phase = ParentPhase.Investigating;
                            _investigateTarget = pursuit.Target;
                            _stateTimer = alertInvestigateDuration;
                            UpdateColor();
                        }
                    }
                    break;

                case ParentPhase.Chase:
                    bool visible = CanSeePlayer(out Vector2 chaseSeenPos);
                    seesPlayer = visible;
                    if (visible) pursuit.Observe(chaseSeenPos, Time.time);
                    float gap = Vector2.Distance(transform.position, pursuit.Target);
                    Transform player = GetActivePlayerTransform(out _);
                    if (visible && player != null && motor.Touching(player.GetComponent<Collider2D>(), .2f)) gap = 0f;
                    var decision = pursuit.Decide(visible, gap, catchDistance, Time.time, loseSightDuration);
                    if (decision == ParentPursuit.Action.Catch)
                    {
                        if (_bridge.CapturingParent != null) break;
                        _phase = ParentPhase.Catch;
                        _stateTimer = .85f;
                        PlayCaptureAnimation();
                        UpdateColor();
                        break;
                    }

                    if (decision == ParentPursuit.Action.Investigate)
                    {
                        _phase = ParentPhase.Investigating;
                        _investigateTarget = pursuit.Target;
                        _stateTimer = alertInvestigateDuration;
                        SetBoolIfExists("IsChasing", false);
                        UpdateColor();
                        break;
                    }

                    MoveStepToward(pursuit.Target, chaseSpeed, advanceOnBlock: false);
                    break;

                case ParentPhase.Catch:
                    _stateTimer -= Time.deltaTime;
                    seesPlayer = _stateTimer > 0f && CanSeePlayer(out _);
                    if (_stateTimer <= 0f)
                    {
                        _phase = ParentPhase.Patrol;
                        _stateTimer = GetPatrolDuration();
                        SetBoolIfExists("IsChasing", false);
                        ReleaseCapture();
                        _bridge.TriggerCaught($"{parentRole} caught you");
                        UpdateColor();
                    }
                    break;
            }

            ParentDetectionWarning.Report(this, seesPlayer && !GameTestMode.NpcAggroDisabled);
            UpdateAnimatorAndFacing();
            UpdateVisionConeVisual();
            UpdateEmoteAndAudioFeedback();
        }

        private void PlayCaptureAnimation()
        {
            if (_bridge != null) _bridge.CapturingParent = this;
            SetBoolIfExists("IsChasing", false);
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                string state = parentRole == L3_ParentRole.Mom ? "anim_mom_catch_left" : "Catch";
                int hash = Animator.StringToHash(_animator.GetLayerName(0) + "." + state);
                if (_animator.HasState(0, hash))
                    _animator.Play(hash, 0, 0f);
                else
                    TriggerIfExists("Catch");
            }
            Transform player = GetActivePlayerTransform(out _);
            if (player != null && player.TryGetComponent<Rigidbody2D>(out var body))
                body.linearVelocity = Vector2.zero;
        }

        private void ReleaseCapture()
        {
            if (_bridge != null && _bridge.CapturingParent == this)
                _bridge.CapturingParent = null;
        }

        private void EnterAlert(Vector2 seenPos)
        {
            if (GameTestMode.NpcAggroDisabled) return;
            _phase = ParentPhase.Alert;
            _inPickpocketWindow = false;
            pursuit.Observe(seenPos, Time.time);
            _stateTimer = alertPauseDuration;
            Vector2 toP = seenPos - (Vector2)transform.position;
            if (toP.sqrMagnitude > 0.01f) _facingDirection = toP.normalized;

            SetBoolIfExists("IsCooking", false);
            SetBoolIfExists("IsWatchingTV", false);
            SetBoolIfExists("IsDozing", false);
            TriggerIfExists("Alert");
            if (Time.time - _lastAlertNotifyTime >= 3.0f)
            {
                _lastAlertNotifyTime = Time.time;
                _bridge?.Notify($"{parentRole} spotted you! Run or hide!");
            }
            UpdateColor();
        }

        private void EnterChase()
        {
            if (GameTestMode.NpcAggroDisabled) return;
            _phase = ParentPhase.Chase;
            _inPickpocketWindow = false;
            SetBoolIfExists("IsChasing", true);
            UpdateColor();
        }

        private void UpdateEmoteAndAudioFeedback()
        {
            if (_emoteRenderer != null)
            {
                Sprite want = null;
                if (_phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch)
                    want = emoteAlertSprite;
                else if (_phase == ParentPhase.Investigating)
                    want = emoteQuestionSprite;
                else if (_phase == ParentPhase.AtWindowSpot && parentRole == L3_ParentRole.Dad)
                    want = emoteSleepSprite;

                _emoteRenderer.sprite = want;
                _emoteRenderer.enabled = want != null;
                if (want != null)
                {
                    float maxDim = Mathf.Max(0.01f, Mathf.Max(want.bounds.size.x, want.bounds.size.y));
                    float invScale = Mathf.Abs(transform.lossyScale.x) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.x) : 1f;
                    float s = (0.65f / maxDim) * invScale;
                    _emoteRenderer.transform.localScale = new Vector3(s, s, 1f);
                }
            }

            float falloff = ComputeAudioFalloff();
            if (_sfxSource != null && footstepClip != null && _currentMoveSpeed > 0.1f && Time.time >= _nextStepSoundTime)
            {
                float vol = (_phase == ParentPhase.Chase ? 0.9f : 0.6f) * falloff;
                if (vol > 0.02f) _sfxSource.PlayOneShot(footstepClip, vol);
                _nextStepSoundTime = Time.time + (_phase == ParentPhase.Chase ? 0.26f : 0.42f);
            }

            if (_loopSource != null)
            {
                AudioClip wantClip = null;
                float wantVol = 0f;
                if (parentRole == L3_ParentRole.Dad && falloff > 0.02f)
                {
                    if (_phase == ParentPhase.AtWindowSpot && snoreClip != null)
                    {
                        wantClip = snoreClip;
                        wantVol = 0.8f * falloff;
                    }
                    else if ((_phase == ParentPhase.Patrol || _phase == ParentPhase.MovingToWindow)
                             && tvStaticClip != null
                             && windowSpot != null
                             && Vector2.Distance(transform.position, windowSpot.position) <= 5.0f)
                    {
                        wantClip = tvStaticClip;
                        wantVol = 0.25f * falloff;
                    }
                }

                if (wantClip != null)
                {
                    if (_loopSource.clip != wantClip) { _loopSource.clip = wantClip; _loopSource.Play(); }
                    else if (!_loopSource.isPlaying) _loopSource.Play();
                    _loopSource.volume = wantVol;
                }
                else if (_loopSource.isPlaying)
                {
                    _loopSource.Stop();
                }
            }
        }

        private float ComputeAudioFalloff()
        {
            // Match L2Sound: mute downstairs audio completely when player is upstairs (unless dispatched upstairs)
            if (!_isDispatchedUpstairs && L3_FloorController.Instance != null && L3_FloorController.CurrentFloor != L3_FloorId.Downstairs)
                return 0f;
            float sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat("HouseArrest.SfxVolume", 1f));
            if (sfxVol <= 0.001f) return 0f;
            Transform p = GetActivePlayerTransform(out _);
            if (p == null) return 0f;
            return Mathf.Clamp01(1f - Vector2.Distance(transform.position, p.position) / 12f) * sfxVol;
        }

        private bool CheckActiveDetection()
        {
            if (GameTestMode.NpcAggroDisabled) return false;
            bool seesPlayer = false;
            if (_sightResumeGraceTimer <= 0f && CanSeePlayer(out Vector2 seenPos))
            {
                EnterAlert(seenPos);
                seesPlayer = true;
            }
            if (parentRole == L3_ParentRole.Mom)
            {
                CheckMomHearing();
            }
            return seesPlayer;
        }

        private void InvestigateStep()
        {
            if (_returningViaDoorway && windowDoorway != null)
            {
                if (MoveStepToward(windowDoorway.position, moveSpeed * 1.3f))
                {
                    _returningViaDoorway = false;
                }
                return;
            }

            MoveStepToward(_investigateTarget, moveSpeed * 1.3f, advanceOnBlock: false);
        }

        private void UpdateVisionConeVisual()
        {
            if (visionConeLine == null) return;

            // Hide danger sight cone during cooking/dozing pickpocket window so blind spot is unmistakable
            if (_phase == ParentPhase.AtWindowSpot)
            {
                visionConeLine.positionCount = 0;
                return;
            }

            ParentVisionCone.Draw(visionConeLine, transform.position, _facingDirection, visionHalfAngle, ViewRange);

            Color coneCol = (_phase == ParentPhase.Investigating || _phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch)
                ? alertConeColor : patrolConeColor;
            visionConeLine.startColor = coneCol;
            visionConeLine.endColor = coneCol;
        }

        private void UpdateAnimatorAndFacing()
        {
            if (bodyRenderer != null && Mathf.Abs(_facingDirection.x) > 0.05f)
            {
                bodyRenderer.flipX = _facingDirection.x > 0f;
            }

            if (_animator == null || _animator.runtimeAnimatorController == null) return;

            bool atWindowSpot = _phase == ParentPhase.AtWindowSpot;
            SetFloatIfExists("Speed", _currentMoveSpeed);
            SetBoolIfExists("IsChasing", _phase == ParentPhase.Chase);

            if (parentRole == L3_ParentRole.Mom)
            {
                SetBoolIfExists("IsCooking", atWindowSpot);
            }
            else
            {
                // Dad.controller requires Idle -> WatchTV (IsWatchingTV) -> doze (IsDozing)
                SetBoolIfExists("IsWatchingTV", atWindowSpot);
                SetBoolIfExists("IsDozing", atWindowSpot);
            }
        }

        private void SetFloatIfExists(string paramName, float val)
        {
            if (_animator == null) return;
            foreach (var p in _animator.parameters)
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Float)
                { _animator.SetFloat(paramName, val); return; }
        }

        private void SetBoolIfExists(string paramName, bool val)
        {
            if (_animator == null) return;
            foreach (var p in _animator.parameters)
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Bool)
                { _animator.SetBool(paramName, val); return; }
        }

        private void TriggerIfExists(string paramName)
        {
            if (_animator == null) return;
            foreach (var p in _animator.parameters)
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Trigger)
                { _animator.SetTrigger(paramName); return; }
        }

        private void CheckMomHearing()
        {
            if (GameTestMode.NpcAggroDisabled) return;
            if (_hearingCooldownTimer > 0f)
            {
                _hearingCooldownTimer -= Time.deltaTime;
                return;
            }

            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _player == null) _player = FindFirstObjectByType<L3_WhiteboxPlayer>();

            Transform playerTf = null;
            bool makingNoise = false;
            if (_playerAgent != null)
            {
                if (_playerAgent.IsHidden) return;
                playerTf = _playerAgent.transform;
                makingNoise = _playerAgent.IsMakingNoise;
            }
            else if (_player != null)
            {
                if (_player.IsHidden) return;
                playerTf = _player.transform;
                makingNoise = _player.IsMakingNoise;
            }

            if (playerTf == null || !makingNoise) return;
            if (NpcHearing.Hears(makingNoise, Vector2.Distance(transform.position, playerTf.position), momHearingRange))
            {
                _hearingCooldownTimer = hearingAlertCooldown;
                TriggerIfExists("Alert");
                _bridge.TriggerAlert("Mom heard your footsteps! Hold Shift to sneak.", playerTf.position);
            }
        }

        private float GetPatrolDuration()
        {
            var cfg = _bridge != null ? _bridge.GetConfig() : null;
            if (cfg == null) return 12f;
            return parentRole == L3_ParentRole.Mom ? cfg.momPatrolDurationSeconds : cfg.dadPatrolDurationSeconds;
        }

        private float GetWindowDuration()
        {
            var cfg = _bridge != null ? _bridge.GetConfig() : null;
            if (cfg == null) return 10f;
            return parentRole == L3_ParentRole.Mom ? cfg.momCookingWindowSeconds : cfg.dadDozingWindowSeconds;
        }

        private bool MoveTowardWindowSpotStep()
        {
            if (windowSpot == null) return true;
            if (parentRole == L3_ParentRole.Dad)
                return MoveStepToward(windowSpot.position, moveSpeed);

            if (windowDoorway != null && !_hasReachedWindowDoorway)
            {
                if (MoveStepToward(windowDoorway.position, moveSpeed))
                {
                    _hasReachedWindowDoorway = true;
                }
                return false;
            }

            return MoveStepToward(windowSpot.position, moveSpeed);
        }

        private void PatrolStep()
        {
            if (_returningViaDoorway && windowDoorway != null)
            {
                if (MoveStepToward(windowDoorway.position, moveSpeed))
                {
                    _returningViaDoorway = false;
                }
                return;
            }

            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;
            Transform wp = patrolWaypoints[_waypointIndex];
            if (wp == null) return;

            if (MoveStepToward(wp.position, moveSpeed, advanceOnBlock: true))
            {
                _waypointIndex = (_waypointIndex + 1) % patrolWaypoints.Length;
            }
        }

        private bool MoveStepToward(Vector2 target, float speed, bool advanceOnBlock = false)
        {
            if (motor.Seek(target, speed, .35f)) return true;
            if (motor.Blocked && advanceOnBlock) return true;
            if (motor.Direction != Vector2.zero)
            {
                _facingDirection = motor.Direction;
                _currentMoveSpeed = speed;
            }
            return false;
        }

        private Transform GetActivePlayerTransform(out bool isHidden)
        {
            isHidden = false;
            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _player == null) _player = FindFirstObjectByType<L3_WhiteboxPlayer>();

            if (_playerAgent != null)
            {
                isHidden = _playerAgent.IsHidden;
                return _playerAgent.transform;
            }
            if (_player != null)
            {
                isHidden = _player.IsHidden;
                return _player.transform;
            }
            return null;
        }

        private bool CanSeePlayer(out Vector2 playerPos)
        {
            playerPos = Vector2.zero;
            Transform playerTf = GetActivePlayerTransform(out bool isHidden);
            if (playerTf == null || isHidden) return false;

            Vector2 toPlayer = (Vector2)playerTf.position - (Vector2)transform.position;
            if (!ParentPursuit.InView(_facingDirection, toPlayer, ViewRange, visionHalfAngle, catchDistance)) return false;
            if (!HasClearSightLine(playerTf.position)) return false;
            playerPos = playerTf.position;
            return true;
        }

        private bool HasClearSightLine(Vector2 target)
        {
            Vector2 delta = target - (Vector2)transform.position;
            int hitCount = Physics2D.Raycast(transform.position, delta.normalized, _sightFilter, _sightHits, delta.magnitude);
            for (int i = 0; i < hitCount; i++)
            {
                var col = _sightHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform) || col.CompareTag(L3_Constants.PlayerTag)) continue;
                return false;
            }

            return true;
        }

        private void LateUpdate()
        {
            // Run after RoomSlotSortingManager.LateUpdate so sleeping Dad always renders in front of the red sofa
            if (parentRole == L3_ParentRole.Dad && _phase == ParentPhase.AtWindowSpot)
            {
                var sg = GetComponentInChildren<UnityEngine.Rendering.SortingGroup>(true);
                if (sg != null)
                {
                    sg.sortingLayerName = "Characters";
                    sg.sortingOrder = 30500;
                }
                else if (bodyRenderer != null)
                {
                    bodyRenderer.sortingLayerName = "Characters";
                    bodyRenderer.sortingOrder = 30500;
                }
            }
        }

        private void UpdateColor()
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = Color.white;
            }
        }

        private static bool IsPlayerSneaking(GameObject interactor)
        {
            var agent = interactor.GetComponent<L3_PlayerAgent>();
            var wp = interactor.GetComponent<L3_WhiteboxPlayer>();
            return agent != null
                ? (agent.IsSneaking || L3_InputHelper.IsSneaking())
                : (wp != null ? wp.IsSneaking : L3_InputHelper.IsSneaking());
        }

        internal bool IsBehindInReach(Vector2 position, L3_LevelConfig cfg)
        {
            Vector2 offset = position - (Vector2)transform.position;
            return offset.sqrMagnitude >= 0.01f && offset.sqrMagnitude <= cfg.pickpocketRange * cfg.pickpocketRange &&
                Vector2.Angle(-_facingDirection, offset) <= cfg.pickpocketBehindAngle * 0.5f &&
                HasClearSightLine(position);
        }

        #region IL3_Interactable

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (_alreadyPickpocketed)
                return $"{parentRole} (already robbed)";

            if (_phase != ParentPhase.AtWindowSpot)
                return $"{parentRole} (patrolling, wait)";

            return $"[E] Steal from behind (hold Shift)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !_alreadyPickpocketed;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || _alreadyPickpocketed || interactor == null) return;
            var cfg = bridge.GetConfig();

            if (_phase != ParentPhase.AtWindowSpot)
            {
                HandlePickpocketFailure(bridge, interactor.transform.position, $"{parentRole} is patrolling. You cannot steal now!");
                return;
            }

            float reach = parentRole == L3_ParentRole.Dad ? cfg.pickpocketRange + 0.7f : cfg.pickpocketRange;
            if (Vector2.Distance(interactor.transform.position, transform.position) > reach ||
                (parentRole != L3_ParentRole.Dad && !HasClearSightLine(interactor.transform.position)))
            {
                bridge.Notify($"Too far! Get closer to {parentRole} and press E.");
                return;
            }

            // Dad is fast asleep on the sofa (backrest blocks walking behind him), so holding Shift from any side/front succeeds;
            // Mom is awake cooking, so sneak behind her back while holding Shift.
            bool angleOk = parentRole == L3_ParentRole.Dad || IsBehindInReach(interactor.transform.position, cfg);
            if (!IsPlayerSneaking(interactor) || !angleOk)
            {
                HandlePickpocketFailure(bridge, interactor.transform.position, parentRole == L3_ParentRole.Dad
                    ? "Failed! Hold Shift to sneak while stealing from sleeping Dad."
                    : $"Failed! Hold Shift and sneak behind {parentRole} first.");
                return;
            }

            if (bridge.TryAddItem(pickpocketReward))
            {
                _alreadyPickpocketed = true;
                UpdateColor();
                bridge.Notify($"Success! Stole {L3_Constants.GetItemDisplayName(pickpocketReward)} from {parentRole}.");
            }
        }

        private void HandlePickpocketFailure(L3_CoreBridge bridge, Vector2 playerPosition, string reason)
        {
            if (GameTestMode.NpcAggroDisabled)
            {
                bridge.Notify("Test mode: NPC detection is off. Alert ignored.");
                return;
            }
            if (bridge.GetConfig().pickpocketFailTriggersImmediateCapture)
            {
                bridge.TriggerCaught(reason);
            }
            else
            {
                EnterAlert(playerPosition);
                bridge.TriggerAlert(reason, playerPosition);
            }
        }

        #endregion
    }
}
