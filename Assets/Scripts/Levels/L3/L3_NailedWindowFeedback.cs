// SWE 305 House Arrest - Level 3
// Countermeasure feedback for nailed-shut ground-floor windows (L2 escape routes blocked).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_NailedWindowFeedback : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private string feedbackMessage = "Dad nailed the window shut! Find another way out.";

        public string GetPromptText(L3_CoreBridge bridge) => "[E] Check nailed window";

        public bool CanInteract(L3_CoreBridge bridge) => true;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            bridge?.Notify(feedbackMessage);
        }
    }
}
