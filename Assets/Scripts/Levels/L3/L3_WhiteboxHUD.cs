// SWE 305 House Arrest - Level 3
// [L3 Whitebox Test Harness]
// Displays L3 HUD (objective, party timer, chances, character switcher, inventory, flags, prompts, toasts).
// Replace with gameplay-ui branch HUD once integrated.

using System.Collections.Generic;
using UnityEngine;

namespace HouseArrest.L3
{
    public class L3_WhiteboxHUD : MonoBehaviour
    {
        [SerializeField] private L3_CoreBridge coreBridge;
        [SerializeField] private L3_LevelController levelController;
        [SerializeField] private L3_PlayerAgent playerAgent;
        [SerializeField] private L3_WhiteboxPlayer player;

        private readonly List<string> _recentToasts = new();
        private const int MaxToasts = 4;

        public void Configure(L3_CoreBridge bridge, L3_LevelController controller, L3_WhiteboxPlayer wp)
        {
            coreBridge = bridge;
            levelController = controller;
            player = wp;
        }

        public void ConfigureForAgent(L3_CoreBridge bridge, L3_LevelController controller, L3_PlayerAgent agent)
        {
            coreBridge = bridge;
            levelController = controller;
            playerAgent = agent;
        }

        private void Awake()
        {
            if (coreBridge == null) coreBridge = FindFirstObjectByType<L3_CoreBridge>();
            if (levelController == null) levelController = FindFirstObjectByType<L3_LevelController>();
            if (playerAgent == null) playerAgent = FindFirstObjectByType<L3_PlayerAgent>();
            if (player == null) player = FindFirstObjectByType<L3_WhiteboxPlayer>();
        }

        private void OnEnable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnToastMessage += HandleToast;
            }
        }

        private void OnDisable()
        {
            if (coreBridge != null)
            {
                coreBridge.OnToastMessage -= HandleToast;
            }
        }

        private void HandleToast(string msg)
        {
            _recentToasts.Add(msg);
            if (_recentToasts.Count > MaxToasts)
            {
                _recentToasts.RemoveAt(0);
            }
        }

        private void OnGUI()
        {
            if (coreBridge == null) return;

            // 1. Top Status Bar
            float sec = coreBridge.RemainingPartySeconds;
            int min = Mathf.FloorToInt(sec / 60f);
            int rem = Mathf.FloorToInt(sec % 60f);
            string obj = levelController != null ? levelController.CurrentObjective : "逃出家门，冲向派对";

            GUILayout.BeginArea(new Rect(12f, 10f, Screen.width - 24f, 64f));
            GUI.Box(new Rect(0f, 0f, Screen.width - 24f, 58f), "");
            GUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            GUILayout.Label($"<b>L3 道高一尺</b> | 目标：{obj} | 派对倒计时：{min:00}:{rem:00} | 机会：{coreBridge.RemainingChances}/{coreBridge.MaxChances} | 当前角色：{coreBridge.ActiveCharacter}", GUILayout.Height(26f));
            GUILayout.EndHorizontal();

            // Character Switcher Row (for quick trait testing)
            GUILayout.BeginHorizontal();
            GUILayout.Space(10f);
            GUILayout.Label("测试切换角色：", GUILayout.Width(95f));
            if (GUILayout.Button("Leo (4机会)", GUILayout.Width(95f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Leo);
            if (GUILayout.Button("Mia (免疫妹/狗)", GUILayout.Width(115f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Mia);
            if (GUILayout.Button("Alex (免开基础锁)", GUILayout.Width(120f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Alex);
            if (GUILayout.Button("Nina (6格/3箱)", GUILayout.Width(110f))) coreBridge.SwitchCharacterForTesting(L3_CharacterId.Nina);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 2. Left Inventory & Flags Panel
            Rect leftRect = new Rect(12f, 78f, 265f, 340f);
            GUI.Box(leftRect, "");
            GUILayout.BeginArea(new Rect(leftRect.x + 10f, leftRect.y + 8f, leftRect.width - 20f, leftRect.height - 16f));

            GUILayout.Label($"<b>背包 ({coreBridge.UsedInventorySlots}/{coreBridge.MaxInventorySlots})</b>");
            if (coreBridge.InventorySnapshot.Count == 0)
            {
                GUILayout.Label("  （空）");
            }
            else
            {
                foreach (var kv in coreBridge.InventorySnapshot)
                {
                    string zeroTag = L3_Constants.IsZeroSlotNonConfiscatable(kv.Key) ? " [线索0格]" : "";
                    GUILayout.Label($"  • {L3_Constants.GetItemDisplayName(kv.Key)} x{kv.Value}{zeroTag}");
                }
            }

            GUILayout.Space(6f);
            GUILayout.Label($"<b>安全箱</b>：{coreBridge.UsedSafeBoxSlots}/{coreBridge.MaxSafeBoxSlots} 格");
            GUILayout.Label($"<b>关键状态</b>：");
            GUILayout.Label($"  Alice 收买：{(coreBridge.GetFlag(L3_Constants.FlagAliceBribed) ? "是" : "否")}");
            GUILayout.Label($"  Doge 收买：{(coreBridge.GetFlag(L3_Constants.FlagDogeBribed) ? "是" : "否")}");
            GUILayout.Label($"  大门锁：{(coreBridge.GetFlag(L3_Constants.FlagFrontLock1Open) ? "1✓" : "1✗")} {(coreBridge.GetFlag(L3_Constants.FlagFrontLock2Open) ? "2✓" : "2✗")}");
            GUILayout.Label($"  后院加固门：{(coreBridge.GetFlag(L3_Constants.FlagYardDoorPried) ? "已撬开" : "未撬开")}");

            GUILayout.Space(6f);
            GUILayout.Label("<b>操作</b>：WASD 移动 | Shift 静步 | E 交互");
            GUILayout.EndArea();

            // 3. Bottom Center Prompt & Toast Log
            float bw = Mathf.Min(720f, Screen.width - 40f);
            Rect bottomRect = new Rect((Screen.width - bw) * 0.5f, Screen.height - 140f, bw, 128f);
            GUI.Box(bottomRect, "");
            GUILayout.BeginArea(new Rect(bottomRect.x + 12f, bottomRect.y + 8f, bottomRect.width - 24f, bottomRect.height - 16f));

            string rawPrompt = playerAgent != null
                ? playerAgent.CurrentPrompt
                : (player != null ? player.CurrentPrompt : "");
            string prompt = !string.IsNullOrEmpty(rawPrompt)
                ? rawPrompt
                : "靠近道具、门、摄像头或 NPC 按 [E] 交互";
            GUILayout.Label($"<b>▶ {prompt}</b>");
            GUILayout.Space(4f);
            foreach (string toast in _recentToasts)
            {
                GUILayout.Label($"• {toast}");
            }
            GUILayout.EndArea();
        }
    }
}
