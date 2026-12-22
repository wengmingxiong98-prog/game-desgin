// SWE 305 House Arrest - Level 3
// Adapter attached to scene instances of the team's real character prefabs
// (Player_Alex / Player_Leo / Player_Mia / Player_Nina) in L3_Countermeasures.unity.
// Does NOT modify PlayerMovement.cs or any shared character prefabs.

using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D.Animation;
using HouseArrest.HUDUI;

namespace HouseArrest.L3
{
    public class L3_PlayerAgent : MonoBehaviour, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Position(this);
            d.Field(nameof(_positionBeforeHide), ref _positionBeforeHide);
            bool hidden = _isHidden;
            d.Field("hidden", ref hidden);
            if (d.reading && hidden)
            {
                Vector3 spot = transform.position;
                WarpTo(_positionBeforeHide);
                ToggleHide(spot, "", coreBridge);
            }
        }

        [Header("References")]
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private L3_KeypadOverlay keypadOverlay;
        [SerializeField] private float interactRadiusOverride = 2.2f;

        [Header("Character Visuals (Runtime SpriteLibrary & Scale Swap)")]
        [SerializeField] private SpriteLibraryAsset alexLibrary;
        [SerializeField] private SpriteLibraryAsset leoLibrary;
        [SerializeField] private SpriteLibraryAsset miaLibrary;
        [SerializeField] private SpriteLibraryAsset ninaLibrary;
        [SerializeField] private GameObject[] characterPrefabs;
        [SerializeField] private int visualSortingOrder = 1500;
        [SerializeField] private float doorAssistSpeed = 4.5f;
        [SerializeField] private AudioClip footstepClip;

        private AudioSource _sfxSource;
        private float _nextStepSoundTime;

        private PlayerMovement _alexMovement;
        private Animator _animator;
        private SpriteLibrary _spriteLibrary;
        private SpriteRenderer[] _renderers;
        private Rigidbody2D _body;
        private Collider2D _solidCollider;
        private Vector2 _interactionOffset;
        private DoorController[] _sceneDoors;
        private L3_SafeBoxInteractable[] _safeBoxes;
        private L3_CraftingDesk[] _craftingDesks;
        private L3_HidingSpot[] _hidingSpots;
        private HUDPauseMenu _pauseMenu;
        private Vector3 _defaultVisualScale = Vector3.one;
        private Vector3 _defaultVisualPosition = Vector3.zero;
        private Sprite _defaultVisualSprite;
        private bool _capturedDefaultVisual;

        private bool _isHidden;
        private bool _isSneaking;
        private bool _isMoving;
        private bool _lockedMovementByL3;
        private bool _botDriving;
        private Vector3 _positionBeforeHide;
        private bool _simulateAfterHide;
        private Vector2 _lastFramePosition;
        private IL3_Interactable _currentTarget;
        private SearchContainer[] _searchContainers;
        private SearchContainer _currentSearchTarget;
        private L3_HidingSpot _currentHidingSpot;
        private CollectibleInteractable[] _collectibles;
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
            float interactRadius = 2.6f,
            GameObject[] prefabs = null)
        {
            coreBridge = bridge;
            keypadOverlay = keypad;
            alexLibrary = alex;
            leoLibrary = leo;
            miaLibrary = mia;
            ninaLibrary = nina;
            interactRadiusOverride = interactRadius;
            characterPrefabs = prefabs;
        }

        public void ConfigureAudio(AudioClip stepAudio)
        {
            footstepClip = stepAudio;
        }

        private void Awake()
        {
            // Ensure Player tag on this scene instance without modifying the shared prefab
            if (!CompareTag(L3_Constants.PlayerTag))
            {
                gameObject.tag = L3_Constants.PlayerTag;
            }

            _alexMovement = GetComponent<PlayerMovement>();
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

            var visualTf = transform.Find("visual");
            if (visualTf != null)
            {
                _defaultVisualScale = visualTf.localScale;
                _defaultVisualPosition = visualTf.localPosition;
                var vsr = visualTf.GetComponent<SpriteRenderer>();
                if (vsr != null) _defaultVisualSprite = vsr.sprite;
                _capturedDefaultVisual = true;
            }

            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (keypadOverlay == null) keypadOverlay = FindFirstObjectByType<L3_KeypadOverlay>();

            // Configure continuous Rigidbody2D movement + a full-height player capsule
            EnsurePhysicsBodyAndCollider();
            if (_solidCollider != null)
                _interactionOffset = _solidCollider.bounds.center - transform.position;
            _sceneDoors = FindObjectsByType<DoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            ApplySortingOrder();
            _lastFramePosition = transform.position;
        }

        private void EnsurePhysicsBodyAndCollider()
        {
            _body = GetComponent<Rigidbody2D>();
            if (_body == null) _body = gameObject.AddComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Dynamic;
            _body.gravityScale = 0f;
            _body.constraints |= RigidbodyConstraints2D.FreezeRotation;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;

            var capsule = GetComponent<CapsuleCollider2D>();
            if (capsule != null)
            {
                capsule.isTrigger = false;
                capsule.direction = CapsuleDirection2D.Vertical;
                FitStandingCapsule(capsule, L3_CharacterId.Alex);
                _solidCollider = capsule;
            }
            else
            {
                foreach (var c in GetComponents<Collider2D>())
                {
                    if (c != null && !c.isTrigger) { _solidCollider = c; break; }
                }
            }

            if (_alexMovement != null)
            {
                _alexMovement.RefreshBody();
                _alexMovement.UsePhysicsMovement = true;
            }
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            if (footstepClip == null)
            {
                var p = FindFirstObjectByType<L3_PickpocketWindowScheduler>();
                if (p != null) footstepClip = p.FootstepClip;
            }
        }

        // Door art can be offset from the actual tile opening. Steer between the jambs.
        private readonly RaycastHit2D[] jambHits = new RaycastHit2D[16];

        private float WallDistance(Vector2 center, Vector2 direction)
        {
            int count = Physics2D.Raycast(center, direction, ContactFilter2D.noFilter, jambHits, 3f);
            for (int i = 0; i < count; i++)
            {
                var hit = jambHits[i];
                if (!hit.collider.isTrigger && hit.distance > 0f &&
                    (hit.collider is CompositeCollider2D || hit.collider is UnityEngine.Tilemaps.TilemapCollider2D))
                    return hit.distance;
            }
            return 0f;
        }

        private float OpeningCenterY(Vector2 center)
        {
            float up = WallDistance(center, Vector2.up);
            float down = WallDistance(center, Vector2.down);
            if (up <= 0f || down <= 0f || up + down < _solidCollider.bounds.size.y) return center.y;
            return center.y + (up - down) * .5f;
        }

        private void FixedUpdate()
        {
            if (_botDriving || _body == null || _solidCollider == null || _alexMovement == null) return;
            if (!_alexMovement.enabled || _alexMovement.MovementLocked || _alexMovement.IsHiding || _isHidden) return;
            if (coreBridge != null && coreBridge.IsLevelCleared) return;

            Vector2 velocity = _body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.05f || _sceneDoors == null) return;

            Vector2 moveInput = L3_InputHelper.GetMoveVector();
            bool horizOnly = Mathf.Abs(moveInput.x) > 0.2f && Mathf.Abs(moveInput.y) < 0.1f;
            bool vertOnly = Mathf.Abs(moveInput.y) > 0.2f && Mathf.Abs(moveInput.x) < 0.1f;
            if (!horizOnly && !vertOnly) return;

            Vector2 centre = _solidCollider.bounds.center;
            for (int i = 0; i < _sceneDoors.Length; i++)
            {
                var door = _sceneDoors[i];
                if (door == null || !door.isOpen || !door.gameObject.activeInHierarchy) continue;
                if (!(door.solidCollider is BoxCollider2D box)) continue;
                // Only assist doors on the active floor (L3_FloorController disables other-floor door trigger colliders)
                var adapter = door.GetComponent<L3_DoorAdapter>();
                if (adapter != null && !adapter.enabled) continue;

                Vector2 doorCentre = box.transform.TransformPoint(box.offset);
                Vector3 size = box.transform.TransformVector(box.size);
                bool verticalDoor = Mathf.Abs(size.y) > Mathf.Abs(size.x);
                float cap = Mathf.Min(doorAssistSpeed, speed * 0.35f);

                if (verticalDoor && horizOnly && Mathf.Abs(centre.x - doorCentre.x) < 1.5f && Mathf.Abs(centre.y - doorCentre.y) < 1.15f)
                {
                    float correction = Mathf.Clamp((OpeningCenterY(doorCentre) - centre.y) / Time.fixedDeltaTime, -cap, cap);
                    _body.linearVelocity = new Vector2(velocity.x, correction).normalized * speed;
                    break;
                }
                if (!verticalDoor && vertOnly && Mathf.Abs(centre.y - doorCentre.y) < 1.5f && Mathf.Abs(centre.x - doorCentre.x) < Mathf.Abs(size.x) * 0.5f + 0.6f)
                {
                    float correction = Mathf.Clamp((doorCentre.x - centre.x) / Time.fixedDeltaTime, -cap, cap);
                    _body.linearVelocity = new Vector2(correction, velocity.y).normalized * speed;
                    break;
                }
            }
        }

        private void Start()
        {
            _safeBoxes = FindObjectsByType<L3_SafeBoxInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _craftingDesks = FindObjectsByType<L3_CraftingDesk>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _hidingSpots = FindObjectsByType<L3_HidingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _searchContainers = FindObjectsByType<SearchContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _collectibles = FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            SearchUIState.LevelModalOpen = IsAnyPanelOpen;
            if (coreBridge != null)
            {
                ApplyCharacterVisual(coreBridge.ActiveCharacter);
            }
        }

        private void OnEnable()
        {
            SearchUIState.LevelPromptKey = GetWorldPromptKey;
            SearchUIState.InteractionScope = UsesSharedInteractionInput;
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
            if (SearchUIState.LevelModalOpen == IsAnyPanelOpen) SearchUIState.LevelModalOpen = null;
            if (SearchUIState.LevelPromptKey == GetWorldPromptKey) SearchUIState.LevelPromptKey = null;
            if (SearchUIState.InteractionScope == UsesSharedInteractionInput) SearchUIState.InteractionScope = null;
        }

        private void Update()
        {
            if (coreBridge == null) return;
            _currentTarget = null;
            _currentSearchTarget = null;
            _currentHidingSpot = null;

            bool sharedUiOpen = SearchContainerUI.IsOpen || CraftingUI.IsOpen;
            // Panels that were adapted onto the shared SearchContainerUI (e.g. Safe Box) are controlled
            // by SearchContainerUI itself; marking InteractionBlocked here would make it close immediately.
            bool l3ModalOpen = IsAnyPanelOpen() && !sharedUiOpen;
            bool inputPaused = Time.timeScale == 0f || coreBridge.RemainingChances <= 0;
            bool parentCapture = coreBridge.CapturingParent != null;
            bool lockForL3 = l3ModalOpen || inputPaused || _isHidden || parentCapture || coreBridge.IsLevelCleared;

            // Only toggle PlayerMovement.SetMovementLocked when our own L3 state changes,
            // so we never overwrite SearchContainerUI's movement lock!
            SyncL3MovementLock(lockForL3);
            if (_pauseMenu == null && LevelHUDBridge.Instance?.Hud != null)
                _pauseMenu = LevelHUDBridge.Instance.Hud.GetComponent<HUDPauseMenu>();
            // The shared pause menu owns its input gate until Resume restores it.
            if (_pauseMenu == null || !_pauseMenu.IsOpen)
                SearchUIState.InteractionBlocked = lockForL3;

            var wardrobe = FindOccupiedWardrobe();
            if (wardrobe != null)
            {
                _isMoving = false;
                _isSneaking = false;
                bool canLeave = !wardrobe.IsBusy && !lockForL3 && !SearchUIState.HasOpenModal;
                _currentPrompt = canLeave ? "[F] Leave wardrobe" : "";
                if (canLeave && L3_InputHelper.HidePressedThisFrame() && wardrobe.TryInteract(_alexMovement))
                    SearchUIState.MarkInteractionUsed();
                return;
            }

            // Yield input completely while the shared SearchContainerUI, CraftingUI, or Wardrobe hiding is active
            if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || (_alexMovement != null && _alexMovement.IsHiding))
            {
                _isMoving = false;
                _isSneaking = false;
                _currentPrompt = "";
                return;
            }

            if (l3ModalOpen || inputPaused || parentCapture || coreBridge.IsLevelCleared)
            {
                _isMoving = false;
                _isSneaking = false;
                _currentPrompt = "";
                return;
            }

            if (_isHidden)
            {
                _isMoving = false;
                _isSneaking = false;
                _currentPrompt = "[F] Leave hiding spot";
                if (L3_InputHelper.HidePressedThisFrame())
                {
                    SearchUIState.MarkInteractionUsed();
                    _alexMovement?.PlayInteract();
                    ExitHide(coreBridge);
                }
                return;
            }

            if (_botDriving)
            {
                _lastFramePosition = transform.position;
                UpdatePlayerFootstepAudio();
                return;
            }

            // Compute actual physical movement from position delta so ignored Arrow keys never create phantom noise
            Vector2 curPos = transform.position;
            bool physicallyMoved = (curPos - _lastFramePosition).sqrMagnitude > 0.00001f;
            _lastFramePosition = curPos;

            _isMoving = physicallyMoved;
            _isSneaking = L3_InputHelper.IsSneaking();
            UpdatePlayerFootstepAudio();

            UpdateNearestInteractable();

            // E = interact / search; F = hide in / leave nearby hiding spots (settings keycaps).
            if (L3_InputHelper.HidePressedThisFrame() && !SearchUIState.IsInteractionUsedThisFrame)
            {
                var spot = _currentHidingSpot;
                if (spot != null)
                {
                    SearchUIState.MarkInteractionUsed();
                    if (spot.AnimatedWardrobe == null) _alexMovement?.PlayInteract();
                    spot.Interact(gameObject, coreBridge);
                    return;
                }
            }

            if (L3_InputHelper.InteractPressedThisFrame() && !SearchUIState.IsInteractionUsedThisFrame)
            {
                if (_currentTarget is MonoBehaviour target)
                    TryInteractWith(target);
                else if (_currentSearchTarget != null && SearchContainerUI.Instance != null &&
                         TryGetComponent<PlayerBackpack>(out var inventory))
                {
                    SearchUIState.MarkInteractionUsed();
                    TriggerInteractAnimation();
                    SearchContainerUI.Instance.Open(_alexMovement, inventory, _currentSearchTarget);
                }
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
            bool useRoomSlotSorting = FindFirstObjectByType<RoomSlotSortingManager>() != null
                && SortingLayer.NameToID("Characters") != 0;

            foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "GroundYSort")
                {
                    // When RoomSlotSortingManager is active (from latest L2_House), keep GroundYSort enabled on Characters layer as fallback!
                    mb.enabled = useRoomSlotSorting;
                }
            }

            string targetLayer = useRoomSlotSorting ? "Characters" : "Default";
            foreach (var sg in GetComponentsInChildren<SortingGroup>(true))
            {
                if (sg != null)
                {
                    sg.sortingLayerName = targetLayer;
                    if (!useRoomSlotSorting) sg.sortingOrder = visualSortingOrder;
                }
            }

            if (_renderers == null || useRoomSlotSorting) return;
            foreach (var sr in _renderers)
            {
                if (sr == null) continue;
                bool isShadow = sr.gameObject.name.ToLowerInvariant().Contains("shadow");
                sr.sortingLayerName = "Default";
                sr.sortingOrder = isShadow ? visualSortingOrder - 1 : visualSortingOrder;
            }
        }

        // Opaque standing rows in the 362px frames (top inclusive, bottom exclusive).
        // Ignore transparent padding and keep the capsule stable across walk frames.
        private void FitStandingCapsule(CapsuleCollider2D capsule, L3_CharacterId character)
        {
            (int top, int bottom) = character switch
            {
                L3_CharacterId.Leo => (8, 355),
                L3_CharacterId.Mia => (8, 350),
                L3_CharacterId.Nina => (8, 353),
                _ => (6, 351)
            };
            Transform visual = transform.Find("visual");
            float units = character == L3_CharacterId.Alex ? 25f : 100f;
            float pixel = visual != null ? Mathf.Abs(visual.localScale.y) / units : 1f / 25f;
            float center = (visual != null ? visual.localPosition.y : 0f) + (181f - (top + bottom) * .5f) * pixel;
            float sx = Mathf.Max(.0001f, Mathf.Abs(transform.lossyScale.x));
            capsule.size = new Vector2(.78f / sx, (bottom - top) * pixel);
            capsule.offset = new Vector2(-.007f / sx, center);
            _interactionOffset = transform.TransformVector(capsule.offset);
        }

        private void ApplyCharacterVisual(L3_CharacterId character)
        {
            if (_alexMovement != null)
                _alexMovement.ApplyCharacterSpeed(character == L3_CharacterId.Mia);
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

            // Match L2CharacterSkin pixel-density alignment across Alex / Leo / Mia / Nina prefabs
            var visual = transform.Find("visual");
            if (visual == null) return;

            if (character == L3_CharacterId.Alex)
            {
                if (_capturedDefaultVisual)
                {
                    visual.localScale = _defaultVisualScale;
                    visual.localPosition = _defaultVisualPosition;
                    var sr = visual.GetComponent<SpriteRenderer>();
                    if (sr != null && _defaultVisualSprite != null) sr.sprite = _defaultVisualSprite;
                }
            }
            else if (characterPrefabs != null)
            {
                string wantName = "player_" + character.ToString().ToLowerInvariant();
                GameObject srcPrefab = null;
                for (int i = 0; i < characterPrefabs.Length; i++)
                {
                    if (characterPrefabs[i] != null && characterPrefabs[i].name.ToLowerInvariant() == wantName)
                    {
                        srcPrefab = characterPrefabs[i];
                        break;
                    }
                }
                if (srcPrefab != null)
                {
                    var srcVisual = srcPrefab.transform.Find("visual");
                    if (srcVisual != null)
                    {
                        float ratio = Mathf.Abs(srcPrefab.transform.localScale.x) / Mathf.Max(1e-4f, Mathf.Abs(transform.localScale.x));
                        visual.localScale = Vector3.Scale(srcVisual.localScale, new Vector3(ratio, ratio, 1f));
                        visual.localPosition = srcVisual.localPosition * ratio;
                        var sr = visual.GetComponent<SpriteRenderer>();
                        var srcSr = srcVisual.GetComponent<SpriteRenderer>();
                        if (sr != null && srcSr != null) sr.sprite = srcSr.sprite;
                    }
                }
            }

            var resolver = visual.GetComponent<SpriteResolver>();
            if (resolver != null) resolver.ResolveSpriteToSpriteRenderer();
            if (_solidCollider is CapsuleCollider2D capsule) FitStandingCapsule(capsule, character);
        }

        private bool IsAnyPanelOpen()
        {
            if (keypadOverlay != null && keypadOverlay.IsOpen) return true;
            if (_safeBoxes != null)
            {
                foreach (var box in _safeBoxes)
                    if (box != null && box.IsPanelOpen) return true;
            }
            if (_craftingDesks != null)
            {
                foreach (var desk in _craftingDesks)
                    if (desk != null && desk.IsPanelOpen) return true;
            }
            return false;
        }

        private void UpdateNearestInteractable()
        {
            Vector2 origin = InteractionOrigin(transform.position);
            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, InteractRadius);

            IL3_Interactable best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null || !col.enabled || col.transform.IsChildOf(transform) || col.gameObject == gameObject) continue;

                var interactable = col.GetComponent<IL3_Interactable>();
                if (interactable is L3_HidingSpot) continue; // hiding spots are F-key only
                if (interactable is not MonoBehaviour behaviour || !behaviour.isActiveAndEnabled ||
                    !interactable.CanInteract(coreBridge) || !CanReachCollider(origin, col, behaviour)) continue;

                float distSq = ((Vector2)col.bounds.center - origin).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = interactable;
                }
            }

            _currentSearchTarget = null;
            foreach (var container in _searchContainers)
            {
                if (container == null || !container.isActiveAndEnabled ||
                    container.GetComponent<IL3_Interactable>() is MonoBehaviour target &&
                    target.isActiveAndEnabled && target is not L3_HidingSpot) continue;

                Vector2 point = container.InteractionPoint;
                float distSq = (point - origin).sqrMagnitude;
                if (distSq >= bestDistSq ||
                    (point - (Vector2)transform.position).sqrMagnitude > container.InteractionRange * container.InteractionRange ||
                    !CanReachWithoutWall(origin, point, container.transform)) continue;

                bestDistSq = distSq;
                _currentSearchTarget = container;
                best = null;
            }

            _currentTarget = best;
            _currentHidingSpot = FindNearbyHidingSpot();
            string prompt = _currentSearchTarget != null
                ? SearchPrompt()
                : best?.GetPromptText(coreBridge) ?? _currentHidingSpot?.GetPromptText(coreBridge) ?? "";

            // L1-style shared CollectibleInteractable (Tilemap textbooks + InteractablePromptEffect):
            // include it in the same nearest-target selection as L1HUD so the spark and shared blue prompt work in L3.
            var sharedCollectible = FindNearestSharedCollectible(origin, ref bestDistSq);
            if (sharedCollectible != null)
            {
                _currentTarget = null;
                _currentSearchTarget = null;
                _currentHidingSpot = null;
                string itemName = SearchItemDatabase.Instance != null
                    ? SearchItemDatabase.Instance.GetDisplayName(sharedCollectible.ItemType)
                    : SearchItemNames.DisplayName(sharedCollectible.ItemType);
                prompt = "[E] Pick up " + itemName;
            }
            _currentPrompt = prompt;
        }

        // Same wording as Level 2's centre prompt.
        private string SearchPrompt()
        {
            if (_currentHidingSpot != null && _currentHidingSpot.gameObject == _currentSearchTarget.gameObject &&
                _currentHidingSpot.AnimatedWardrobe is Wardrobe wardrobe)
                return wardrobe.IsOpen ? "[E] Search / F Hide" : "[E] Search / F Open";
            return $"[E] Search {_currentSearchTarget.ContainerName}";
        }

        private CollectibleInteractable FindNearestSharedCollectible(Vector2 origin, ref float bestDistSq)
        {
            if (_collectibles == null || _collectibles.Length == 0)
                _collectibles = FindObjectsByType<CollectibleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            CollectibleInteractable nearest = null;
            for (int i = 0; i < _collectibles.Length; i++)
            {
                var col = _collectibles[i];
                if (col == null || !col.isActiveAndEnabled || col.Collected) continue;
                float range = Mathf.Max(0.1f, col.InteractRange);
                float distSq = ((Vector2)col.FocusPosition - origin).sqrMagnitude;
                if (distSq > range * range || distSq >= bestDistSq) continue;
                bestDistSq = distSq;
                nearest = col;
            }
            return nearest;
        }

        private string GetWorldPromptKey(InteractablePromptEffect effect)
        {
            if (coreBridge == null || coreBridge.IsLevelCleared || IsHidden || _botDriving) return null;

            // L1-style Tilemap collectibles: same range/key rule as L1HUD.GetWorldPromptKey.
            var sharedCollectible = effect.GetComponentInParent<CollectibleInteractable>();
            if (sharedCollectible != null)
            {
                if (!sharedCollectible.isActiveAndEnabled || sharedCollectible.Collected) return null;
                Vector2 collectibleDelta = (Vector2)transform.position - (Vector2)effect.WorldRangePosition;
                if (collectibleDelta.sqrMagnitude > effect.DetectRange * effect.DetectRange) return null;
                return "E";
            }

            var target = effect.GetComponentInParent<IL3_Interactable>();
            if (target is L3_HidingSpot spot)
            {
                bool canHide = spot == _currentHidingSpot;
                bool canSearch = HasSearchPrompt(effect);
                if (canHide) return canSearch ? "E Search/ F Hide" : "F Hide";
                return canSearch ? "E Search" : null;
            }
            if (target is L3_KitchenCabinet cabinet && ReferenceEquals(cabinet, _currentTarget) && cabinet.CanInteract(coreBridge))
                return cabinet.IsLocked(coreBridge) ? "E Unlock" : "E Search";

            if (target is MonoBehaviour behaviour)
                return behaviour.isActiveAndEnabled && ReferenceEquals(target, _currentTarget) &&
                    target.CanInteract(coreBridge) ? "E" : null;

            return HasSearchPrompt(effect) ? "E Search" : null;
        }

        private bool HasSearchPrompt(InteractablePromptEffect effect) =>
            _currentSearchTarget != null && effect.GetComponentInParent<SearchContainer>() == _currentSearchTarget;

        // The player agent selects and activates L3 search containers with the same E handler as pickups.
        private bool UsesSharedInteractionInput(Component component) => component is not SearchContainer;

        private L3_HidingSpot FindNearbyHidingSpot()
        {
            if (_hidingSpots == null || _hidingSpots.Length == 0) return null;
            Vector2 origin = InteractionOrigin(transform.position);
            L3_HidingSpot best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _hidingSpots.Length; i++)
            {
                var spot = _hidingSpots[i];
                if (spot == null || !spot.isActiveAndEnabled) continue;
                var wardrobe = spot.AnimatedWardrobe;
                if (wardrobe != null && (wardrobe.IsBusy || !wardrobe.IsPlayerInRange(_alexMovement))) continue;
                // Same reach rule as searching, so "E Search" and "F Hide" appear together.
                if (wardrobe != null ? !CanReachWithoutWall(origin, wardrobe.InteractionPosition, spot.transform)
                    : !CanReachInteractableFrom(spot, transform.position)) continue;
                float distSq = ((Vector2)spot.transform.position - origin).sqrMagnitude;
                if (distSq < bestDistSq && distSq <= (InteractRadius + 1.0f) * (InteractRadius + 1.0f))
                {
                    bestDistSq = distSq;
                    best = spot;
                }
            }
            return best;
        }

        private float InteractRadius => interactRadiusOverride > 0f
            ? interactRadiusOverride : coreBridge.GetConfig().whiteboxInteractRadius;

        private Vector2 InteractionOrigin(Vector2 playerPosition)
            => playerPosition + _interactionOffset;

        internal bool CanReachInteractableFrom(MonoBehaviour target, Vector2 position)
        {
            if (target == null || !target.isActiveAndEnabled) return false;
            Vector2 origin = InteractionOrigin(position);
            foreach (var col in target.GetComponents<Collider2D>())
                if (col.enabled && CanReachCollider(origin, col, target)) return true;
            return false;
        }

        internal bool TryInteractWith(MonoBehaviour target)
        {
            if (coreBridge == null || coreBridge.IsLevelCleared || coreBridge.RemainingChances <= 0 ||
                target is not IL3_Interactable interactable || !interactable.CanInteract(coreBridge) ||
                !CanReachInteractableFrom(target, transform.position))
                return false;

            SearchUIState.MarkInteractionUsed();
            TriggerInteractAnimation();
            interactable.Interact(gameObject, coreBridge);
            return true;
        }

        private bool CanReachCollider(Vector2 origin, Collider2D targetCol, MonoBehaviour target)
        {
            Vector2 nearest = targetCol.ClosestPoint(origin);
            if ((nearest - origin).sqrMagnitude > InteractRadius * InteractRadius) return false;
            if (target is L3_DoorAdapter && Vector2.Distance(origin, targetCol.bounds.center) > 1.55f &&
                (!targetCol.isTrigger || (nearest - origin).sqrMagnitude > 0.4f * 0.4f)) return false;

            var door = targetCol.GetComponentInParent<DoorController>();
            return CanReachWithoutWall(origin, nearest, targetCol.transform, door?.solidCollider) ||
                CanReachWithoutWall(origin, targetCol.bounds.center, targetCol.transform, door?.solidCollider);
        }

        private bool CanReachWithoutWall(Vector2 origin, Vector2 targetPt, Transform targetRoot, Collider2D allowedDoor = null)
        {
            Vector2 delta = targetPt - origin;
            float dist = delta.magnitude;
            if (dist < 0.1f) return true;

            var hits = Physics2D.RaycastAll(origin, delta / dist, dist);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i].collider;
                if (h == null || !h.enabled || h.isTrigger) continue;
                if (h == _solidCollider || h.transform.IsChildOf(transform)) continue;
                if (h.transform == targetRoot || h.transform.IsChildOf(targetRoot) || h == allowedDoor) continue;
                return false;
            }
            return true;
        }

        public void ToggleHide(Vector3 spotPosition, string spotName, L3_CoreBridge bridge)
        {
            if (_isHidden)
            {
                ExitHide(bridge);
                return;
            }

            _positionBeforeHide = transform.position;
            if (_body != null)
            {
                _simulateAfterHide = _body.simulated;
                _body.simulated = false;
            }
            WarpTo(spotPosition);
            _isHidden = true;
            SyncL3MovementLock(true);
            SetVisualAlpha(0.35f);
            bridge?.Notify($"Hiding ({spotName}). Cameras and parents cannot see you.");
        }

        /// <summary>
        /// Allows L3_AutoPlaytest to drive real Animator Walk/Sneak states and sprite facing
        /// while keeping manual keyboard movement locked.
        /// </summary>
        public void SetBotDriveState(bool botActive, bool moving, bool sneaking, float moveDirX)
        {
            _botDriving = botActive;
            _isMoving = botActive && moving;
            _isSneaking = botActive && sneaking;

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

        private void UpdatePlayerFootstepAudio()
        {
            if (_sfxSource == null || footstepClip == null) return;
            if (_isMoving && !_isSneaking && !_isHidden && Time.time >= _nextStepSoundTime)
            {
                float sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat("HouseArrest.SfxVolume", 1f));
                if (sfxVol > 0.001f) _sfxSource.PlayOneShot(footstepClip, 0.38f * sfxVol);
                _nextStepSoundTime = Time.time + 0.36f;
            }
        }

        public void TriggerInteractAnimation()
        {
            if (_alexMovement != null) _alexMovement.PlayInteract();
            else if (_animator != null) _animator.SetTrigger("Interact");
        }

        private Wardrobe FindOccupiedWardrobe()
        {
            if (_hidingSpots == null) return null;
            foreach (var spot in _hidingSpots)
            {
                var wardrobe = spot != null ? spot.AnimatedWardrobe : null;
                if (wardrobe != null && wardrobe.Contains(_alexMovement)) return wardrobe;
            }
            return null;
        }

        public void ForceExitHide()
        {
            FindOccupiedWardrobe()?.CancelHiding();
            if (_isHidden)
            {
                RestorePositionAfterHide();
            }
            if (_alexMovement != null && _alexMovement.IsHiding)
            {
                _alexMovement.EndHiding();
            }
        }

        private void ExitHide(L3_CoreBridge bridge)
        {
            RestorePositionAfterHide();
            bridge?.Notify("You left the hiding spot.");
        }

        private void RestorePositionAfterHide()
        {
            _isHidden = false;
            WarpTo(_positionBeforeHide);
            if (_body != null) _body.simulated = _simulateAfterHide;
            SetVisualAlpha(1f);
        }

        internal void WarpTo(Vector3 position)
        {
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                _body.position = position;
            }
            transform.position = position;
            Physics2D.SyncTransforms();
            _lastFramePosition = position;
            _isMoving = false;
            _currentTarget = null;
            _currentPrompt = "";
        }

        internal IEnumerator RunOutOfHouse(Vector2 direction)
        {
            SyncL3MovementLock(true);
            if (_body != null) _body.simulated = false;
            if (_animator != null) _animator.SetBool("IsMoving", true);
            if (_bodyVisualRenderer != null && direction.x != 0f)
                _bodyVisualRenderer.flipX = direction.x > 0f;

            Vector3 start = transform.position;
            Vector3 finish = start + (Vector3)(direction * 3.2f);
            const float duration = 0.75f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                transform.position = Vector3.Lerp(start, finish, elapsed / duration);
                yield return null;
            }
            transform.position = finish;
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
