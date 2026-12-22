using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class DoorController : MonoBehaviour
{
    [Header("开关状态贴图")]
    public Sprite closedSprite;       // 关门贴图
    public Sprite openSprite;         // 开门贴图

    [Header("碰撞体与状态")]
    public Collider2D solidCollider;  // 物理阻挡碰撞体（不勾选 Is Trigger）
    public bool isOpen = false;       // 当前是否开启
    public bool isLocked = false;     // 是否上锁
    public bool interactionHandledExternally;
    public string requiredItem = "";  // 开锁所需道具名称（如 Lockpick）
    [Tooltip("只锁玩家：玩家第一次要消耗一个简易开锁器才能打开，之后随意开关。NPC 不受影响。")]
    public bool needsLockpick;

    [Header("可选：交互提示 UI")]
    public GameObject promptUI;       // 门前提示图标或文字对象（可留空）

    [SerializeField] private SpriteRenderer compactOpenVisual;
    [SerializeField] private SpriteRenderer fittedClosedVisual;

    private SpriteRenderer sr;
    private bool playerInRange = false;
    private readonly HashSet<Collider2D> nearbyPlayers = new HashSet<Collider2D>();

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        if (promptUI != null)
        {
            promptUI.SetActive(false);
        }
        ApplyDoorState();
    }

    void Update()
    {
        nearbyPlayers.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        playerInRange = false;
        foreach (var c in nearbyPlayers)
        {
            var movement = c.GetComponentInParent<PlayerMovement>();
            if (movement != null ? movement.isActiveAndEnabled : c.CompareTag("Player"))
                playerInRange = true;
        }
        if (promptUI != null) promptUI.SetActive(playerInRange);
        if (!interactionHandledExternally && playerInRange &&
            !SearchContainerUI.IsOpen && !CraftingUI.IsOpen && !SearchUIState.InteractionBlocked &&
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            PlayerMovement nearbyMovement = null;
            foreach (var c in nearbyPlayers)
            {
                if (c != null) nearbyMovement = c.GetComponentInParent<PlayerMovement>();
                if (nearbyMovement != null) break;
            }
            if (nearbyMovement != null) nearbyMovement.PlayInteract();
            TryToggleDoor();
        }
    }

    // 在 Unity 编辑器中修改 Inspector 属性（如勾选/取消 Is Open）时立即刷新
    void OnValidate()
    {
        if (sr == null)
        {
            sr = GetComponent<SpriteRenderer>();
        }
        ApplyDoorState();
    }

    // These rooms belong to the next level even when the same door prefab is reused.
    public bool UnavailableInLevel2 => gameObject.scene.name == "L2_House" &&
        (name == "Garage_Door" || name.StartsWith("Door_ParentsRoom") || name.StartsWith("Door_AliceRoom"));

    public void TryToggleDoor()
    {
        if (UnavailableInLevel2) return;
        if (!GameTestMode.AllConditionsTrue)
        {
            if (needsLockpick) return;   // the player's E handler consumes a Lockpick first and clears this
            if (isLocked)
            {
                // TODO: 后续接入背包/道具检查后将 isLocked 设为 false
                Debug.Log($"Door locked. Requires: {requiredItem}");
                return;
            }
        }

        SetOpen(!isOpen);
    }

    public void SetOpen(bool open)
    {
        bool changed = open != isOpen;
        isOpen = open;
        ApplyDoorState();
        if (changed) DoorOpeningAudio.Play(transform.position);
    }

    public void ApplyDoorState()
    {
        ApplyDoorVisual(isOpen);
        if (solidCollider != null) solidCollider.enabled = !isOpen;
    }

    internal void ApplyDoorVisual(bool open)
    {
        if (sr != null)
        {
            sr.sprite = open ? openSprite : closedSprite;
            if (fittedClosedVisual != null || compactOpenVisual != null)
                sr.enabled = open ? compactOpenVisual == null : fittedClosedVisual == null;
            if (compactOpenVisual != null) compactOpenVisual.enabled = open;
            if (fittedClosedVisual != null) fittedClosedVisual.enabled = !open;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null || other.CompareTag("Player"))
        {
            nearbyPlayers.Add(other);
            playerInRange = true;
            if (promptUI != null)
            {
                promptUI.SetActive(true);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null || other.CompareTag("Player"))
        {
            nearbyPlayers.Remove(other);
            playerInRange = nearbyPlayers.Count > 0;
            if (promptUI != null)
            {
                promptUI.SetActive(false);
            }
        }
    }
}