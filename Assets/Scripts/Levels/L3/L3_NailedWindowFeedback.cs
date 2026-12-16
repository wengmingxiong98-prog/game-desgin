// SWE 305 House Arrest - Level 3
// Countermeasure feedback for nailed-shut ground-floor windows (L2 escape routes blocked).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_NailedWindowFeedback : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private string feedbackMessage = "窗户已经被爸爸用木板钉死了！L2 的老路行不通，必须另找出口。";

        public string GetPromptText(L3_CoreBridge bridge) => "[E] 检查被钉死的窗户";

        public bool CanInteract(L3_CoreBridge bridge) => true;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            bridge?.Notify(feedbackMessage);
        }
    }
}
