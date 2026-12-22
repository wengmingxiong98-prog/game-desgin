using System;
using System.Collections;
using HouseArrest.HUDUI;
using HouseArrest.MenuUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Puts the shared in-game HUD (HUD UI/Prefabs/HUD.prefab: level name, objective, countdown, character, chances,
/// inventory, notifications, pause menu with Settings) into a gameplay level and feeds it live data.
/// Level-specific adapters (L1HUD, L2HUD) set the objective/countdown and report lost chances.
/// When the last chance is lost the shared Game Over screen opens (retry reloads this level).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class LevelHUDBridge : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Field(nameof(remaining), ref remaining);
        d.Field(nameof(objective), ref objective);
        if (d.reading && hud != null) { hud.UpdateStrikeDisplay(remaining, maximum); hud.UpdateObjective(objective); }
    }

    public static LevelHUDBridge Instance { get; private set; }
    /// <summary>True while a level HUD is shown; the older OnGUI panels hide themselves then.</summary>
    public static bool IsActive => Instance != null && Instance.isActiveAndEnabled && Instance.hud != null;

    [SerializeField] private GameObject hudPrefab;
    [SerializeField] private string levelName = "L1 — The Bedroom Breakout";
    [SerializeField] private string objective = "Escape the bedroom.";

    /// <summary>Seconds left on the level's countdown, or null for no countdown ("--:--").</summary>
    public Func<double?> Countdown;
    public Func<bool> IsPlayerHidden;
    /// <summary>False once Alex's Lock Trick has been used this level (HUD shows x0). Null: the level updates it itself.</summary>
    public Func<bool> IsTraitAvailable;
    private bool? shownTrait;

    // Chances carried over when a level reloads itself after the player is caught (Level 2 does this).
    private static string carriedScene;
    private static int carriedRemaining = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCarried() { carriedScene = null; carriedRemaining = -1; }

    private HUDController hud;
    private bool ready;
    private int remaining, maximum;
    private string inventorySignature;
    public HUDController Hud => hud;
    public int RemainingChances => remaining;
    public int MaximumChances => maximum;
    public bool IsGameOver { get; private set; }

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        if (hudPrefab == null) { Debug.LogError("LevelHUDBridge: HUD prefab not assigned."); return; }
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var go = Instantiate(hudPrefab);
        go.name = "HUD";
        hud = go.GetComponent<HUDController>();
        if (hud.preview != null) hud.preview.usePreviewData = false;
        StartCoroutine(Initialise());
    }

    private IEnumerator Initialise()
    {
        yield return null;   // after the HUD's own Start() (blank live state)
        var character = GameSession.selectedCharacter;
        if (character == null && hud.characters != null && hud.characters.Length > 0) character = hud.characters[0];
        hud.UpdateCharacterDisplay(character);
        hud.UpdateLevelName(levelName);
        hud.UpdateObjective(objective);
        maximum = CharacterRules.MaxChances;
        remaining = maximum;
        if (carriedScene == gameObject.scene.path && carriedRemaining > 0) remaining = Mathf.Min(carriedRemaining, maximum);
        carriedScene = null; carriedRemaining = -1;
        hud.UpdateStrikeDisplay(remaining, maximum);
        hud.HideInteractionPrompt();
        ready = true;
        Refresh();
    }

    private void Update() { if (ready) Refresh(); }

    private void Refresh()
    {
        var left = Countdown != null ? Countdown() : null;
        if (left.HasValue) hud.UpdatePartyCountdown(left.Value); else hud.UpdatePartyCountdownUnavailable();

        if (IsTraitAvailable != null)
        {
            bool available = !CharacterRules.HasPranksterTrait || IsTraitAvailable();
            if (shownTrait != available) { shownTrait = available; hud.UpdateTraitState(available); }
        }

        var backpack = PlayerBackpack.Instance;
        if (backpack != null)
        {
            string signature = backpack.Capacity + ":";
            for (int i = 0; i < backpack.Capacity; i++) signature += (int)backpack.GetSlot(i) + ",";
            if (signature != inventorySignature)
            {
                inventorySignature = signature;
                var items = new HUDItemData[backpack.Capacity];
                for (int i = 0; i < items.Length; i++)
                {
                    var type = backpack.GetSlot(i);
                    if (type == SearchItemType.None) continue;
                    var icon = SearchItemDatabase.Instance != null ? SearchItemDatabase.Instance.GetIcon(type) : null;
                    items[i] = new HUDItemData { itemName = SearchItemNames.DisplayName(type), itemIcon = icon != null ? icon.texture : null, quantity = 1 };
                }
                hud.UpdateInventoryDisplay(items, backpack.Capacity, hud.SelectedSlot);
            }
        }

        if (IsPlayerHidden != null)
            hud.SetHidingState(IsPlayerHidden());
        else
            hud.SetHidingState(FindFirstObjectByType<PlayerMovement>() is PlayerMovement player && player.IsHiding);
    }

    public void SetObjective(string text)
    {
        objective = text;
        if (ready) hud.UpdateObjective(text);
    }

    public void Notify(string message, float seconds = 3f)
    {
        if (ready && !string.IsNullOrWhiteSpace(message)) hud.ShowNotification(message, seconds);
    }

    public void PlayDetected() { if (ready) hud.PlayDetectionEffect(); }

    /// <summary>Takes one chance away; opens Game Over when none are left. Returns true on game over.</summary>
    public bool LoseChance()
    {
        if (!ready || maximum <= 0) return false;
        remaining = Mathf.Max(0, remaining - 1);
        hud.UpdateStrikeDisplay(remaining, maximum);
        hud.PlayStrikeLostEffect(remaining);
        if (remaining > 0) return false;
        IsGameOver = true;
        GameOverScreen.OpenFor(gameObject.scene);
        return true;
    }

    /// <summary>Call right before the level reloads itself (not a fresh start): the next load keeps these chances.</summary>
    public void KeepChancesForReload()
    {
        if (!ready || IsGameOver) return;
        carriedScene = gameObject.scene.path;
        carriedRemaining = remaining;
    }
}
