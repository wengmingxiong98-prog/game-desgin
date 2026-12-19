// SWE 305 House Arrest - Level 3
// Fixed sweeping security camera (L3 has x3).
// Features: oscillating vision cone with Obstacle raycast occlusion, suspicion buildup,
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
        [SerializeField] private string cameraLabel = "摄像头";
        [SerializeField] private float baseAngleDegrees = -90f;
        [SerializeField] private float sweepHalfAngle = 45f;
        [SerializeField] private float sweepSpeed = 1.0f;
        [SerializeField] private float visionRange = 5.5f;
        [SerializeField] private float coneHalfAngle = 22f;
        [SerializeField] private LayerMask obstacleMask;

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private LineRenderer coneOutline;
        [SerializeField] private Color normalConeColor = new Color(1f, 0.9f, 0.2f, 0.75f);
        [SerializeField] private Color alertConeColor = new Color(1f, 0.2f, 0.2f, 0.9f);
        [SerializeField] private Color blindedColor = new Color(0.5f, 0.5f, 0.55f, 0.5f);

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _cachedPlayer;
        private readonly RaycastHit2D[] _rayHits = new RaycastHit2D[8];
        private ContactFilter2D _wallFilter;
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

            if (obstacleMask.value == 0)
            {
                int obsLayer = LayerMask.NameToLayer(L3_Constants.ObstacleLayerName);
                obstacleMask = obsLayer >= 0 ? (1 << obsLayer) : Physics2D.DefaultRaycastLayers;
            }

            _wallFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = obstacleMask
            };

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
                        _bridge.TriggerCaught($"{cameraLabel}拍个正着");
                    }
                    else
                    {
                        _bridge.TriggerAlert($"{cameraLabel}发现主角，正在呼叫父母", transform.position);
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
            float dist = toPlayer.magnitude;
            if (dist > visionRange || dist < 0.01f) return false;

            Vector2 forward = AngleToDir(_currentAngle);
            float angle = Vector2.Angle(forward, toPlayer.normalized);
            if (angle > coneHalfAngle) return false;

            // Check solid wall occlusion (ignores triggers & self)
            int hitCount = Physics2D.Raycast(origin, toPlayer.normalized, _wallFilter, _rayHits, dist);
            for (int i = 0; i < hitCount; i++)
            {
                var col = _rayHits[i].collider;
                if (col == null || col.gameObject == gameObject || col.CompareTag(L3_Constants.PlayerTag)) continue;
                return false;
            }

            return true;
        }

        private float RaycastWallDistance(Vector2 origin, Vector2 dir, float maxDistance)
        {
            int hitCount = Physics2D.Raycast(origin, dir, _wallFilter, _rayHits, maxDistance);
            float nearest = maxDistance;
            for (int i = 0; i < hitCount; i++)
            {
                var col = _rayHits[i].collider;
                if (col == null || col.gameObject == gameObject || col.CompareTag(L3_Constants.PlayerTag)) continue;
                if (_rayHits[i].distance < nearest) nearest = _rayHits[i].distance;
            }
            return nearest;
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
                float rayDist = RaycastWallDistance(origin, dir, visionRange);
                coneOutline.SetPosition(i + 1, origin + (Vector3)(dir * rayDist));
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
                return $"{cameraLabel}已被袜子蒙住（剩余 {BlindRemainingSeconds:F0}s）";

            return bridge.HasItem(L3_ItemId.Sock)
                ? $"[E] 用【袜子】蒙住{cameraLabel}（{bridge.GetConfig().sockBlindDurationSeconds:F0} 秒）"
                : $"{cameraLabel}（需要【袜子】才能蒙住）";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !IsBlinded;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || IsBlinded) return;

            if (!bridge.HasItem(L3_ItemId.Sock))
            {
                bridge.Notify($"需要【袜子】才能蒙住{cameraLabel}！");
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
            bridge.Notify($"已用【袜子】蒙住{cameraLabel}，持续 {cfg.sockBlindDurationSeconds:F0} 秒！");
        }

        #endregion
    }
}
