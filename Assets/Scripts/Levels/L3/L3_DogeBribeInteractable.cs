// SWE 305 House Arrest - Level 3
// Doge (Yard noise alarm & bribe helper).
// In L3, Doge only accepts Premium Sausage (#18) from the Kitchen Locked Cabinet.
// Hearing un-sneaked movement triggers barking alert unless bribed or player is Mia.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_DogeBribeInteractable : MonoBehaviour, IL3_Interactable, IResumePart
    {
        void IResumePart.Transfer(ResumeRecord d)
        {
            d.Field(nameof(_barkCooldownTimer), ref _barkCooldownTimer);
            d.Position(this);
        }

        [SerializeField] private float barkCooldown = 4f;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color happyColor = new Color(0.45f, 0.85f, 0.55f);
        [SerializeField] private Sprite emoteBarkSprite;
        [SerializeField] private Sprite emoteHeartSprite;
        [SerializeField] private AudioClip barkClip;

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _player;
        private Animator _animator;
        private SpriteRenderer _emoteRenderer;
        private AudioSource _sfxSource;
        private Color _initialColor = Color.white;
        private readonly DogeReaction reaction = new DogeReaction();
        private float _barkCooldownTimer;
        private float _emoteHideTime;

        public void ConfigureFeedback(Sprite barkSprite, Sprite heartSprite, AudioClip barkAudio)
        {
            emoteBarkSprite = barkSprite;
            emoteHeartSprite = heartSprite;
            barkClip = barkAudio;
        }

        private void Awake()
        {
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            _animator = GetComponentInChildren<Animator>();
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null) _initialColor = bodyRenderer.color;

            var emoteGo = new GameObject("L3_DogeEmote");
            emoteGo.transform.SetParent(transform, false);
            float invScale = Mathf.Abs(transform.lossyScale.y) > 0.01f ? 1f / Mathf.Abs(transform.lossyScale.y) : 1f;
            emoteGo.transform.localPosition = new Vector3(0f, 1.15f * invScale, 0f);
            _emoteRenderer = emoteGo.AddComponent<SpriteRenderer>();
            bool useCharLayer = SortingLayer.NameToID("Characters") != 0;
            _emoteRenderer.sortingLayerName = useCharLayer ? "Characters" : "Default";
            _emoteRenderer.sortingOrder = useCharLayer ? 32000 : 1525;
            _emoteRenderer.enabled = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
        }

        public void ResetForNewRun()
        {
            reaction.Cancel();
            _barkCooldownTimer = 0f;
            _emoteHideTime = 0f;
            if (_emoteRenderer != null) _emoteRenderer.enabled = false;
            if (bodyRenderer != null) bodyRenderer.color = _initialColor;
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

        private void OnDisable()
        {
            reaction.Cancel();
            if (_sfxSource != null && _sfxSource.isPlaying) _sfxSource.Stop();
        }

        private void Update()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            if (_emoteRenderer != null && _emoteRenderer.enabled && Time.time >= _emoteHideTime)
            {
                _emoteRenderer.enabled = false;
            }

            if (GameTestMode.NpcAggroDisabled) { reaction.Cancel(); return; }

            if (_barkCooldownTimer > 0f)
            {
                _barkCooldownTimer -= Time.deltaTime;
                return;
            }

            if (_bridge.GetFlag(L3_Constants.FlagDogeBribed) || _bridge.IsImmuneToAliceAndDoge())
            {
                reaction.Cancel();
                return;
            }

            if (_playerAgent == null) _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (_playerAgent == null && _player == null) _player = FindFirstObjectByType<L3_WhiteboxPlayer>();

            Transform playerTf = null;
            bool makingNoise = false;
            if (_playerAgent != null)
            {
                if (_playerAgent.IsHidden) { reaction.Cancel(); return; }
                playerTf = _playerAgent.transform;
                makingNoise = _playerAgent.IsMakingNoise;
            }
            else if (_player != null)
            {
                if (_player.IsHidden) { reaction.Cancel(); return; }
                playerTf = _player.transform;
                makingNoise = _player.IsMakingNoise;
            }
            if (playerTf == null) return;

            float dist = Vector2.Distance(transform.position, playerTf.position);
            bool animated = _animator != null && _animator.runtimeAnimatorController != null;
            if (!reaction.Pending && NpcHearing.Hears(makingNoise, dist, _bridge.GetConfig().dogeHearingRange))
            {
                reaction.Spot(Time.time, DogeReaction.SpotSeconds);
                if (animated) _animator.SetTrigger("Spot");
            }
            if (reaction.TryBark(Time.time))
            {
                _barkCooldownTimer = barkCooldown;
                if (animated) _animator.SetTrigger("Bark");
                ShowEmote(emoteBarkSprite, 2.2f);
                if (_sfxSource != null && barkClip != null
                    && (L3_FloorController.Instance == null || L3_FloorController.CurrentFloor == L3_FloorId.Downstairs))
                {
                    float falloff = Mathf.Clamp01(1f - dist / 12f);
                    if (falloff > 0.02f) _sfxSource.PlayOneShot(barkClip, 1.0f * falloff);
                }
                _bridge.TriggerAlert("Doge 听见脚步声开始狂吠，正在引来父母！", transform.position);
            }
        }

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (bridge.GetFlag(L3_Constants.FlagDogeBribed))
                return "Doge（正在开心吃高级香肠，已安全）";

            if (bridge.HasItem(L3_ItemId.PremiumSausage))
                return "[E] 喂【高级香肠】收买 Doge";

            return bridge.IsImmuneToAliceAndDoge()
                ? "Doge（Mia 特性生效：不会对你吠叫告警）"
                : "Doge（只认厨房上锁储物柜里的【高级香肠】！）";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;

            if (bridge.GetFlag(L3_Constants.FlagDogeBribed))
            {
                bridge.Notify("Doge 摇着尾巴啃香肠，不会再叫了。");
                return;
            }

            if (!bridge.HasItem(L3_ItemId.PremiumSausage))
            {
                bridge.Notify("Doge 嫌弃普通零食，L3 必须用厨房上锁储物柜里的【高级香肠】收买！");
                return;
            }

            bridge.ConsumeItem(L3_ItemId.PremiumSausage);
            bridge.SetFlag(L3_Constants.FlagDogeBribed, true);
            if (bodyRenderer != null) bodyRenderer.color = happyColor;
            ShowEmote(emoteHeartSprite, 3.0f);
            bridge.Notify("成功用【高级香肠】收买 Doge！后院路线已安全。");
        }
    }
}
