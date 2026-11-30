using UnityEngine;

public class Pin : MonoBehaviour
{
    public float tiltLimit = 45f;
    Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = new Vector3(0, -0.08f, 0);
    }

    void Start()
    {
        // Start asleep: a sleeping body ignores tiny contact jitter with the lane
        // and only wakes up when something moving (ball or another pin) touches it.
        if (rb.isKinematic) return; // being placed by the magic pinsetter
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();
    }

    public bool IsDown(float deckY)
    {
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        return tilt > tiltLimit || transform.position.y < deckY - 0.1f;
    }

    public bool IsStill()
    {
        return rb.linearVelocity.sqrMagnitude < 0.0025f
            && rb.angularVelocity.sqrMagnitude < 0.0025f;
    }
}