// SWE 305 House Arrest - Level 3
// [L3 Whitebox Test Harness]
// Minimal 2D top-down player controller + E-key interactor so L3 can be playtested
// immediately before Core's PlayerController / PlayerInteractor merge into main.
// Disable or replace this component once Core arrives.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class L3_WhiteboxPlayer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private L3_KeypadOverlay keypadOverlay;
        [SerializeField] private Camera followCamera;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private float cameraFollowSmooth = 8f;

        private Rigidbody2D _rb;
        private Vector2 _moveInput;
        private bool _isSneaking;
        private bool _isHidden;
        private Vector3 _positionBeforeHide;
        private IL3_Interactable _currentTarget;
        private string _currentPrompt = "";

        public bool IsSneaking => _isSneaking;
        public bool IsHidden => _isHidden;
        public bool IsMakingNoise => !_isHidden && !_isSneaking && _moveInput.sqrMagnitude > 0.05f;
        public string CurrentPrompt => _currentPrompt;

        public void Configure(L3_CoreBridge bridge, L3_KeypadOverlay keypad, Camera cam)
        {
            coreBridge = bridge;
            keypadOverlay = keypad;
            followCamera = cam;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;

            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();
            if (followCamera == null) followCamera = Camera.main;
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (coreBridge == null) return;

            bool modalOpen = keypadOverlay != null && keypadOverlay.IsOpen;
            if (modalOpen || coreBridge.IsLevelCleared)
            {
                _moveInput = Vector2.zero;
                return;
            }

            if (_isHidden)
            {
                _moveInput = Vector2.zero;
                _currentPrompt = "[E / H] Leave hiding spot";
                if (L3_InputHelper.InteractPressedThisFrame() || L3_InputHelper.HidePressedThisFrame())
                {
                    ExitHide(coreBridge);
                }
                return;
            }

            _moveInput = L3_InputHelper.GetMoveVector();
            _isSneaking = L3_InputHelper.IsSneaking();

            UpdateNearestInteractable();

            if (L3_InputHelper.InteractPressedThisFrame() && _currentTarget != null && _currentTarget.CanInteract(coreBridge))
            {
                _currentTarget.Interact(gameObject, coreBridge);
            }
        }

        private void FixedUpdate()
        {
            if (_isHidden || coreBridge == null) return;

            var cfg = coreBridge.GetConfig();
            float speed = cfg.whiteboxPlayerMoveSpeed * (_isSneaking ? cfg.sneakSpeedMultiplier : 1f);
            Vector2 nextPos = _rb.position + _moveInput * (speed * Time.fixedDeltaTime);
            _rb.MovePosition(nextPos);
        }

        private void LateUpdate()
        {
            if (followCamera == null) return;
            Vector3 target = new Vector3(transform.position.x, transform.position.y, followCamera.transform.position.z);
            followCamera.transform.position = Vector3.Lerp(followCamera.transform.position, target, cameraFollowSmooth * Time.deltaTime);
        }

        private void UpdateNearestInteractable()
        {
            float radius = coreBridge.GetConfig().whiteboxInteractRadius;
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);

            IL3_Interactable best = null;
            float bestDistSq = float.MaxValue;

            foreach (var col in hits)
            {
                if (col.gameObject == gameObject) continue;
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
            if (bodyRenderer != null)
            {
                Color c = bodyRenderer.color;
                c.a = 0.35f;
                bodyRenderer.color = c;
            }
            bridge?.Notify($"Hiding ({spotName}). Cameras and parents cannot see you.");
        }

        private void ExitHide(L3_CoreBridge bridge)
        {
            _isHidden = false;
            transform.position = _positionBeforeHide;
            if (bodyRenderer != null)
            {
                Color c = bodyRenderer.color;
                c.a = 1f;
                bodyRenderer.color = c;
            }
            bridge?.Notify("You left the hiding spot.");
        }
    }
}
