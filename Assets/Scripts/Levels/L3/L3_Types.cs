// SWE 305 House Arrest - Level 3
// Namespace: HouseArrest.L3 | Prefix: L3_
// Mirrors shared GameIds from Core specification without polluting the HouseArrest namespace.

using UnityEngine;

namespace HouseArrest.L3
{
    /// <summary>
    /// Mirrors Core GameIds.ItemId (1-19). Values match the unified team ID table 1:1.
    /// </summary>
    public enum L3_ItemId
    {
        None = 0,
        Hanger = 1,               // 衣架
        Bedsheet = 2,             // 床单
        BasicLockpick = 3,        // 简易撬锁器
        BedsheetRope = 4,         // 床单绳
        Textbook = 5,             // 教科书 (0格, 不可没收)
        Screwdriver = 6,          // 螺丝刀
        Crowbar = 7,              // 撬棍
        ReinforcedLockpickKit = 8,// 强化撬锁套装
        Snack = 9,                // 零食
        YardKey = 10,             // 后院钥匙
        Key1 = 11,                // 钥匙 #1 (父母主卧)
        Key2 = 12,                // 钥匙 #2 (保险柜)
        MomBackupKey = 13,        // 妈妈备用钥匙 (厨房扒窃)
        SafeClue = 14,            // 保险柜线索 (0格, 不可没收)
        Cake = 15,                // 蛋糕 (冰箱 -> 收买 Alice)
        GarageClue = 16,          // 车库线索 (0格, 不可没收, 收买 Alice 获得)
        GarageRemote = 17,        // 车库遥控器 (客厅扒窃 Dad)
        PremiumSausage = 18,      // 高级香肠 (厨房基础锁储物柜 -> 收买 Doge)
        Sock = 19                 // 袜子 (蒙摄像头 30 秒)
    }

    /// <summary>
    /// Mirrors Core LockType. Only Basic can be opened by Alex's free mischief trait.
    /// </summary>
    public enum L3_LockType
    {
        Basic,
        Reinforced,
        DoubleLock,
        Code,
        Key
    }

    /// <summary>
    /// L3 Exit identifiers matching team specification.
    /// </summary>
    public enum L3_ExitId
    {
        L3_FrontDoor,
        L3_GarageGate,
        L3_YardDoor
    }

    /// <summary>
    /// Playable characters for testing trait hooks via L3_CoreBridge.
    /// </summary>
    public enum L3_CharacterId
    {
        Leo,   // 小胖: 4 chances
        Mia,   // 飞毛腿: Alice does not snitch, Doge does not bark/alert
        Alex,  // 小捣蛋: 1 free Basic lock per level (Kitchen Cabinet)
        Nina   // 收纳控: 6 inventory slots, 3 safebox slots
    }

    /// <summary>
    /// Ending determined by global party countdown when clearing L3.
    /// </summary>
    public enum L3_EndingType
    {
        Party,
        MissTheParty
    }

    /// <summary>
    /// Unified flag & cutscene ID constants for L3.
    /// </summary>
    public static class L3_Constants
    {
        // Shared Level Flags
        public const string FlagDogeBribed = "Doge_Bribed";
        public const string FlagAliceBribed = "Alice_Bribed";

        // L3 Persistent Lock Flags (unlocked locks remain open after being caught)
        public const string FlagFrontLock1Open = "L3_FrontLock1_Open";
        public const string FlagFrontLock2Open = "L3_FrontLock2_Open";
        public const string FlagSafeOpen = "L3_Safe_Open";
        public const string FlagKitchenCabinetOpen = "L3_KitchenCabinet_Open";
        public const string FlagKitchenFridgeOpen = "L3_KitchenFridge_Open";
        public const string FlagYardDoorPried = "L3_YardDoor_Pried";
        public const string FlagGarageUnlocked = "L3_Garage_Unlocked";

        // Cutscene IDs
        public const string CutsceneRunToParty = "L3_RunToParty";
        public const string CutsceneCaught = "Caught";
        public const string CutsceneCaughtFinal = "CaughtFinal";

        // Scene Conventions
        public const string PlayerTag = "Player";
        public const string ObstacleLayerName = "Obstacle";

        public static string GetItemDisplayName(L3_ItemId item)
        {
            return item switch
            {
                L3_ItemId.Hanger => "Hanger",
                L3_ItemId.Bedsheet => "Bedsheet",
                L3_ItemId.BasicLockpick => "Lockpick",
                L3_ItemId.BedsheetRope => "Bedsheet Rope",
                L3_ItemId.Textbook => "Textbook",
                L3_ItemId.Screwdriver => "Screwdriver",
                L3_ItemId.Crowbar => "Crowbar",
                L3_ItemId.ReinforcedLockpickKit => "Lockpick Kit",
                L3_ItemId.Snack => "Snack",
                L3_ItemId.YardKey => "Yard Key",
                L3_ItemId.Key1 => "Front Door Key #1",
                L3_ItemId.Key2 => "Front Door Key #2",
                L3_ItemId.MomBackupKey => "Mom's Spare Key",
                L3_ItemId.SafeClue => "Safe Code Clue",
                L3_ItemId.Cake => "Cake",
                L3_ItemId.GarageClue => "Garage Code Clue",
                L3_ItemId.GarageRemote => "Garage Remote",
                L3_ItemId.PremiumSausage => "Premium Sausage",
                L3_ItemId.Sock => "Sock",
                _ => "None"
            };
        }

        /// <summary>
        /// Per team rules: textbooks & code clues take 0 inventory slots and cannot be confiscated.
        /// </summary>
        public static bool IsZeroSlotNonConfiscatable(L3_ItemId item)
        {
            return item == L3_ItemId.Textbook
                || item == L3_ItemId.SafeClue
                || item == L3_ItemId.GarageClue;
        }
    }

    /// <summary>
    /// Minimal interactable contract for L3 components.
    /// When Core's IInteractable is merged, L3 components can also implement HouseArrest.IInteractable.
    /// </summary>
    public interface IL3_Interactable
    {
        string GetPromptText(L3_CoreBridge bridge);
        bool CanInteract(L3_CoreBridge bridge);
        void Interact(GameObject interactor, L3_CoreBridge bridge);
    }
}
