using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class L2RoutePoint : MonoBehaviour
{
    // Append new actions at the end only: scenes store these as numbers.
    public enum Action { Hanger, Screwdriver, Craft, Stairs, FrontDoor, Exit, Bedsheet, StudyWindow, Snack, BackDoor, YardExit, YardKey }

    [SerializeField] private Action action;
    [SerializeField] private Transform landing;
    [SerializeField] private DoorController door;
    [SerializeField] private GameObject stateVisual;

    public Action Kind => action;
    public Transform Landing => landing;
    public DoorController Door => door;
    public GameObject StateVisual => stateVisual;

    public bool IsInRange(Collider2D player)
    {
        return isActiveAndEnabled && GetComponent<CircleCollider2D>().Distance(player).isOverlapped;
    }
}
