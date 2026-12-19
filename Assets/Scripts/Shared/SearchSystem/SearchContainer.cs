using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A searchable container for the L1 loot UI.
/// Single-section mode keeps the original wardrobe behaviour (4 slots, optional 4 hangers).
/// Multi-section mode supports objects such as the bed: 4-slot Bed section + Safe Box
/// section (2 slots, or 3 for Nina's trait).
/// </summary>
public sealed class SearchContainer : MonoBehaviour
{
    public const int SlotCount = 4;

    [Serializable]
    public sealed class Section
    {
        public string name = "容器";
        public SearchItemType[] slots = new SearchItemType[SlotCount];
        public bool initializeWithHangers;
        [Tooltip("Safe Box trait: gets +1 slot when Nina is selected.")]
        public bool expandForNina;
    }

    [SerializeField] private string containerName = "衣柜";
    [SerializeField] private SearchItemType[] slots = new SearchItemType[SlotCount];
    [SerializeField] private bool initializeWithHangers = true;
    [SerializeField] private Transform interactPoint;
    [SerializeField, Min(0.1f)] private float interactRange = 2.2f;

    [Header("Multiple Sections (e.g., Bed + Safe Box)")]
    [Tooltip("Leave empty for the original single-section container behaviour.")]
    [SerializeField] private Section[] sections = new Section[0];

    private int[] sectionBaseCapacities;
    private bool sectionsPrepared;
    private bool legacyInitialized;
    private AlexMovement nearbyPlayer;
    private PlayerBackpack nearbyInventory;

    public bool UsesSections => sections != null && sections.Length > 0;
    public int SectionCount => UsesSections ? sections.Length : 1;
    internal Vector2 InteractionPoint => interactPoint != null ? interactPoint.position : transform.position;
    internal float InteractionRange => interactRange;

    public string ContainerName
    {
        get
        {
            if (!string.IsNullOrEmpty(containerName)) return containerName;
            return UsesSections && sections[0] != null ? sections[0].name : "容器";
        }
    }

    // ---- Legacy single-section accessors (section 0) ----
    public int Capacity => GetSectionCapacity(0);
    public bool IsFull => IsSectionFull(0);
    public int UsedSlots => GetSectionUsedSlots(0);
    public SearchItemType GetSlot(int index) => GetSlot(0, index);
    public bool TryAddItem(SearchItemType type) => TryAddItem(0, type);
    public bool TryAddItemAt(int index, SearchItemType type) => TryAddItemAt(0, index, type);
    public bool TryRemoveAt(int index, out SearchItemType removed) => TryRemoveAt(0, index, out removed);

    private void Awake()
    {
        if (interactPoint == null)
            interactPoint = transform.Find("InteractPoint");
        PrepareSections();
    }

    private void OnValidate()
    {
        sectionsPrepared = false;
        sectionBaseCapacities = null;
        legacyInitialized = false;
    }

    /// <summary>Re-applies Nina's Safe Box +1 slot after the selected character changes.</summary>
    public void RefreshForSelectedCharacter()
    {
        if (!sectionsPrepared)
        {
            PrepareSections();
            return;
        }

        if (UsesSections)
        {
            if (sectionBaseCapacities == null || sectionBaseCapacities.Length != sections.Length)
            {
                sectionBaseCapacities = new int[sections.Length];
                for (int s = 0; s < sections.Length; s++)
                    sectionBaseCapacities[s] = sections[s] != null && sections[s].slots != null && sections[s].slots.Length > 0
                        ? sections[s].slots.Length
                        : SlotCount;
            }

            for (int s = 0; s < sections.Length; s++)
                ResizeSection(s, DesiredSectionCapacity(s));
        }
    }

    private void EnsurePrepared()
    {
        if (!sectionsPrepared)
            PrepareSections();
    }

    private void PrepareSections()
    {
        if (sectionsPrepared) return;
        sectionsPrepared = true;

        if (UsesSections)
        {
            sectionBaseCapacities = new int[sections.Length];
            for (int s = 0; s < sections.Length; s++)
            {
                if (sections[s] == null)
                    sections[s] = new Section();
                var sec = sections[s];
                if (sec.slots == null || sec.slots.Length == 0)
                    sec.slots = new SearchItemType[SlotCount];
                sectionBaseCapacities[s] = sec.slots.Length;
                ResizeSection(s, DesiredSectionCapacity(s));
            }
            return;
        }

        EnsureLegacySlots();
        if (!legacyInitialized)
        {
            legacyInitialized = true;
            if (initializeWithHangers)
                FillHangersIfEmpty(slots);
        }
    }

    private int DesiredSectionCapacity(int sectionIndex)
    {
        int baseCapacity = sectionBaseCapacities != null && sectionIndex < sectionBaseCapacities.Length
            ? sectionBaseCapacities[sectionIndex]
            : SlotCount;
        var sec = sections != null && sectionIndex < sections.Length ? sections[sectionIndex] : null;
        if (sec != null && sec.expandForNina && CharacterRules.IsNina)
            return baseCapacity + 1;
        return baseCapacity;
    }

    private void ResizeSection(int sectionIndex, int desiredCapacity)
    {
        if (sections == null || sectionIndex < 0 || sectionIndex >= sections.Length || sections[sectionIndex] == null)
            return;
        var sec = sections[sectionIndex];
        if (sec.slots == null || sec.slots.Length != desiredCapacity)
        {
            var resized = new SearchItemType[desiredCapacity];
            if (sec.slots != null)
            {
                int copy = Mathf.Min(sec.slots.Length, desiredCapacity);
                for (int i = 0; i < copy; i++) resized[i] = sec.slots[i];
            }
            sec.slots = resized;
        }
    }

    private void EnsureLegacySlots()
    {
        if (slots == null || slots.Length != SlotCount)
        {
            var resized = new SearchItemType[SlotCount];
            if (slots != null)
            {
                int copy = Mathf.Min(slots.Length, SlotCount);
                for (int i = 0; i < copy; i++) resized[i] = slots[i];
            }
            slots = resized;
        }
    }

    private static void FillHangersIfEmpty(SearchItemType[] target)
    {
        if (target == null || target.Length == 0) return;
        for (int i = 0; i < target.Length; i++)
            if (target[i] != SearchItemType.None) return;
        for (int i = 0; i < target.Length; i++)
            target[i] = SearchItemType.Hanger;
    }

    private SearchItemType[] SectionSlots(int sectionIndex)
    {
        EnsurePrepared();
        if (UsesSections)
        {
            int idx = Mathf.Clamp(sectionIndex, 0, sections.Length - 1);
            return sections[idx] != null ? sections[idx].slots : null;
        }
        EnsureLegacySlots();
        return slots;
    }

    public string GetSectionName(int sectionIndex)
    {
        EnsurePrepared();
        if (UsesSections)
        {
            int idx = Mathf.Clamp(sectionIndex, 0, sections.Length - 1);
            var sec = sections[idx];
            return sec != null && !string.IsNullOrEmpty(sec.name) ? sec.name : "容器";
        }
        return ContainerName;
    }

    public int GetSectionCapacity(int sectionIndex)
    {
        var arr = SectionSlots(sectionIndex);
        return arr != null ? arr.Length : 0;
    }

    public int GetSectionUsedSlots(int sectionIndex)
    {
        var arr = SectionSlots(sectionIndex);
        if (arr == null) return 0;
        int used = 0;
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != SearchItemType.None) used++;
        return used;
    }

    public bool IsSectionFull(int sectionIndex)
    {
        var arr = SectionSlots(sectionIndex);
        return arr == null || GetSectionUsedSlots(sectionIndex) >= arr.Length;
    }

    public SearchItemType GetSlot(int sectionIndex, int index)
    {
        var arr = SectionSlots(sectionIndex);
        if (arr == null || index < 0 || index >= arr.Length) return SearchItemType.None;
        return arr[index];
    }

    public bool TryAddItem(int sectionIndex, SearchItemType type)
    {
        if (type == SearchItemType.None) return false;
        var arr = SectionSlots(sectionIndex);
        if (arr == null) return false;
        for (int i = 0; i < arr.Length; i++)
        {
            if (arr[i] == SearchItemType.None)
            {
                arr[i] = type;
                return true;
            }
        }
        return false;
    }

    public bool TryAddItemAt(int sectionIndex, int index, SearchItemType type)
    {
        if (type == SearchItemType.None) return false;
        var arr = SectionSlots(sectionIndex);
        if (arr == null || index < 0 || index >= arr.Length || arr[index] != SearchItemType.None)
            return false;
        arr[index] = type;
        return true;
    }

    public bool TryRemoveAt(int sectionIndex, int index, out SearchItemType removed)
    {
        removed = SearchItemType.None;
        var arr = SectionSlots(sectionIndex);
        if (arr == null || index < 0 || index >= arr.Length || arr[index] == SearchItemType.None)
            return false;
        removed = arr[index];
        arr[index] = SearchItemType.None;
        return true;
    }

    private void Update()
    {
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
            return;

        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        nearbyInventory = nearbyPlayer.GetComponent<PlayerBackpack>();
        if (nearbyInventory == null) return;

        if (SearchUIState.InteractPressed &&
            !SearchUIState.IsInteractionUsedThisFrame)
        {
            SearchUIState.MarkInteractionUsed();
            SearchContainerUI.Instance.Open(nearbyPlayer, nearbyInventory, this);
        }
    }

    private AlexMovement FindNearbyPlayer()
    {
        var players = UnityEngine.Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;
        if (!SearchUIState.Allows(this)) return null;
        Vector2 point = InteractionPoint;

        for (int i = 0; i < players.Length; i++)
        {
            var player = players[i];
            if (player == null || !player.isActiveAndEnabled || player.IsHiding) continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance <= interactRange * interactRange && distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        return best;
    }

    private void OnGUI()
    {
        GUI.depth = 10;
        GameUIFont.Apply(); if (GetComponent<InteractablePromptEffect>() != null)
            return;
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (nearbyPlayer == null) return;

        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 300f) * 0.5f, Screen.height - 96f, 300f, 38f),
            "E  搜索" + ContainerName, style);
    }
}
