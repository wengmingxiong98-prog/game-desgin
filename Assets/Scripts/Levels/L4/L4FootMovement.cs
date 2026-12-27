using UnityEngine;

/// <summary>Use the foot capsule instead of PlayerMovement's torso-centred overlap test.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public sealed class L4FootMovement : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<PlayerMovement>().UsePhysicsMovement = true;
    }
}
