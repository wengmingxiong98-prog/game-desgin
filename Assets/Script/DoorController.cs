using UnityEngine;

public class DoorController : MonoBehaviour
{
    [Header("开关状态贴图")]
    public Sprite closedSprite;       // 关门贴图
    public Sprite openSprite;         // 开门贴图

    [Header("碰撞体与状态")]
    public Collider2D solidCollider;  // 物理阻挡碰撞体（不勾选 Is Trigger）
    public bool isOpen = false;       // 当前是否开启
    public bool isLocked = false;     // 是否上锁
    public string requiredItem = "";  // 开锁所需道具名称（如 Lockpick）

    [Header("可选：交互提示 UI")]
    public GameObject promptUI;       // 门前提示图标或文字对象（可留空）

    private SpriteRenderer sr;
    private bool playerInRange = false;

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
        if (playerInRange && Input.GetKeyDown(KeyCode.E))
        {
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

    public void TryToggleDoor()
    {
        if (isLocked)
        {
            // TODO: 后续接入背包/道具检查后将 isLocked 设为 false
            Debug.Log($"门已上锁，需要道具：{requiredItem}");
            return;
        }

        isOpen = !isOpen;
        ApplyDoorState();
    }

    public void ApplyDoorState()
    {
        if (sr != null)
        {
            sr.sprite = isOpen ? openSprite : closedSprite;
        }

        if (solidCollider != null)
        {
            solidCollider.enabled = !isOpen;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = true;
            if (promptUI != null)
            {
                promptUI.SetActive(true);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = false;
            if (promptUI != null)
            {
                promptUI.SetActive(false);
            }
        }
    }
}