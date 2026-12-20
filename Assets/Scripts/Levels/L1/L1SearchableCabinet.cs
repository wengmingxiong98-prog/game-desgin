using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// L1 first step: search the bedroom cabinet once to get a Hanger.
/// Uses distance-based proximity and the new Input System; OnGUI is temporary.
/// </summary>
public sealed class L1SearchableCabinet : MonoBehaviour, IResumePart
{
    void IResumePart.Transfer(ResumeRecord d)
    {
        d.Field(nameof(searched), ref searched);
    }

    [SerializeField] private PlayerBackpack inventory;
    [SerializeField, Min(0.1f)] private float interactRange = 2.0f;
    [SerializeField] private bool searched;

    private AlexMovement nearbyPlayer;
    private Transform interactPoint;

    private void Awake()
    {
        if (inventory == null)
            inventory = Object.FindFirstObjectByType<PlayerBackpack>();

        interactPoint = transform.Find("InteractPoint");
    }

    private void Update()
    {
        if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked)
        {
            nearbyPlayer = null;
            return;
        }
        nearbyPlayer = FindNearbyPlayer();
        if (nearbyPlayer == null) return;

        inventory = ResolveInventory(nearbyPlayer);
        if (inventory == null) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            Search();
    }

    private void Search()
    {
        if (searched)
        {
            inventory.ShowMessage("柜子里已经搜过了，没有别的东西。");
            return;
        }

        searched = true;
        inventory.AddHanger();
        inventory.ShowMessage("在柜子里找到了衣架，已放进背包。");
    }

    private PlayerBackpack ResolveInventory(AlexMovement player)
    {
        if (player != null)
        {
            var onPlayer = player.GetComponent<PlayerBackpack>();
            if (onPlayer != null) return onPlayer;
        }

        if (inventory != null) return inventory;
        return Object.FindFirstObjectByType<PlayerBackpack>();
    }

    private AlexMovement FindNearbyPlayer()
    {
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;
        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;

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
        GameUIFont.Apply(); if (SearchContainerUI.IsOpen || CraftingUI.IsOpen || SearchUIState.InteractionBlocked) return;
        if (nearbyPlayer == null || inventory == null) return;

        string text = searched ? "柜子已经搜过了" : "E  搜索柜子";
        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        GUI.Box(new Rect((Screen.width - 280f) * 0.5f, Screen.height - 96f, 280f, 38f), text, style);
    }
}
