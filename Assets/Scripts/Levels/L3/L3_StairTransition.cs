// SWE 305 House Arrest - Level 3
// Clean 1F <-> GF stair transition for the two-floor L3 map.

using UnityEngine;

namespace HouseArrest.L3
{
    [RequireComponent(typeof(Collider2D))]
    public class L3_StairTransition : MonoBehaviour, IL3_Interactable
    {
        [SerializeField] private string promptLabel = "[E] 走楼梯前往一楼 (GF)";
        [SerializeField] private Transform destinationPoint;
        [SerializeField] private Camera followCamera;

        public void Configure(string label, Transform destination, Camera cam)
        {
            promptLabel = label;
            destinationPoint = destination;
            followCamera = cam;
        }

        public string GetPromptText(L3_CoreBridge bridge) => promptLabel;

        public bool CanInteract(L3_CoreBridge bridge) => destinationPoint != null;

        public void Interact(GameObject interactor, L3_CoreBridge bridge)
        {
            if (interactor == null || destinationPoint == null) return;

            Vector3 delta = destinationPoint.position - interactor.transform.position;
            interactor.transform.position = destinationPoint.position;
            NotifyCinemachineWarp(interactor.transform, delta);

            Camera cam = followCamera != null ? followCamera : Camera.main;
            if (cam != null)
            {
                Vector3 c = cam.transform.position;
                cam.transform.position = new Vector3(destinationPoint.position.x, destinationPoint.position.y, c.z);
            }

            bridge?.Notify($"已切换楼层：{promptLabel.Replace("[E] ", "")}");
        }

        /// <summary>
        /// Notifies any CinemachineCamera in the scene that the follow target teleported,
        /// preventing long damping pans across empty space between 1F and GF.
        /// Uses reflection to avoid hard assembly dependencies.
        /// </summary>
        public static void NotifyCinemachineWarp(Transform target, Vector3 positionDelta)
        {
            if (target == null) return;
            var allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                var mb = allBehaviours[i];
                if (mb == null || mb.GetType().Name != "CinemachineCamera") continue;
                var method = mb.GetType().GetMethod("OnTargetObjectWarped", new[] { typeof(Transform), typeof(Vector3) });
                method?.Invoke(mb, new object[] { target, positionDelta });
            }
        }
    }
}
