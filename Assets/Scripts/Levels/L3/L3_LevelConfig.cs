// SWE 305 House Arrest - Level 3
// Single ScriptableObject holding all L3 tunable values and TBD design toggles.
// Never hardcode gameplay numbers inside L3 MonoBehaviours.

using UnityEngine;

namespace HouseArrest.L3
{
    [CreateAssetMenu(fileName = "L3_LevelConfig", menuName = "HouseArrest/L3/Level Config")]
    public class L3_LevelConfig : ScriptableObject
    {
        [Header("Core Rule Mirrors (Override from GameConfig once Core merges)")]
        public int baseChances = 3;
        public int leoChances = 4;
        public int baseInventorySlots = 4;
        public int ninaInventorySlots = 6;
        public int baseSafeBoxSlots = 2;
        public int ninaSafeBoxSlots = 3;
        [Range(0.2f, 1f)] public float sneakSpeedMultiplier = 0.5f;
        [Tooltip("Party countdown limit in seconds (default 20 min = 1200s).")]
        public float partyTimeLimitSeconds = 1200f;

        [Header("Security Cameras (x3)")]
        public float cameraAlertSeconds = 2f;
        public float sockBlindDurationSeconds = 30f;
        [Tooltip("TBD Toggle: Can the sock be reused after blinding a camera?")]
        public bool sockReusable = false;
        [Tooltip("TBD Toggle: Full camera meter triggers immediate capture (true) or alerts parents (false).")]
        public bool cameraFullTriggersImmediateCapture = false;

        [Header("Pickpocket Windows (Mom Kitchen / Dad Living Room)")]
        public float momPatrolDurationSeconds = 12f;
        public float momCookingWindowSeconds = 10f;
        public float dadPatrolDurationSeconds = 12f;
        public float dadDozingWindowSeconds = 10f;
        public float pickpocketRange = 1.8f;
        [Tooltip("Allowed angle cone behind the NPC's facing direction (degrees).")]
        [Range(30f, 180f)] public float pickpocketBehindAngle = 110f;
        [Tooltip("TBD Toggle: Failed pickpocket triggers immediate capture (true) or alerts NPC (false).")]
        public bool pickpocketFailTriggersImmediateCapture = false;

        [Header("Puzzles & Exits (L3)")]
        public string safePasscode = "1203";
        public string garagePasscode = "4826";

        [Tooltip("TBD Toggle: Enable non-bribe route for Garage Gate.")]
        public bool enableGarageNonBribeRoute = true;
        [Tooltip("TBD Toggle: Item required for Garage Gate non-bribe route (changeable after team meeting).")]
        public L3_ItemId garageNonBribeRequiredItem = L3_ItemId.Crowbar;

        [Tooltip("TBD Toggle: Keep Confiscated Safe in Parents' Bedroom (true) or respawn items (false).")]
        public bool keepConfiscatedSafe = false;

        [Tooltip("Noise radius when climbing the yard fence.")]
        public float yardFenceNoiseRadius = 5f;

        [Header("Alice & Doge")]
        public float aliceVisionRange = 4.2f;
        public float aliceVisionAngle = 80f;
        public float dogeHearingRange = 4.5f;

        [Header("Whitebox Test Harness")]
        public float whiteboxPlayerMoveSpeed = 4.5f;
        public float whiteboxInteractRadius = 1.6f;
    }
}
