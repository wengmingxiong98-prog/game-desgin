// SWE 305 House Arrest - Level 3
// Manages stacked 2-floor visibility, collisions, and floor-local scripts when L3 runs
// on top of the L2_House.unity decorated two-floor map (GF = upstairs, 1F = downstairs, ZStairs = shared).

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseArrest.L3
{
    public enum L3_FloorId
    {
        Shared = 0,
        Upstairs = 1,
        Downstairs = 2
    }

    public class L3_FloorController : MonoBehaviour
    {
        [Header("Floor Roots")]
        [SerializeField] private L3_FloorId startFloor = L3_FloorId.Upstairs;
        [SerializeField] private List<GameObject> upstairsRoots = new();
        [SerializeField] private List<GameObject> downstairsRoots = new();

        public static L3_FloorController Instance { get; private set; }
        public static L3_FloorId CurrentFloor { get; private set; } = L3_FloorId.Upstairs;
        public static event Action<L3_FloorId> OnFloorChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            CurrentFloor = L3_FloorId.Upstairs;
            OnFloorChanged = null;
        }

        public static void ForceRefresh()
        {
            if (Instance == null) return;
            Instance.CollectMembers();
            Instance.ApplyFloorState();
        }

        private readonly List<(L3_FloorId floor, Renderer renderer)> _renderers = new();
        private readonly List<(L3_FloorId floor, Collider2D collider)> _colliders = new();
        private readonly List<(L3_FloorId floor, Behaviour behaviour)> _behaviours = new();
        private readonly HashSet<Collider2D> _disabledColliders = new();
        private readonly HashSet<Behaviour> _disabledBehaviours = new();
        private float _nextRefreshTime;

        public void ConfigureRoots(GameObject[] upstairs, GameObject[] downstairs, L3_FloorId initialFloor = L3_FloorId.Upstairs)
        {
            upstairsRoots.Clear();
            downstairsRoots.Clear();
            if (upstairs != null)
            {
                foreach (var go in upstairs)
                    if (go != null && !upstairsRoots.Contains(go)) upstairsRoots.Add(go);
            }
            if (downstairs != null)
            {
                foreach (var go in downstairs)
                    if (go != null && !downstairsRoots.Contains(go)) downstairsRoots.Add(go);
            }
            startFloor = initialFloor;
        }

        private void Awake()
        {
            Instance = this;
            CurrentFloor = startFloor;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            CollectMembers();
            ApplyFloorState();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < _nextRefreshTime) return;
            _nextRefreshTime = Time.unscaledTime + 0.5f;
            CollectMembers();
            ApplyFloorState();
        }

        public static void SetFloor(L3_FloorId floor)
        {
            if (floor == L3_FloorId.Shared) return;
            if (Instance == null)
            {
                CurrentFloor = floor;
                return;
            }
            if (CurrentFloor == floor) return;

            CurrentFloor = floor;
            Instance.CollectMembers();
            Instance.ApplyFloorState();
            OnFloorChanged?.Invoke(floor);
        }

        public static bool IsActiveFloor(L3_FloorId floor)
        {
            return floor == L3_FloorId.Shared || Instance == null || CurrentFloor == floor;
        }

        private void CollectMembers()
        {
            _renderers.Clear();
            _colliders.Clear();
            _behaviours.Clear();

            CollectForRoots(upstairsRoots, L3_FloorId.Upstairs);
            CollectForRoots(downstairsRoots, L3_FloorId.Downstairs);
        }

        private void CollectForRoots(List<GameObject> roots, L3_FloorId floor)
        {
            for (int r = 0; r < roots.Count; r++)
            {
                GameObject root = roots[r];
                if (root == null) continue;

                foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (rend != null) _renderers.Add((floor, rend));
                }

                foreach (var col in root.GetComponentsInChildren<Collider2D>(true))
                {
                    if (col != null) _colliders.Add((floor, col));
                }

                foreach (var beh in root.GetComponentsInChildren<Behaviour>(true))
                {
                    if (beh == null || !ShouldToggleBehaviour(beh)) continue;
                    _behaviours.Add((floor, beh));
                }
            }
        }

        private static bool ShouldToggleBehaviour(Behaviour b)
        {
            if (b is L3_FloorController || b is L3_FloorTrigger) return false;
            if (b is Animator) return false;
            if (b is MonoBehaviour)
            {
                // Keep WallCollisionRefresh untouched so tilemaps don't rebuild needlessly
                if (b.GetType().Name == "WallCollisionRefresh") return false;
                return true;
            }
            return b is AudioSource;
        }

        private void ApplyFloorState()
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                var (floor, rend) = _renderers[i];
                if (rend != null) rend.forceRenderingOff = (floor != CurrentFloor);
            }

            for (int i = 0; i < _colliders.Count; i++)
            {
                var (floor, col) = _colliders[i];
                if (col == null) continue;
                if (floor != CurrentFloor)
                {
                    if (col.enabled)
                    {
                        col.enabled = false;
                        _disabledColliders.Add(col);
                    }
                }
                else if (_disabledColliders.Remove(col))
                {
                    col.enabled = true;
                }
            }

            for (int i = 0; i < _behaviours.Count; i++)
            {
                var (floor, beh) = _behaviours[i];
                if (beh == null) continue;
                if (floor != CurrentFloor)
                {
                    if (beh.enabled)
                    {
                        beh.enabled = false;
                        _disabledBehaviours.Add(beh);
                    }
                }
                else if (_disabledBehaviours.Remove(beh))
                {
                    beh.enabled = true;
                }
            }
        }
    }
}
