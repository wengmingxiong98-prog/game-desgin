using HouseArrest.MenuUI;

/// <summary>Character-trait helpers shared by the L1 inventory and containers.</summary>
public static class CharacterRules
{
    public static string SelectedCharacterId
    {
        get
        {
            var selected = GameSession.selectedCharacter;
            return selected != null && !string.IsNullOrEmpty(selected.id)
                ? selected.id.Trim().ToLowerInvariant()
                : "alex"; // direct-play default in Level1
        }
    }

    public static bool IsAlex => SelectedCharacterId == "alex";
    public static bool IsLeo => SelectedCharacterId == "leo";
    public static bool IsMia => SelectedCharacterId == "mia";

    /// <summary>Nina's OCD trait: inventory +2 slots, safe box +1 slot.</summary>
    public static bool IsNina => SelectedCharacterId == "nina";

    /// <summary>Alex's Prankster trait: one free basic-lock open per level.</summary>
    public static bool HasPranksterTrait => IsAlex;

    /// <summary>Leo's Big build trait: 4 chances instead of 3 (ready for HUD/capture systems).</summary>
    public static int MaxChances => IsLeo ? 4 : 3;

    /// <summary>Mia's Nimble trait: ignores traps and cannot be reported by bribable NPCs.</summary>
    public static bool IsImmuneToTraps => IsMia;
    public static bool IsImmuneToBribableReports => IsMia;
}
