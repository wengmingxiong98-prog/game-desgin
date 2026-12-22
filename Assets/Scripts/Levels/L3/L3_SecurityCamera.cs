// SWE 305 House Arrest - Level 3
// Fixed sweeping security camera (L3 has x3).
// Features: oscillating vision cone, suspicion buildup,
// runtime visual cone rendering, and Sock (#19) blinding for 30 seconds.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_SecurityCamera : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_sweepTimer), ref _sweepTimer);
            d.Field(nameof(_currentAngle), ref _currentAngle);
            d.Field(nameof(_suspicionSeconds), ref _suspicionSeconds);
            d.Clock(nameof(_blindUntilTime), ref _blindUntilTime);
            d.Field(nameof(_alertSentThisSpotting), ref _alertSentThisSpotting);
        }

        [Header("Camera Sweep Settings")]
        [SerializeField] private string cameraLabel = "Camera";
        [SerializeField] private float baseAngleDegrees = -90f;
        [SerializeField] private float sweepHalfAngle = 45f;
        [SerializeField] private float sweepSpeed = 1.0f;
        [SerializeField] private float visionRange = 5.5f;
        [SerializeField] private float coneHalfAngle = 22f;

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private LineRenderer coneOutline;
        [SerializeField] private Color normalConeColor = new Color(1f, 0.9f, 0.2f, 0.75f);
        [SerializeField] private Color alertConeColor = new Color(1f, 0.2f, 0.2f, 0.9f);
        [SerializeField] private Color blindedColor = new Color(0.5f, 0.5f, 0.55f, 0.5f);

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _cachedPlayer;
        private float _sweepTimer;
        private float _currentAngle;
        private float _suspicionSeconds;
        private float _blindUntilTime = -10f;
        private bool _alertSentThisSpotting;
        private Material _runtimeConeMat;

        public bool IsBlinded => Time.time < _blindUntilTime;
        public float BlindRemainingSeconds => Mathf.Max(0f, _blindUntilTime - Time.time);
        public float SuspicionNormalized
        {
            get
            {
                float maxSec = _bridge != null ? Mathf.Max(0.1f, _bridge.GetConfig().cameraAlertSeconds) : 2f;
                return Mathf.Clamp01(_suspicionSeconds / maxSec);
            }
        }

        public void Configure(string label, float baseAngle, float sweepHalf, float speed, float range, float coneHalf)
        {
            cameraLabel = label;
            baseAngleDegrees = baseAngle;
            sweepHalfAngle = sweepHalf;
            sweepSpeed = speed;
            visionRange = range;
            coneHalfAngle = coneHalf;
        }

        private void Awake()
        {
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _cachedPlayer = FindFirstObjectByType<L3_WhiteboxPlayer>();
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();

            SetupConeRenderer();
        }

        private void SetupConeRenderer()
        {
            if (coneOutline == null)
            {
                coneOutline = GetComponent<LineRenderer>();
                if (coneOutline == null) coneOutline = gameObject.AddComponent<LineRenderer>();
            }
            coneOutline.useWorldSpace = true;
            coneOutline.loop = true;
            coneOutline.startWidth = 0.05f;
            coneOutline.endWidth = 0.05f;
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            coneOutline.sortingLayerName = useCharLayer ? "Characters" : "Default";
            coneOutline.sortingOrder = useCharLayer ? 31000 : 1510;
            if (coneOutline.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _runtimeConeMat = new Material(shader);
                    coneOutline.sharedMaterial = _runtimeConeMat;
                }
            }
        }

        private void OnDestroy()
        {
            if (_runtimeConeMat != null) Destroy(_runtimeConeMat);
        }

        public void ResetForNewRun()
        {
            _sweepTimer = 0f;
            _currentAngle = baseAngleDegrees;
            _blindUntilTime = -10f;
            _suspicionSeconds = 0f;
            _alertSentThisSpotting = false;
            UpdateVisuals(false);
        }

        private void Update()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            if (IsBlinded)
            {
                _suspicionSeconds = 0f;
                _alertSentThisSpotting = false;
                UpdateVisuals(false);
                return;
            }

            // Ping-pong sweep
            _sweepTimer += Time.deltaTime * sweepSpeed;
            _currentAngle = baseAngleDegrees + Mathf.Sin(_sweepTimer) * sweepHalfAngle;

            bool seesPlayer = !GameTestMode.NpcAggroDisabled && CheckPlayerInCone();
            if (GameTestMode.NpcAggroDisabled)
            {
                _suspicionSeconds = 0f;
                _alertSentThisSpotting = false;
            }
            float alertTime = Mathf.Max(0.2f, _bridge.GetConfig().cameraAlertSeconds);

            if (seesPlayer)
            {
                _suspicionSeconds += Time.deltaTime;
                if (_suspicionSeconds >= alertTime && !_alertSentThisSpotting)
                {
                    _alertSentThisSpotting = true;
                    if (_bridge.GetConfig().cameraFullTriggersImmediateCapture)
                    {
                        _bridge.TriggerCaught($"{cameraLabel} caught you");
                    }
                    else
                    {
                        _bridge.TriggerAlert($"{cameraLabel} spotted you and is calling your parents!", transform.position);
                    }
                    _suspicionSeconds = 0f;
                }
            }
            else
            {
                _suspicionSeconds = Mathf.Max(0f, _suspicionSeconds - Time.deltaTime * 1.5f);
                if (_suspicionSeconds <= 0.01f) _alertSentThisSpotting = false;
            }

            UpdateVisuals(seesPlayer);
        }

        private bool CheckPlayerInCone()
        {
            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _cachedPlayer == null) _cachedPlayer = FindFirstObjectByType<L3_WhiteboxPlayer>();

            Transform playerTf = null;
            if (_playerAgent != null)
            {
                if (_playerAgent.IsHidden) return false;
                playerTf = _playerAgent.transform;
            }
            else if (_cachedPlayer != null)
            {
                if (_cachedPlayer.IsHidden) return false;
                playerTf = _cachedPlayer.transform;
            }
            if (playerTf == null) return false;

            Vector2 origin = transform.position;
            Vector2 target = playerTf.position;
            Vector2 toPlayer = target - origin;
            // L2 cameras use an empty occlusion mask. Keep detection and the outline
            // on the same sector even when a collider intersects it.
            return toPlayer.sqrMagnitude >= 0.0001f &&
                SecurityCamera.IsWithinSector(toPlayer, AngleToDir(_currentAngle), visionRange, coneHalfAngle);
        }

        private void UpdateVisuals(bool seesPlayer)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.color = IsBlinded ? blindedColor : (seesPlayer ? alertConeColor : Color.white);
            }

            if (coneOutline == null) return;
            if (IsBlinded)
            {
                coneOutline.positionCount = 0;
                return;
            }

            const int segments = 12;
            coneOutline.positionCount = segments + 2;
            Vector3 origin = transform.position;
            coneOutline.SetPosition(0, origin);

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = _currentAngle - coneHalfAngle + t * (coneHalfAngle * 2f);
                Vector2 dir = AngleToDir(a);
                coneOutline.SetPosition(i + 1, origin + (Vector3)(dir * visionRange));
            }

            Color c = Color.Lerp(normalConeColor, alertConeColor, SuspicionNormalized);
            coneOutline.startColor = c;
            coneOutline.endColor = c;
        }

        private static Vector2 AngleToDir(float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }

        #region IL3_Interactable (Sock Blinding)

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (IsBlinded)
                return $"Camera covered ({BlindRemainingSeconds:F0}s left)";

            return bridge.HasItem(L3_ItemId.Sock)
                ? $"[E] Cover camera with Sock ({bridge.GetConfig().sockBlindDurationSeconds:F0}s)"
                : $"{cameraLabel} (needs Sock)";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !IsBlinded;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || IsBlinded) return;

            if (!bridge.HasItem(L3_ItemId.Sock))
            {
                bridge.Notify($"You need a Sock to cover the {cameraLabel}!");
                return;
            }

            var cfg = bridge.GetConfig();
            if (!cfg.sockReusable)
            {
                bridge.ConsumeItem(L3_ItemId.Sock);
            }

            _blindUntilTime = Time.time + cfg.sockBlindDurationSeconds;
            _suspicionSeconds = 0f;
            _alertSentThisSpotting = false;
            bridge.Notify($"{cameraLabel} covered with a Sock for {cfg.sockBlindDurationSeconds:F0} seconds!");
        }

        #endregion
    }
}
