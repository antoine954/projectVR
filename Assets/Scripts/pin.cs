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