// SWE 305 House Arrest - Level 3
// Alice patrols the upstairs hall and her bedroom.
// Sees player -> runs to tell parents (unless bribed or player is Mia).
// Bribe with Cake (#15) -> sets Alice_Bribed flag & grants the garage remote.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_AliceBribeInteractable : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_waypointIndex), ref _waypointIndex);
            d.Field(nameof(_roomVisit), ref _roomVisit);
            d.Field(nameof(_facing), ref _facing);
            d.Field(nameof(_snitchCooldownTimer), ref _snitchCooldownTimer);
            d.Field(nameof(_runningToReport), ref _runningToReport);
            d.Position(this);
        }

        [Header("Patrol & Bounds")]
        [SerializeField] private Transform[] wanderWaypoints;
        [SerializeField] private Transform bedroomDoor;
        [SerializeField] private float moveSpeed = 1.7f;
        [SerializeField] private float reportRunSpeed = 3.4f;
        [SerializeField] private float snitchCooldown = 5f;
        [SerializeField] private bool clampToBounds = true;
        [SerializeField] private Vector2 boundsMin = new Vector2(-6.0f, -4.5f);
        [SerializeField] private Vector2 boundsMax = new Vector2(0.0f, 17.0f);
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color bribedColor = new Color(0.95f, 0.7f, 0.9f);
        [SerializeField] private Sprite emoteAlertSprite;
        [SerializeField] private Sprite emoteHeartSprite;
        [SerializeField] private AudioClip footstepClip;

        private AudioSource _sfxSource;
        private float _nextStepSoundTime;

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _player;
        private Animator _animator;
        private SpriteRenderer _emoteRenderer;
        private float _emoteHideTime;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
        private ContactFilter2D _wallFilter;
        private Vector3 _initialPosition;
        private Color _initialColor = Color.white;
        private int _waypointIndex;
        private Vector2 _facing = Vector2.down;
        private float _snitchCooldownTimer;
        private bool _runningToReport;
        private enum RoomVisit { None, Approach, Enter, Leave }
        private RoomVisit _roomVisit;
        private DoorController _roomDoor;
        private Vector2 _doorCenter;
        private Vector2 _hallAtDoor;
        private Vector2 _insideBedroom;
        private bool _showingDoorOpen;


        public void ConfigureWaypoints(Transform[] waypoints)
        {
            wanderWaypoints = waypoints;
        }

        public void ConfigureBedroomDoor(Transform door) => bedroomDoor = door;

        public void ConfigureBounds(Vector2 min, Vector2 max)
        {
            clampToBounds = true;
            boundsMin = min;
            boundsMax = max;
        }

        public void ConfigureFeedback(Sprite alertSprite, Sprite heartSprite, AudioClip stepAudio = null)
        {
            emoteAlertSprite = alertSprite;
            emoteHeartSprite = heartSprite;
            if (stepAudio != null) footstepClip = stepAudio;
        }

        private void OnDisable()
        {
            RestoreDoorVisual();
            if (_sfxSource != null && _sfxSource.isPlaying) _sfxSource.Stop();
        }

        private void Awake()
        {
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            if (footstepClip == null)
            {
                var p = FindFirstObjectByType<L3_PickpocketWindowScheduler>();
                if (p != null) footstepClip = p.FootstepClip;
            }
            _player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            _animator = GetComponentInChildren<Animator>();
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null) _initialColor = bodyRenderer.color;
            _initialPosition = transform.position;
            _wallFilter = new ContactFilter2D { useTriggers = false };
            if (bedroomDoor != null && bedroomDoor.TryGetComponent(out _roomDoor) &&
                _roomDoor.solidCollider != null && wanderWaypoints != null && wanderWaypoints.Length > 0)
            {
                var solidDoor = _roomDoor.solidCollider;
                _doorCenter = solidDoor.transform.TransformPoint(solidDoor.offset);
                _hallAtDoor = new Vector2(wanderWaypoints[0].position.x, _doorCenter.y);
                _insideBedroom = _doorCenter + Vector2.right * 1.6f;
                boundsMax.x = Mathf.Max(boundsMax.x, _insideBedroom.x);
            }

            var emoteGo = new GameObject("L3_AliceEmote");
            emoteGo.transform.SetParent(transform, false);
            float invScale = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;
            emoteGo.transform.localPosition = new Vector3(0f, 1.3f * invScale, 0f);
            _emoteRenderer = emoteGo.AddComponent<SpriteRenderer>();
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            _emoteRenderer.sortingLayerName = useCharLayer ? "Characters" : "Default";
            _emoteRenderer.sortingOrder = useCharLayer ? 32000 : 1525;
            _emoteRenderer.enabled = false;
        }

        public void ResetForNewRun()
        {
            transform.position = _initialPosition;
            _waypointIndex = 0;
            _roomVisit = RoomVisit.None;
            RestoreDoorVisual();
            _snitchCooldownTimer = 0f;
            _runningToReport = false;
            _facing = Vector2.down;
            _emoteHideTime = 0f;
            if (_emoteRenderer != null) _emoteRenderer.enabled = false;
            if (bodyRenderer != null) bodyRenderer.color = _initialColor;
        }

        internal void CancelReportAfterCapture()
        {
            if (!_runningToReport) return;
            _runningToReport = false;
            _snitchCooldownTimer = snitchCooldown;
            if (_roomDoor != null && transform.position.x > _hallAtDoor.x + 0.35f)
                _roomVisit = RoomVisit.Leave;
            if (_emoteRenderer != null) _emoteRenderer.enabled = false;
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

        private void Update()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            if (_runningToReport)
            {
                if (GameTestMode.NpcAggroDisabled)
                {
                    _runningToReport = false;
                    _snitchCooldownTimer = snitchCooldown;
                }
                else
                {
                    RunToReport();
                    return;
                }
            }
            WanderStep();

            if (_emoteRenderer != null && _emoteRenderer.enabled && Time.time >= _emoteHideTime)
            {
                _emoteRenderer.enabled = false;
            }

            if (_snitchCooldownTimer > 0f)
            {
                _snitchCooldownTimer -= Time.deltaTime;
                return;
            }

            if (GameTestMode.NpcAggroDisabled) return;
            if (_bridge.GetFlag(L3_Constants.FlagAliceBribed) || _bridge.IsImmuneToAliceAndDoge())
                return;

            CheckSeePlayerAndSnitch();
        }

        private void WanderStep()
        {
            if (wanderWaypoints == null || wanderWaypoints.Length == 0) return;
            Transform wp = wanderWaypoints[_waypointIndex];
            if (wp == null) return;
            bool visiting = _roomVisit != RoomVisit.None;
            Vector2 target = visiting
                ? (_roomVisit == RoomVisit.Enter ? _insideBedroom : _hallAtDoor)
                : (Vector2)wp.position;
            Vector2 pos = transform.position;
            Vector2 delta = target - pos;
            if (delta.sqrMagnitude < 0.04f)
            {
                if (visiting)
                    _roomVisit = _roomVisit == RoomVisit.Leave ? RoomVisit.None : _roomVisit + 1;
                else
                {
                    if (_waypointIndex == 0 && _roomDoor != null)
                        _roomVisit = RoomVisit.Approach;
                    _waypointIndex = (_waypointIndex + 1) % wanderWaypoints.Length;
                }
                return;
            }

            Vector2 dir = delta.normalized;
            float step = Mathf.Min(delta.magnitude, moveSpeed * Time.deltaTime);
            if (IsBlockedByWall(pos, dir, step + 0.45f, visiting))
            {
                if (visiting)
                    _roomVisit = _roomVisit == RoomVisit.Enter ? RoomVisit.Leave : RoomVisit.None;
                else
                    _waypointIndex = (_waypointIndex + 1) % wanderWaypoints.Length;
                return;
            }

            Move(dir, step);
        }

        private void RunToReport()
        {
            if (GameTestMode.NpcAggroDisabled)
            {
                _runningToReport = false;
                return;
            }
            Transform reportPoint = wanderWaypoints != null && wanderWaypoints.Length > 0
                ? wanderWaypoints[wanderWaypoints.Length - 1] : null;
            bool exitBedroom = _roomDoor != null && transform.position.x > _hallAtDoor.x + 0.35f;
            Vector2 delta = exitBedroom ? _hallAtDoor - (Vector2)transform.position
                : reportPoint != null ? reportPoint.position - transform.position : Vector3.zero;
            float step = Mathf.Min(delta.magnitude, reportRunSpeed * Time.deltaTime);
            if (delta.sqrMagnitude > 0.09f && !IsBlockedByWall(transform.position, delta.normalized, step + 0.3f, exitBedroom))
            {
                Move(delta.normalized, step);
                return;
            }

            _runningToReport = false;
            _snitchCooldownTimer = snitchCooldown;
            ShowEmote(emoteAlertSprite, 2.8f);
            if (_animator != null && _animator.runtimeAnimatorController != null)
                _animator.SetTrigger("Shout");
            _bridge.TriggerAlert("Alice yells for Mom and Dad! Mom is coming upstairs!", transform.position);
        }

        private void Move(Vector2 dir, float step)
        {
            Vector2 next = (Vector2)transform.position + dir * step;
            if (clampToBounds)
            {
                next.x = Mathf.Clamp(next.x, boundsMin.x, boundsMax.x);
                next.y = Mathf.Clamp(next.y, boundsMin.y, boundsMax.y);
            }

            _facing = dir;
            if (bodyRenderer != null && Mathf.Abs(_facing.x) > 0.05f)
            {
                bodyRenderer.flipX = _facing.x > 0f;
            }
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            if (_roomDoor != null && Mathf.Abs(next.x - _doorCenter.x) < 0.85f &&
                Mathf.Abs(next.y - _doorCenter.y) < 0.45f)
            {
                _roomDoor.ApplyDoorVisual(true);
                _showingDoorOpen = true;
            }
            else RestoreDoorVisual();

            if (_sfxSource != null && footstepClip != null && Time.time >= _nextStepSoundTime
                && (L3_FloorController.Instance == null || L3_FloorController.CurrentFloor == L3_FloorId.Upstairs))
            {
                Transform pTf = _playerAgent != null ? _playerAgent.transform : (_player != null ? _player.transform : null);
                if (pTf != null)
                {
                    float sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat("HouseArrest.SfxVolume", 1f));
                    float falloff = Mathf.Clamp01(1f - Vector2.Distance(transform.position, pTf.position) / 12f) * sfxVol;
                    if (falloff > 0.01f) _sfxSource.PlayOneShot(footstepClip, 0.45f * falloff);
                }
                _nextStepSoundTime = Time.time + 0.45f;
            }
        }

        private void RestoreDoorVisual()
        {
            if (!_showingDoorOpen) return;
            _showingDoorOpen = false;
            if (_roomDoor != null) _roomDoor.ApplyDoorVisual(_roomDoor.isOpen);
        }

        private bool IsBlockedByWall(Vector2 origin, Vector2 dir, float distance, bool crossingBedroomDoor)
        {
            int count = Physics2D.CircleCast(origin, 0.3f, dir, _wallFilter, _hits, distance);
            for (int i = 0; i < count; i++)
            {
                var col = _hits[i].collider;
                if (col == null || col.gameObject == gameObject || col.CompareTag(L3_Constants.PlayerTag)) continue;
                if (crossingBedroomDoor && _roomDoor != null && col == _roomDoor.solidCollider) continue;
                return true;
            }
            return false;
        }

        private void CheckSeePlayerAndSnitch()
        {
            if (GameTestMode.NpcAggroDisabled) return;
            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _player == null) _player = FindFirstObjectByType<L3_WhiteboxPlayer>();

            Transform playerTf = null;
            if (_playerAgent != null)
            {
                if (_playerAgent.IsHidden) return;
                playerTf = _playerAgent.transform;
            }
            else if (_player != null)
            {
                if (_player.IsHidden) return;
                playerTf = _player.transform;
            }
            if (playerTf == null) return;

            var cfg = _bridge.GetConfig();
            Vector2 toPlayer = (Vector2)playerTf.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            if (dist > cfg.aliceVisionRange || dist < 0.01f) return;

            if (Vector2.Angle(_facing, toPlayer.normalized) <= cfg.aliceVisionAngle * 0.5f)
            {
                // Solid wall occlusion check so Alice cannot snitch through walls
                int hitCount = Physics2D.Raycast(transform.position, toPlayer.normalized, _wallFilter, _hits, dist);
                for (int i = 0; i < hitCount; i++)
                {
                    var col = _hits[i].collider;
                    if (col == null || col.gameObject == gameObject || col.CompareTag(L3_Constants.PlayerTag)) continue;
                    return;
                }

                _runningToReport = true;
                _roomVisit = RoomVisit.None;
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    _animator.SetTrigger("Spot");
                }
                ShowEmote(emoteAlertSprite, 2.2f);
                _bridge.Notify("Alice saw you and is calling Mom upstairs!");
            }
        }

        #region IL3_Interactable

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (bridge.GetFlag(L3_Constants.FlagAliceBribed))
                return "Alice (bribed, will not tell)";

            if (bridge.HasItem(L3_ItemId.Cake))
                return "[E] Trade Cake for Garage Remote";

            return bridge.IsImmuneToAliceAndDoge()
                ? "Alice (will not tell on Mia; wants Cake)"
                : "Alice (will tell on you! Wants Cake)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;

            if (bridge.GetFlag(L3_Constants.FlagAliceBribed))
            {
                bridge.Notify("Alice whispers: You have the Garage Remote. Do not tell Mom and Dad!");
                return;
            }

            if (!bridge.HasItem(L3_ItemId.Cake))
            {
                bridge.Notify("Alice: Bring me the Cake from the fridge, or I will call Mom and Dad!");
                return;
            }

            bridge.ConsumeItem(L3_ItemId.Cake);
            if (_runningToReport && _roomDoor != null && transform.position.x > _hallAtDoor.x + 0.35f)
                _roomVisit = RoomVisit.Leave;
            _runningToReport = false;
            bridge.SetFlag(L3_Constants.FlagAliceBribed, true);
            bridge.TryAddItem(L3_ItemId.GarageRemote);
            if (bodyRenderer != null) bodyRenderer.color = bribedColor;
            ShowEmote(emoteHeartSprite, 3.0f);
            bridge.Notify("Alice is bribed! She slips you the Garage Remote.");
        }

        #endregion
    }
}
