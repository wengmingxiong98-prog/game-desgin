using System.Collections;
using UnityEngine;

public sealed class L2WoodenGate : MonoBehaviour
{
    public Transform hinge;
    public BoxCollider2D barrier;
    public IEnumerator SwingOpen()
    {
        const float duration = .85f;
        DoorOpeningAudio.Play(transform.position);
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            hinge.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, -84, t / duration), 0);
            yield return null;
        }
        hinge.localRotation = Quaternion.Euler(0, -84, 0);
        barrier.enabled = false;
        yield return new WaitForSeconds(.25f);
    }
}
