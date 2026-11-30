using UnityEngine;

// Invisible helper zone that gently steers the ball back to the middle of the lane and removes
// its sideways motion and sideways spin, so it reaches the pins straight.
// Put it on an object with a Box Collider set to "Is Trigger". The lane runs along the object's
// blue (Z) axis, and the middle of the lane is where the object is (sideways).
// Pins are ignored, only the ball is affected.
[RequireComponent(typeof(BoxCollider))]
public class LaneGuide : MonoBehaviour
{
    [Tooltip("How quickly the ball is pulled back to the middle. Higher = straighter sooner, but more noticeable.")]
    [Range(0f, 20f)] public float strength = 8f;
    [Tooltip("How quickly sideways spin is removed (spin that would make the ball curve).")]
    [Range(0f, 30f)] public float spinDamping = 10f;
    [Tooltip("Sideways position the ball is guided to, in metres from the middle. Negative = left.")]
    public float targetOffset = 0f;

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void OnTriggerStay(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;
        if (rb.GetComponentInParent<Pin>() != null) return;   // leave the pins alone

        float dt = Time.fixedDeltaTime;
        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        // Sideways distance from the target line, and sideways speed
        float x = Vector3.Dot(rb.position - transform.position, right) - targetOffset;
        float vx = Vector3.Dot(rb.linearVelocity, right);

        // Critically damped spring: brings the ball to the line without swinging past it
        float w = strength;
        rb.AddForce(right * (-w * w * x - 2f * w * vx), ForceMode.Acceleration);

        // Remove spin around the direction of travel (that spin makes a rolling ball curve)
        float spin = Vector3.Dot(rb.angularVelocity, fwd);
        rb.angularVelocity -= fwd * spin * (1f - Mathf.Exp(-spinDamping * dt));
    }

    void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.15f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
