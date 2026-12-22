// SWE 305 House Arrest - Level 3
// The unlocked outer yard gate ends the level once the player reaches it.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_YardDoorExit : MonoBehaviour, IL3_Interactable
    {
        [Header("Lock Metadata")]
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private Color priedColor = new Color(0.95f, 0.75f, 0.2f);
        [SerializeField] private Color clearedColor = new Color(0.25f, 0.85f, 0.35f);

        private Color _initialColor = Color.white;

        private void Awake()
        {
            if (visualRenderer == null) visualRenderer = GetComponent<SpriteRenderer>();
            if (visualRenderer != null) _initialColor = visualRenderer.color;
        }

        public void ResetForNewRun()
        {
            if (visualRenderer != null) visualRenderer.color = _initialColor;
        }

        public string GetPromptText(L3_CoreBridge bridge) => "[E] Escape!";

        public bool CanInteract(L3_CoreBridge bridge) => bridge != null && !bridge.IsLevelCleared;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (bridge == null || bridge.IsLevelCleared) return;

            DoorOpeningAudio.Play(transform.position);
            if (visualRenderer != null) visualRenderer.color = clearedColor;
            bridge.Notify("You escaped through the garden gate!");
            var agent = FindFirstObjectByType<L3_PlayerAgent>();
            if (agent != null)
            {
                agent.TriggerInteractAnimation();
                var rb = agent.GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
            bridge.CompleteExit(L3_ExitId.L3_YardDoor);
        }
    }
}
