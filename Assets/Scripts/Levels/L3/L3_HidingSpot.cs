// SWE 305 House Arrest - Level 3
// Hiding Spot (Beds, Wardrobes, Shelves marked 'H' on the L3 map).

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_HidingSpot : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private string spotName = "Hiding Spot";

        internal Wardrobe AnimatedWardrobe { get; private set; }

        private void Awake()
        {
            AnimatedWardrobe = GetComponent<Wardrobe>();
            if (AnimatedWardrobe != null)
            {
                AnimatedWardrobe.UsesExternalInput = true;
                AnimatedWardrobe.enabled = true;
            }
            foreach (var collider in GetComponents<Collider2D>())
            {
                if (collider.isTrigger) collider.enabled = true;
            }
        }

        public void Configure(string displayName)
        {
            spotName = displayName;
        }

        public string GetPromptText(L3_CoreBridge bridge) => $"[F] Hide: {spotName}";

        public bool CanInteract(L3_CoreBridge bridge) => true;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (interactor == null) return;
            if (AnimatedWardrobe != null)
            {
                AnimatedWardrobe.TryInteract(interactor.GetComponent<PlayerMovement>());
                return;
            }
            var agent = interactor.GetComponent<L3_PlayerAgent>();
            if (agent != null)
            {
                agent.ToggleHide(transform.position, spotName, bridge);
                return;
            }

            var player = interactor.GetComponent<L3_WhiteboxPlayer>();
            if (player != null)
            {
                player.ToggleHide(transform.position, spotName, bridge);
            }
        }
    }
}
