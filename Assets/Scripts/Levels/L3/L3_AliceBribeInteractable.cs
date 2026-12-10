// SWE 305 House Arrest - Level 3
// Alice (1F wandering neutral tattletale).
// Sees player -> runs to tell parents (unless bribed or player is Mia).
// Bribe with Cake (#15) -> sets Alice_Bribed flag & grants GarageClue (#16).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_AliceBribeInteractable : MonoBehaviour, IL3_Interactable
    {
        [Header("Patrol")]
        [SerializeField] private Transform[] wanderWaypoints;
        [SerializeField] private float moveSpeed = 1.7f;
        [SerializeField] private float snitchCooldown = 5f;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color bribedColor = new Color(0.95f, 0.7f, 0.9f);

        private L3_CoreBridge _bridge;
        private L3_PlayerAgent _playerAgent;
        private L3_WhiteboxPlayer _player;
        private int _waypointIndex;
        private Vector2 _facing = Vector2.right;
        private float _snitchCooldownTimer;

        public void ConfigureWaypoints(Transform[] waypoints)
        {
            wanderWaypoints = waypoints;
        }

        private void Awake()
        {
            _bridge = FindFirstObjectByType<L3_CoreBridge>();
            _playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            _player = FindFirstObjectByType<L3_WhiteboxPlayer>();
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (_bridge == null) _bridge = FindFirstObjectByType<L3_CoreBridge>();
            if (_bridge == null || _bridge.IsLevelCleared) return;

            WanderStep();

            if (_snitchCooldownTimer > 0f)
            {
                _snitchCooldownTimer -= Time.deltaTime;
                return;
            }

            if (_bridge.GetFlag(L3_Constants.FlagAliceBribed) || _bridge.IsImmuneToAliceAndDoge())
                return;

            CheckSeePlayerAndSnitch();
        }

        private void WanderStep()
        {
            if (wanderWaypoints == null || wanderWaypoints.Length == 0) return;
            Transform wp = wanderWaypoints[_waypointIndex];
            if (wp == null) return;

            Vector2 pos = transform.position;
            Vector2 target = wp.position;
            Vector2 delta = target - pos;
            if (delta.magnitude < 0.15f)
            {
                _waypointIndex = (_waypointIndex + 1) % wanderWaypoints.Length;
            }
            else
            {
                _facing = delta.normalized;
                transform.position = Vector2.MoveTowards(pos, target, moveSpeed * Time.deltaTime);
            }
        }

        private void CheckSeePlayerAndSnitch()
        {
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
                _snitchCooldownTimer = snitchCooldown;
                _bridge.TriggerAlert("Alice 看到你了，正在跑去向爸妈告状！", transform.position);
            }
        }

        #region IL3_Interactable

        public string GetPromptText(L3_CoreBridge bridge)
        {
            if (bridge.GetFlag(L3_Constants.FlagAliceBribed))
                return $"Alice（已收买：车库密码是 {bridge.GetConfig().garagePasscode}）";

            if (bridge.HasItem(L3_ItemId.Cake))
                return "[E] 用【蛋糕】收买 Alice，换取车库密码线索";

            return bridge.IsImmuneToAliceAndDoge()
                ? "Alice（Mia 特性生效：不会告状；给蛋糕仍可换车库密码）"
                : "Alice（容易去告状！可去一楼厨房冰箱拿【蛋糕】收买）";
        }

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null) return;

            if (bridge.GetFlag(L3_Constants.FlagAliceBribed))
            {
                bridge.Notify($"Alice 小声说：“车库密码是 {bridge.GetConfig().garagePasscode}，别告诉爸妈哦！”");
                return;
            }

            if (!bridge.HasItem(L3_ItemId.Cake))
            {
                bridge.Notify("Alice 说：“哼，除非给我吃冰箱里的【蛋糕】，不然我就去告状！”");
                return;
            }

            bridge.ConsumeItem(L3_ItemId.Cake);
            bridge.SetFlag(L3_Constants.FlagAliceBribed, true);
            bridge.TryAddItem(L3_ItemId.GarageClue);
            if (bodyRenderer != null) bodyRenderer.color = bribedColor;
            bridge.Notify($"成功收买 Alice！她不再告状，并告诉你车库密码：{bridge.GetConfig().garagePasscode}");
        }

        #endregion
    }
}
