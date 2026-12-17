// SWE 305 House Arrest - Level 3
// Adapter attached to scene instances of the team's real character prefabs
// (Player_Alex / Player_Leo / Player_Mia / Player_Nina) in L3_Countermeasures.unity.
// Does NOT modify AlexMovement.cs or any shared character prefabs.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D.Animation;

namespace HouseArrest.L3
{
    public class L3_PlayerAgent : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private L3_KeypadOverlay keypadOverlay;
        [SerializeField] private float interactRadiusOverride = 2.6f;

        [Header("Character Visuals (Runtime SpriteLibrary Swap)")]
        [SerializeField] private SpriteLibraryAsset alexLibrary;
        [SerializeField] private SpriteLibraryAsset leoLibrary;
        [SerializeField] private SpriteLibraryAsset miaLibrary;
        [SerializeField] private SpriteLibraryAsset ninaLibrary;
        [SerializeField] private int visualSortingOrder = 1500;

        private AlexMovement _alexMovement;
        private Animator _animator;
        private SpriteLibrary _spriteLibrary;
        private SpriteRenderer[] _renderers;

        private bool _isHidden;
        private bool _isSneaking;
        private bool _isMoving;
        private bool _lockedMovementByL3;
        private bool _botDriving;
        private Vector3 _positionBeforeHide;
        private Vector2 _lastFramePosition;
        private IL3_Interactable _currentTarget;
        private string _currentPrompt = "";
        private SpriteRenderer _bodyVisualRenderer;

        public bool IsHidden => _isHidden || (_alexMovement != null && (_alexMovement.IsHiding || _alexMovement.IsHidden));
        public bool IsSneaking => _isSneaking;
        public bool IsMakingNoise => !IsHidden && !_isSneaking && _isMoving;
        public string CurrentPrompt => _currentPrompt;

        public void Configure(
            L3_CoreBridge bridge,
            L3_KeypadOverlay keypad,
            SpriteLibraryAsset alex,
            SpriteLibraryAsset leo,
            SpriteLibraryAsset mia,
            SpriteLibraryAsset nina,
            float interactRadius = 2.6f)
        {
            coreBridge = bridge;
            keypadOverlay = keypad;
            alexLibrary = alex;
            leoLibrary = leo;
            miaLibrary = mia;
            ninaLibrary = nina;
            interactRadiusOverride = interactRadius;
        }

        private void Awake()
        {
            // Ensure Player tag on this scene instance without modifying the shared prefab
            if (!CompareTag(L3_Constants.PlayerTag))
            {
                gameObject.tag = L3_Constants.PlayerTag;
            }

            _alexMovement = GetComponent<AlexMovement>();
            _animator = GetComponent<Animator>();
            _spriteLibrary = GetComponent<SpriteLibrary>();
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var sr in _renderers)
            {
                if (sr != null && !sr.gameObject.name.ToLowerInvariant().Contains("shadow"))
                {
                    _bodyVisualRenderer = sr;
                    break;
                }
            }

            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();

            // Use a compact top-down foot collider at runtime so the player fits smoothly
            // through 2-tile horizontal doorways without modifying the shared Player_Alex prefab.
            var capsule = GetComponent<CapsuleCollider2D>();
            if (capsule != null && capsule.size.y > 8f)
            {
                capsule.size = new Vector2(3.6f, 5.0f);
                capsule.offset = new Vector2(0f, -3.8f);
            }

            ApplySortingOrder();
            _lastFramePosition = transform.position;
        }

        private void Start()
        {
            if (coreBridge != null)
            {
                ApplyCharacterVisual(coreBridge.ActiveCharacter);
            }
        }

        private void OnEnable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnCharacterChanged += ApplyCharacterVisual;
                ApplyCharacterVisual(coreBridge.ActiveCharacter);
            }
        }

        private void OnDisable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnCharacterChanged -= ApplyCharacterVisual;
            }
        }

        private void Update()
        {
            if (coreBridge == null) return;

            bool l3ModalOpen = (keypadOverlay != null && keypadOverlay.IsOpen) || IsAnyPanelOpen();
            bool lockForL3 = l3ModalOpen || _isHidden || coreBridge.IsLevelCleared;

            // Only toggle AlexMovement.SetMovementLocked when our own L3 state changes,
            // so we never overwrite SearchContainerUI's movement lock!
            SyncL3MovementLock(lockForL3);
            SearchUIState.InteractionBlocked = lockForL3;

            // Yield input completely while the shared SearchContainerUI, CraftingUI, or Wardrobe hiding is active
            if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || (_alexMovement != null && _alexMovement.IsHiding))
            {
                _isMoving = false;
                _isSneaking = false;
                _currentPrompt = "";
                return;
            }

            if (l3ModalOpen || coreBridge.IsLevelCleared)
            {
                _isMoving = false;
                _isSneaking = false;
                return;
            }

            if (_isHidden)
            {
                _isMoving = false;
                _isSneaking = false;
                _currentPrompt = "[E / H] 离开躲藏点";
                if (L3_InputHelper.InteractPressedThisFrame() || L3_InputHelper.HidePressedThisFrame())
                {
                    ExitHide(coreBridge);
                }
                return;
            }

            if (_botDriving)
            {
                _lastFramePosition = transform.position;
                return;
            }

            // Compute actual physical movement from position delta so ignored Arrow keys never create phantom noise
            Vector2 curPos = transform.position;
            bool physicallyMoved = (curPos - _lastFramePosition).sqrMagnitude > 0.00001f;
            _lastFramePosition = curPos;

            _isMoving = physicallyMoved;
            _isSneaking = _isMoving && L3_InputHelper.IsSneaking();

            UpdateNearestInteractable();

            if (L3_InputHelper.InteractPressedThisFrame() && _currentTarget != null && _currentTarget.CanInteract(coreBridge))
            {
                if (_alexMovement != null) _alexMovement.PlayInteract();
                else if (_animator != null) _animator.SetTrigger("Interact");
                _currentTarget.Interact(gameObject, coreBridge);
            }
        }

        private void SyncL3MovementLock(bool shouldLock)
        {
            if (_alexMovement == null || _lockedMovementByL3 == shouldLock) return;
            _lockedMovementByL3 = shouldLock;
            // Do not unlock movement if the shared SearchContainerUI or CraftingUI currently holds the lock
            if (shouldLock || (!SearchContainerUI.IsOpen && !CraftingUI.IsOpen))
            {
                _alexMovement.SetMovementLocked(shouldLock);
            }
        }

        private void ApplySortingOrder()
        {
            // Disable GroundYSort on this L3 scene instance: Base.unity floors sit at sortingOrder 0..11,
            // so GroundYSort's formula (-y * 100) pushes the player behind the floor whenever y > 0!
            foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "GroundYSort")
                {
                    mb.enabled = false;
                }
            }

            foreach (var sg in GetComponentsInChildren<SortingGroup>(true))
            {
                if (sg != null)
                {
                    sg.sortingLayerName = "Default";
                    sg.sortingOrder = visualSortingOrder;
                }
            }

            if (_renderers == null) return;
            foreach (var sr in _renderers)
            {
                if (sr == null) continue;
                bool isShadow = sr.gameObject.name.ToLowerInvariant().Contains("shadow");
                sr.sortingLayerName = "Default";
                sr.sortingOrder = isShadow ? visualSortingOrder - 1 : visualSortingOrder;
            }
        }

        private void ApplyCharacterVisual(L3_CharacterId character)
        {
            if (_spriteLibrary == null) return;
            SpriteLibraryAsset target = character switch
            {
                L3_CharacterId.Alex => alexLibrary,
                L3_CharacterId.Leo => leoLibrary,
                L3_CharacterId.Mia => miaLibrary,
                L3_CharacterId.Nina => ninaLibrary,
                _ => alexLibrary
            };

            if (target != null)
            {
                _spriteLibrary.spriteLibraryAsset = target;
            }
        }

        private bool IsAnyPanelOpen()
        {
            var safeBoxes = FindObjectsByType<L3_SafeBoxInteractable>(FindObjectsSortMode.None);
            for (int i = 0; i < safeBoxes.Length; i++)
            {
                if (safeBoxes[i] != null && safeBoxes[i].IsPanelOpen) return true;
            }
            var desks = FindObjectsByType<L3_CraftingDesk>(FindObjectsSortMode.None);
            for (int i = 0; i < desks.Length; i++)
            {
                if (desks[i] != null && desks[i].IsPanelOpen) return true;
            }
            return Time.timeScale == 0f;
        }

        private void UpdateNearestInteractable()
        {
            float radius = interactRadiusOverride > 0f
                ? interactRadiusOverride
                : coreBridge.GetConfig().whiteboxInteractRadius;

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);

            IL3_Interactable best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null || col.transform.IsChildOf(transform) || col.gameObject == gameObject) continue;

                var interactable = col.GetComponent<IL3_Interactable>();
                if (interactable == null || !interactable.CanInteract(coreBridge)) continue;

                float distSq = ((Vector2)col.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = interactable;
                }
            }

            _currentTarget = best;
            _currentPrompt = best != null ? best.GetPromptText(coreBridge) : "";
        }

        public void ToggleHide(Vector3 spotPosition, string spotName, L3_CoreBridge bridge)
        {
            if (_isHidden)
            {
                ExitHide(bridge);
                return;
            }

            _positionBeforeHide = transform.position;
            transform.position = spotPosition;
            _isHidden = true;
            SetVisualAlpha(0.35f);
            bridge?.Notify($"已躲进 {spotName}（监控和父母暂时看不到你）。");
        }

        /// <summary>
        /// Allows L3_AutoPlaytest to drive real Animator Walk/Sneak states and sprite facing
        /// while keeping manual keyboard movement locked.
        /// </summary>
        public void SetBotDriveState(bool botActive, bool moving, bool sneaking, float moveDirX)
        {
            _botDriving = botActive;
            _isMoving = botActive && moving;
            _isSneaking = botActive && moving && sneaking;

            if (_animator != null)
            {
                if (!_isHidden && (_alexMovement == null || !_alexMovement.IsHiding))
                {
                    _animator.enabled = true;
                }
                _animator.SetBool("IsMoving", _isMoving);
                _animator.SetBool("IsSneaking", _isSneaking);
            }

            if (botActive && _bodyVisualRenderer != null && Mathf.Abs(moveDirX) > 0.05f)
            {
                _bodyVisualRenderer.flipX = moveDirX > 0f;
            }
        }

        public void TriggerInteractAnimation()
        {
            if (_alexMovement != null) _alexMovement.PlayInteract();
            else if (_animator != null) _animator.SetTrigger("Interact");
        }

        public void ForceExitHide()
        {
            if (_isHidden)
            {
                _isHidden = false;
                transform.position = _positionBeforeHide;
                SetVisualAlpha(1f);
            }
            if (_alexMovement != null && _alexMovement.IsHiding)
            {
                _alexMovement.EndHiding();
            }
        }

        private void ExitHide(L3_CoreBridge bridge)
        {
            _isHidden = false;
            transform.position = _positionBeforeHide;
            SetVisualAlpha(1f);
            bridge?.Notify("已离开躲藏点。");
        }

        private void SetVisualAlpha(float alpha)
        {
            if (_renderers == null) return;
            foreach (var sr in _renderers)
            {
                if (sr == null) continue;
                bool isShadow = sr.gameObject.name.ToLowerInvariant().Contains("shadow");
                Color c = sr.color;
                c.a = isShadow ? Mathf.Min(0.25f, alpha) : alpha;
                sr.color = c;
            }
        }
    }
}
