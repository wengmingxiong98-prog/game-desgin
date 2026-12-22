/// <summary>
/// Test flags read by the level scripts. Always false: the F1 panel that switched them on was removed.
/// </summary>
public static class GameTestMode
{
    public static bool NpcAggroDisabled;
    public static bool AllDoorsOpen;
    public static bool AllConditionsTrue;
    public static bool ShowInteractionPoints;

    public static void ResetCheats()
    {
        NpcAggroDisabled = false;
        AllDoorsOpen = false;
        AllConditionsTrue = false;
        ShowInteractionPoints = false;
        InteractablePromptEffect.ForceShowAllForTesting = false;
    }
}
