using UnityEngine;

// At runtime, cuts the floor under the pins into: fixed front part, two sliding doors
// (left / right) under the pin triangle, fixed back part. The doors slide sideways
// under the walls so the pins fall through the hole.
// The scene is not modified: the original floor is only hidden while playing.
public class PinDeckTrapdoor : MonoBehaviour
{
    [Tooltip("Floor margin kept in front of the head pin (m).")]
    public float frontMargin = 0.3f;
    [Tooltip("Depth of the pin triangle (m), from the head pin to the back row.")]
    public float triangleDepth = 0.8f;
    [Tooltip("Floor margin behind the back row (m).")]
    public float backMargin = 0.35f;

    public bool Ready { get; private set; }

    Rigidbody doorLeft, doorRight;
    Vector3 leftClosed, rightClosed, leftOpen, rightOpen;

    public void Setup()
    {
        if (Ready) return;

        // Find the floor right under the rack.
        BoxCollider floor = null;
        foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * 0.1f, Vector3.down, 1f,
                     ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<Pin>() != null) continue;
            if (hit.collider is BoxCollider box && box.GetComponent<MeshRenderer>() != null) { floor = box; break; }
        }
        if (floor == null)
        {
            Debug.LogWarning("PinDeckTrapdoor: no box floor found under the PinRack, trapdoor disabled.");
            return;
        }

        Transform f = floor.transform;
        Vector3 fwd = transform.forward;
        // Zone of the trapdoor along the floor's local z, in cube units (-0.5 .. 0.5).
        float za = f.InverseTransformPoint(transform.position - fwd * frontMargin).z;
        float zb = f.InverseTransformPoint(transform.position + fwd * (triangleDepth + backMargin)).z;
        float z0 = Mathf.Clamp(Mathf.Min(za, zb), -0.5f, 0.5f);
        float z1 = Mathf.Clamp(Mathf.Max(za, zb), -0.5f, 0.5f);
        if (z1 - z0 < 0.01f) return;

        if (z0 > -0.5f + 0.001f) Piece(f, "Floor_Front", -0.5f, 0.5f, -0.5f, z0);
        if (z1 < 0.5f - 0.001f) Piece(f, "Floor_Back", -0.5f, 0.5f, z1, 0.5f);
        doorLeft = Piece(f, "Trapdoor_Left", -0.5f, 0f, z0, z1).gameObject.AddComponent<Rigidbody>();
        doorRight = Piece(f, "Trapdoor_Right", 0f, 0.5f, z0, z1).gameObject.AddComponent<Rigidbody>();
        foreach (var rb in new[] { doorLeft, doorRight })
        {
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        Vector3 slide = f.TransformVector(new Vector3(0.5f, 0f, 0f));
        leftClosed = doorLeft.position;
        rightClosed = doorRight.position;
        leftOpen = leftClosed - slide;
        rightOpen = rightClosed + slide;

        // Hide the original floor (only at runtime).
        floor.enabled = false;
        floor.GetComponent<MeshRenderer>().enabled = false;
        Ready = true;
    }

    // Clone of the floor covering the given region of its local cube (-0.5 .. 0.5).
    static Transform Piece(Transform f, string name, float xa, float xb, float za, float zb)
    {
        var go = Instantiate(f.gameObject, f.parent);
        go.name = name;
        var t = go.transform;
        Vector3 worldCenter = f.TransformPoint(new Vector3((xa + xb) * 0.5f, 0f, (za + zb) * 0.5f));
        t.position = worldCenter;
        t.rotation = f.rotation;
        Vector3 s = f.localScale;
        t.localScale = new Vector3(s.x * (xb - xa), s.y, s.z * (zb - za));
        return t;
    }

    // 0 = closed, 1 = fully open. Call from FixedUpdate-timed loops.
    public void SetOpen(float amount)
    {
        if (!Ready) return;
        doorLeft.MovePosition(Vector3.Lerp(leftClosed, leftOpen, amount));
        doorRight.MovePosition(Vector3.Lerp(rightClosed, rightOpen, amount));
    }
}
