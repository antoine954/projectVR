using UnityEngine;

// An obstacle that moves on its own and pushes the ball properly when they collide.
//   Slide  moves side to side along its red (X) axis, Distance metres each way
//   Swing  swings like a pendulum around its blue (Z) axis, the object's position is the pivot
//   Spin   turns around its green (Y) axis, like a turnstile or turntable
//   Rock   turns around its green (Y) axis to Rock Angle and back, like a door opening and closing
// Needs a Rigidbody (set to kinematic automatically).
[RequireComponent(typeof(Rigidbody))]
public class MovingObstacle : MonoBehaviour
{
    public enum Mode { Slide, Swing, Spin, Rock }

    public Mode mode = Mode.Slide;
    [Tooltip("Seconds for one full back-and-forth (Slide, Swing).")]
    public float period = 2.5f;
    [Tooltip("Starting point in the cycle, 0 to 1. Use different values to make two obstacles move out of step.")]
    [Range(0f, 1f)] public float phase = 0f;

    [Header("Slide")]
    [Tooltip("How far it slides each way from where it was placed, in metres.")]
    public float distance = 0.275f;

    [Header("Swing")]
    [Tooltip("How far it swings each way, in degrees.")]
    public float swingAngle = 50f;

    [Header("Spin")]
    [Tooltip("Turning speed in degrees per second. Negative turns the other way.")]
    public float spinSpeed = 90f;

    [Header("Rock")]
    [Tooltip("Turns from where it was placed up to this angle and back, around its green (Y) axis, like a door " +
             "opening and closing. It is back in its placed position once per Period.")]
    public float rockAngle = 90f;

    Rigidbody rb;
    Vector3 startPos;
    Quaternion startRot;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        startPos = transform.position;
        startRot = transform.rotation;
    }

    void FixedUpdate()
    {
        float wave = Mathf.Sin(2f * Mathf.PI * (Time.time / Mathf.Max(0.1f, period) + phase));
        switch (mode)
        {
            case Mode.Slide:
                rb.MovePosition(startPos + startRot * Vector3.right * distance * wave);
                break;
            case Mode.Swing:
                rb.MoveRotation(startRot * Quaternion.Euler(0f, 0f, swingAngle * wave));
                break;
            case Mode.Spin:
                rb.MoveRotation(startRot * Quaternion.Euler(0f, spinSpeed * Time.time + phase * 360f, 0f));
                break;
            case Mode.Rock:
                float open = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (Time.time / Mathf.Max(0.1f, period) + phase));
                rb.MoveRotation(startRot * Quaternion.Euler(0f, rockAngle * open, 0f));
                break;
        }
    }

    void OnDrawGizmosSelected()
    {
        if (mode != Mode.Slide) return;
        Vector3 p = Application.isPlaying ? startPos : transform.position;
        Quaternion r = Application.isPlaying ? startRot : transform.rotation;
        Vector3 d = r * Vector3.right * distance;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(p - d, p + d);
        Gizmos.DrawWireSphere(p - d, 0.05f);
        Gizmos.DrawWireSphere(p + d, 0.05f);
    }
}
