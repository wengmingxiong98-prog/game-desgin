// SWE 305 House Arrest - Level 3
// Attached to ZStairs/Trigger_* colliders from L2_House.unity to switch between Upstairs (GF) and Downstairs (1F)
// seamlessly as the player walks up and down the physical Z-shaped staircase.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_FloorTrigger : MonoBehaviour
    {
        [SerializeField] private L3_FloorId targetFloor = L3_FloorId.Upstairs;
        [SerializeField] private bool isDoorTrigger;

        private Collider2D _area;
        private Transform _playerTransform;
        private Collider2D _playerCollider;
        private static float _lastOnStairsTime = -10f;
        private const float StairMemorySeconds = 0.7f;
        internal bool IsUpstairsEntrance => targetFloor == L3_FloorId.Upstairs && isDoorTrigger;
        internal bool IsDownstairsEntrance => targetFloor == L3_FloorId.Downstairs && isDoorTrigger;
        internal Vector2 Center => _area != null ? (Vector2)_area.bounds.center : (Vector2)transform.position;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _lastOnStairsTime = -10f;
        }

        public void Configure(L3_FloorId floor, bool doorTrigger)
        {
            targetFloor = floor;
            isDoorTrigger = doorTrigger;
        }

        private void Awake()
        {
            _area = GetComponent<Collider2D>();
            if (_area != null) _area.isTrigger = true;
            if (!isDoorTrigger && gameObject.name.EndsWith("_door"))
            {
                isDoorTrigger = true;
            }
        }

        private void Update()
        {
            if (_area == null || !_area.enabled || L3_FloorController.Instance == null) return;

            if (_playerTransform == null)
            {
                var agent = FindFirstObjectByType<L3_PlayerAgent>();
                if (agent != null)
                {
                    _playerTransform = agent.transform;
                    _playerCollider = agent.GetComponent<Collider2D>();
                }
                else
                {
                    var wp = FindFirstObjectByType<L3_WhiteboxPlayer>();
                    if (wp != null)
                    {
                        _playerTransform = wp.transform;
                        _playerCollider = wp.GetComponent<Collider2D>();
                    }
                }
            }

            if (_playerTransform == null) return;

            Vector2 samplePoint = _playerCollider != null
                ? (Vector2)_playerCollider.bounds.center
                : (Vector2)_playerTransform.position;

            if (_area.OverlapPoint(samplePoint))
            {
                ActivateTrigger();
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (_area == null || other == null) return;
            if (!other.CompareTag(L3_Constants.PlayerTag) && other.GetComponentInParent<L3_PlayerAgent>() == null)
                return;

            if (_area.OverlapPoint(other.bounds.center))
            {
                ActivateTrigger();
            }
        }

        private void ActivateTrigger()
        {
            if (!isDoorTrigger)
            {
                _lastOnStairsTime = Time.time;
                L3_FloorController.SetFloor(targetFloor);
                return;
            }

            if (L3_FloorController.CurrentFloor == targetFloor || Time.time - _lastOnStairsTime <= StairMemorySeconds)
            {
                _lastOnStairsTime = Time.time;
                L3_FloorController.SetFloor(targetFloor);
            }
        }
    }
}
