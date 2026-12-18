// SWE 305 House Arrest - Level 3
// Schedules L3's signature pickpocket windows for Mom (Kitchen cooking -> MomBackupKey #13)
// and Dad (Living Room TV/dozing -> GarageRemote #17).
// 4-state AI: Patrol -> MovingToWindow (vision active) -> AtWindowSpot (full window timer starts on arrival!)
// plus Investigating state reacting to OnAlertTriggered (cameras, Alice, Doge, hearing, failed pickpockets).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace HouseArrest.L3
{
    public enum L3_ParentRole
    {
        Mom, // Kitchen cooking window -> MomBackupKey (13)
        Dad  // Living Room TV/dozing window -> GarageRemote (17)
    }

    [RequireComponent(typeof(Collider2D))]
    public class L3_PickpocketWindowScheduler : MonoBehaviour, IL3_Interactable
    {
        private enum ParentPhase
        {
            Patrol,
            MovingToWindow,
            AtWindowSpot,
            Investigating,
            Alert,
            Chase,
            Catch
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
        [SerializeField] private float chaseSpeed = 2.65f;

        [Header("Detection & Chase (Aligned with L2)")]
        [SerializeField] private float visionRange = 3.8f;
        [SerializeField] private float visionHalfAngle = 45f;
        [SerializeField] private float momHearingRange = 5.5f;
        [SerializeField] private float hearingAlertCooldown = 4f;
        [SerializeField] private float alertPauseDuration = 0.45f;
        [SerializeField] private float loseSightDuration = 2.0f;
        [SerializeField] private float catchDistance = 0.95f;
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
        private Tilemap _windowGround;
        private List<Vector2> _windowPath;
        private int _windowPathIndex;
        private float _hearingCooldownTimer;
        private float _sightResumeGraceTimer;
        private float _currentMoveSpeed;
        private float _lastSeenPlayerTime = -99f;
        private float _nextStepSoundTime;
        private float _lastAlertNotifyTime = -99f;
        private Vector2 _investigateTarget;
        private Vector2 _lastSeenPlayerPos;
        private Vector2 _facingDirection = Vector2.down;
        private SpriteRenderer _emoteRenderer;
        private AudioSource _sfxSource;
        private AudioSource _loopSource;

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
                chaseSpeed = 2.6f;
            }
            else
            {
                visionRange = 5.0f;
                visionHalfAngle = 50f;
                moveSpeed = 1.55f;
                chaseSpeed = 2.5f;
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
            _sightFilter = new ContactFilter2D { useTriggers = false };
            SetupVisionConeRenderer();
            SetupEmoteAndAudio();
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
            if (_bridge != null)
            {
                _bridge.OnAlertTriggered -= HandleAlertTriggered;
            }
            if (_loopSource != null && _loopSource.isPlaying) _loopSource.Stop();
            if (_sfxSource != null && _sfxSource.isPlaying) _sfxSource.Stop();
        }

        private void OnDestroy()
        {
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
            if (_phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch) return;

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
            transform.position = _initialPosition;
            _facingDirection = Vector2.down;
            _waypointIndex = 0;
            _phase = ParentPhase.Patrol;
            _inPickpocketWindow = false;
            _hasReachedWindowDoorway = false;
            _returningViaDoorway = false;
            _alreadyPickpocketed = false;
            _stateTimer = GetPatrolDuration();
            _movingToWindowElapsed = 0f;
            _windowPath = null;
            _hearingCooldownTimer = 0f;
            _sightResumeGraceTimer = 0f;
            _lastSeenPlayerTime = -99f;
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

        private void Update()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            // F1 test mode: NPC aggro off — drop any active alert/chase and keep patrolling.
            if (GameTestMode.NpcAggroDisabled && (_phase == ParentPhase.Alert || _phase == ParentPhase.Chase || _phase == ParentPhase.Catch))
            {
                _phase = ParentPhase.Patrol;
                _inPickpocketWindow = false;
                _stateTimer = GetPatrolDuration();
                SetBoolIfExists("IsChasing", false);
                UpdateColor();
            }

            if (_sightResumeGraceTimer > 0f)
            {
                _sightResumeGraceTimer = Mathf.Max(0f, _sightResumeGraceTimer - Time.deltaTime);
            }

            _currentMoveSpeed = 0f;

            switch (_phase)
            {
                case ParentPhase.Patrol:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f && windowSpot != null)
                    {
                        _phase = ParentPhase.MovingToWindow;
                        _inPickpocketWindow = false;
                        _hasReachedWindowDoorway = windowDoorway == null;
                        _returningViaDoorway = false;
                        _movingToWindowElapsed = 0f;
                        _windowPath = null;
                        UpdateColor();
                    }
                    else
                    {
                        PatrolStep();
                    }
                    CheckActiveDetection();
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
                                ? "【扒窃窗口】Mom 正在厨房背身做饭！静步(Shift)绕后按 E 可偷备用钥匙。"
                                : "【扒窃窗口】Dad 正在客厅看电视打瞌睡！静步(Shift)绕后按 E 可偷车库遥控器。";
                            _bridge.Notify(hint);
                        }
                    }
                    else if (_movingToWindowElapsed > (parentRole == L3_ParentRole.Dad ? 22f : 14f))
                    {
                        // Safety valve: never deadlock indefinitely in MovingToWindow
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
                        CheckActiveDetection();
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
                    CheckActiveDetection();
                    if (_stateTimer <= 0f)
                    {
                        _phase = ParentPhase.Patrol;
                        _stateTimer = GetPatrolDuration();
                        SetBoolIfExists("IsChasing", false);
                        UpdateColor();
                    }
                    break;

                case ParentPhase.Alert:
                    _stateTimer -= Time.deltaTime;
                    if (CanSeePlayer(out Vector2 alertSeenPos))
                    {
                        _lastSeenPlayerPos = alertSeenPos;
                        _lastSeenPlayerTime = Time.time;
                        Vector2 toP = alertSeenPos - (Vector2)transform.position;
                        if (toP.sqrMagnitude > 0.01f) _facingDirection = toP.normalized;
                    }
                    if (_stateTimer <= 0f)
                    {
                        if (Time.time - _lastSeenPlayerTime <= 0.35f)
                        {
                            EnterChase();
                        }
                        else
                        {
                            _phase = ParentPhase.Investigating;
                            _investigateTarget = _lastSeenPlayerPos;
                            _stateTimer = alertInvestigateDuration;
                            UpdateColor();
                        }
                    }
                    break;

                case ParentPhase.Chase:
                    if (CanSeePlayer(out Vector2 chaseSeenPos))
                    {
                        _lastSeenPlayerPos = chaseSeenPos;
                        _lastSeenPlayerTime = Time.time;
                    }

                    Transform activePlayer = GetActivePlayerTransform(out bool playerHidden);
                    if (activePlayer != null && !playerHidden && Vector2.Distance(transform.position, activePlayer.position) <= catchDistance
                        && HasClearSightLine(activePlayer.position))
                    {
                        _phase = ParentPhase.Catch;
                        _stateTimer = 0.25f;
                        SetBoolIfExists("IsChasing", false);
                        TriggerIfExists("Catch");
                        UpdateColor();
                        break;
                    }

                    if (Time.time - _lastSeenPlayerTime > loseSightDuration)
                    {
                        _phase = ParentPhase.Investigating;
                        _investigateTarget = _lastSeenPlayerPos;
                        _stateTimer = alertInvestigateDuration;
                        SetBoolIfExists("IsChasing", false);
                        UpdateColor();
                        break;
                    }

                    MoveStepToward(_lastSeenPlayerPos, chaseSpeed, advanceOnBlock: false);
                    break;

                case ParentPhase.Catch:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _phase = ParentPhase.Patrol;
                        _stateTimer = GetPatrolDuration();
                        SetBoolIfExists("IsChasing", false);
                        _bridge.TriggerCaught($"{parentRole} 追捕抓到你");
                        UpdateColor();
                    }
                    break;
            }

            UpdateAnimatorAndFacing();
            UpdateVisionConeVisual();
            UpdateEmoteAndAudioFeedback();
        }

        private void EnterAlert(Vector2 seenPos)
        {
            if (GameTestMode.NpcAggroDisabled) return;
            _phase = ParentPhase.Alert;
            _inPickpocketWindow = false;
            _lastSeenPlayerPos = seenPos;
            _lastSeenPlayerTime = Time.time;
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
                _bridge?.Notify($"【警觉】{parentRole} 发现你了！快跑或找柜子躲起来！");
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
            // Match L2Sound: mute downstairs audio completely when player is upstairs
            if (L3_FloorController.Instance != null && L3_FloorController.CurrentFloor != L3_FloorId.Downstairs)
                return 0f;
            Transform p = GetActivePlayerTransform(out _);
            if (p == null) return 0f;
            return Mathf.Clamp01(1f - Vector2.Distance(transform.position, p.position) / 12f);
        }

        private void CheckActiveDetection()
        {
            if (GameTestMode.NpcAggroDisabled) return;
            if (_sightResumeGraceTimer <= 0f)
            {
                CheckDirectSightCapture();
            }
            if (parentRole == L3_ParentRole.Mom)
            {
                CheckMomHearing();
            }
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

        private float RaycastWallDistance(Vector2 origin, Vector2 dir, float maxDistance)
        {
            int hitCount = Physics2D.Raycast(origin, dir, _sightFilter, _sightHits, maxDistance);
            float nearest = maxDistance;
            for (int i = 0; i < hitCount; i++)
            {
                var col = _sightHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform) || col.CompareTag(L3_Constants.PlayerTag)) continue;
                if (_sightHits[i].distance < nearest) nearest = _sightHits[i].distance;
            }
            return nearest;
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

            const int segments = 12;
            visionConeLine.positionCount = segments + 2;
            Vector3 origin = transform.position;
            visionConeLine.SetPosition(0, origin);

            Vector2 forward = _facingDirection.sqrMagnitude > 0.001f ? _facingDirection.normalized : Vector2.down;
            float baseDeg = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float rad = (baseDeg - visionHalfAngle + t * (visionHalfAngle * 2f)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                float rayDist = RaycastWallDistance(origin, dir, visionRange);
                visionConeLine.SetPosition(i + 1, origin + (Vector3)(dir * rayDist));
            }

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
            if (Vector2.Distance(transform.position, playerTf.position) <= momHearingRange)
            {
                _hearingCooldownTimer = hearingAlertCooldown;
                TriggerIfExists("Alert");
                _bridge.TriggerAlert("Mom 听到了你的脚步声（请按住 Shift 静步）！", playerTf.position);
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

        private bool IsBlockedByWall(Vector2 origin, Vector2 dir, float dist)
        {
            // Proactively open unlocked interior doors slightly ahead of the parent
            int doorHits = Physics2D.CircleCast(origin, 0.3f, dir, _sightFilter, _sightHits, Mathf.Max(dist, 0.85f));
            for (int i = 0; i < doorHits; i++)
            {
                var col = _sightHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform) || col.CompareTag(L3_Constants.PlayerTag)) continue;
                var door = col.GetComponentInParent<DoorController>();
                if (door != null && !door.isLocked && !door.isOpen && !door.gameObject.name.Contains("Door_Front"))
                {
                    // NPCs ignore needsLockpick just like L2: open the door physically without unlocking player lockpick requirement
                    door.isOpen = true;
                    door.ApplyDoorState();
                }
            }

            int count = Physics2D.CircleCast(origin, 0.3f, dir, _sightFilter, _sightHits, dist);
            for (int i = 0; i < count; i++)
            {
                var col = _sightHits[i].collider;
                if (col == null || col.transform.IsChildOf(transform) || col.CompareTag(L3_Constants.PlayerTag)) continue;
                if (!col.enabled || col.isTrigger) continue;
                return true;
            }
            return false;
        }

        private bool MoveTowardWindowSpotStep()
        {
            if (windowSpot == null) return true;
            if (parentRole == L3_ParentRole.Dad)
                return FollowPathToSofa();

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

        private bool FollowPathToSofa()
        {
            if (_windowPath == null)
            {
                Vector2 seat = windowSpot.position;
                if (_windowGround == null)
                {
                    foreach (var tilemap in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
                    {
                        if (tilemap.name != "Ground" || !tilemap.HasTile(tilemap.WorldToCell(seat))) continue;
                        _windowGround = tilemap;
                        break;
                    }
                }

                if (_windowGround == null) return MoveStepToward(seat, moveSpeed);
                _windowPath = L2Grid.FindPath(_windowGround, transform.position, seat);
                _windowPathIndex = 0;
            }

            if (_windowPathIndex < _windowPath.Count)
            {
                // Grid waypoints already account for furniture. The local obstacle lookahead
                // can stall on the inside of a narrow turn, so reach each corner before turning.
                Vector2 position = transform.position;
                Vector2 waypoint = _windowPath[_windowPathIndex];
                Vector2 next = Vector2.MoveTowards(position, waypoint, moveSpeed * Time.deltaTime);
                Vector2 travelled = next - position;
                if (travelled.sqrMagnitude > 0.00001f)
                {
                    _facingDirection = travelled.normalized;
                    _currentMoveSpeed = moveSpeed;
                    transform.position = new Vector3(next.x, next.y, transform.position.z);
                }
                if ((next - waypoint).sqrMagnitude < 0.0025f) _windowPathIndex++;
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
            Vector2 pos = transform.position;
            Vector2 delta = target - pos;
            if (delta.sqrMagnitude <= 0.35f * 0.35f) return true;

            Vector2 dir = delta.normalized;
            float step = Mathf.Min(speed * Time.deltaTime, delta.magnitude);
            if (IsBlockedByWall(pos, dir, step + 0.35f))
            {
                Vector2 altX = new Vector2(Mathf.Sign(delta.x), 0f);
                Vector2 altY = new Vector2(0f, Mathf.Sign(delta.y));
                if (Mathf.Abs(delta.x) > 0.1f && !IsBlockedByWall(pos, altX, step + 0.35f))
                {
                    dir = altX;
                }
                else if (Mathf.Abs(delta.y) > 0.1f && !IsBlockedByWall(pos, altY, step + 0.35f))
                {
                    dir = altY;
                }
                else
                {
                    return advanceOnBlock;
                }
            }

            _facingDirection = dir;
            _currentMoveSpeed = speed;
            transform.position = new Vector3(pos.x + dir.x * step, pos.y + dir.y * step, transform.position.z);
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
            float dist = toPlayer.magnitude;
            if (dist > visionRange || dist < 0.01f) return false;

            float angle = Vector2.Angle(_facingDirection, toPlayer.normalized);
            if (angle > visionHalfAngle) return false;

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

        private void CheckDirectSightCapture()
        {
            if (CanSeePlayer(out Vector2 seenPos))
            {
                EnterAlert(seenPos);
            }
        }

        private void UpdateColor()
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = IsPickpocketWindowActive ? windowOpenColor : patrolColor;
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
                return $"{parentRole}（道具已偷取）";

            if (_phase != ParentPhase.AtWindowSpot)
                return $"{parentRole} 正在巡逻（等待扒窃窗口）";

            return $"[Shift + 绕后 + E] 扒窃 {parentRole} 的【{L3_Constants.GetItemDisplayName(pickpocketReward)}】";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !_alreadyPickpocketed;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || _alreadyPickpocketed || interactor == null) return;
            var cfg = bridge.GetConfig();

            if (_phase != ParentPhase.AtWindowSpot)
            {
                HandlePickpocketFailure(bridge, interactor.transform.position, $"{parentRole} 正在巡逻，现在不能扒窃！");
                return;
            }

            if (Vector2.Distance(interactor.transform.position, transform.position) > cfg.pickpocketRange ||
                !HasClearSightLine(interactor.transform.position))
            {
                bridge.Notify($"距离太远！请再靠近 {parentRole} 背后一些再按 E。");
                return;
            }

            if (!IsPlayerSneaking(interactor) || !IsBehindInReach(interactor.transform.position, cfg))
            {
                HandlePickpocketFailure(bridge, interactor.transform.position, $"扒窃失败！必须按住 Shift 静步并绕到 {parentRole} 背后！");
                return;
            }

            if (bridge.TryAddItem(pickpocketReward))
            {
                _alreadyPickpocketed = true;
                UpdateColor();
                bridge.Notify($"扒窃成功！从 {parentRole} 身上偷到了【{L3_Constants.GetItemDisplayName(pickpocketReward)}】！");
            }
        }

        private void HandlePickpocketFailure(L3_CoreBridge bridge, Vector2 playerPosition, string reason)
        {
            if (GameTestMode.NpcAggroDisabled)
            {
                bridge.Notify("测试模式：NPC 索敌已关闭，忽略扒窃失败警报。");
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
