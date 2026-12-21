using UnityEngine;

namespace HouseArrest.MenuUI
{
    /// <summary>Menu-owned progression. Call CompleteLevel after a successful gameplay level.</summary>
    public static class LevelProgress
    {
        private const string Prefix = "HouseArrest.MenuUI.Level.";
        public static bool IsUnlocked(int level) => level == 1 || (level >= 2 && level <= 3 && Stars(level - 1) > 0);
        public static int Stars(int level) => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + level + ".Stars", 0), 0, 3);
        public static void ResetForNewGame()
        {
            for (int level = 1; level <= 3; level++)
                PlayerPrefs.DeleteKey(Prefix + level + ".Stars");
            PlayerPrefs.Save();
        }

        public static void CompleteLevel(int level, int stars)
        {
            if (level < 1 || level > 3) return;
            if (!IsUnlocked(level)) { ExitSave.SaveCompletion(level); return; }
            PlayerPrefs.SetInt(Prefix + level + ".Stars", Mathf.Max(Stars(level), Mathf.Clamp(stars, 0, 3)));
            PlayerPrefs.Save();
            ExitSave.SaveCompletion(level);
        }
    }
}
