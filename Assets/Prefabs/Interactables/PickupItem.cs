using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CircleCollider2D))]
public sealed class PickupItem : MonoBehaviour
{
    // Values match the team's shared item IDs.
    public enum Kind
    {
        Bedsheet = 2,
        BedsheetRope = 4,
        Cake = 15,
        PremiumSausage = 18
    }

    [SerializeField] private Kind item;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Transform interactPoint;

    private bool collecting;

    public Kind Item => item;
    public Sprite Icon => visual.sprite;
    public Vector3 InteractionPosition => interactPoint.position;

    public bool TryCollect(Func<Kind, bool> tryAddToInventory)
    {
        if (!isActiveAndEnabled || collecting || tryAddToInventory == null)
            return false;

        collecting = true;
        try
        {
            if (!tryAddToInventory(item))
                return false;

            gameObject.SetActive(false);
            return true;
        }
        finally
        {
            collecting = false;
        }
    }
}
