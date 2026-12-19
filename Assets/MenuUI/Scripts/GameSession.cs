using UnityEngine;

namespace HouseArrest.MenuUI
{
    /// <summary>Run-scoped state. Scene loads do not clear the confirmed character.</summary>
    public static class GameSession
    {
        public static CharacterData selectedCharacter;
        internal static float BedroomSeconds => bedroomEscapeSeconds;
        internal static float HouseSeconds => houseEscapeSeconds;
        private static float bedroomEscapeSeconds;
        private static float houseEscapeSeconds;

        public static float ElapsedBeforeCountermeasures => bedroomEscapeSeconds + houseEscapeSeconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => BeginNewGame();

        public static void BeginNewGame()
        {
            selectedCharacter = null;
            bedroomEscapeSeconds = 0f;
            houseEscapeSeconds = 0f;
        }

        public static void RecordLevelTime(int level, float seconds)
        {
            if (level == 1) bedroomEscapeSeconds = Mathf.Max(0f, seconds);
            if (level == 2) houseEscapeSeconds = Mathf.Max(0f, seconds);
        }
    }
}
