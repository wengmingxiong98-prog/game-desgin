using UnityEngine;

namespace HouseArrest.MenuUI
{
    /// <summary>Run-scoped state. Scene loads do not clear the confirmed character.</summary>
    public static class GameSession
    {
        public static CharacterData selectedCharacter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => BeginNewGame();

        public static void BeginNewGame() => selectedCharacter = null;
    }
}
