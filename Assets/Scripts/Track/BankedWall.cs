using System.Collections.Generic;
using UnityEngine;

// A curved wall tilted like a skatepark bank. The ball lands on it, rides around the curve
// and gets thrown back out in a new direction.
//
// Headings are in degrees, 0 = straight down the lane, positive = to the right.
// If Entry Heading is bigger than Exit Heading the wall bulges to the right (ball turns left).
// If Entry Heading is smaller than Exit Heading the wall bulges to the left (ball turns right).
//
// The object's position is the bottom inner edge of the wall where it starts.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class BankedWall : MonoBehaviour
{
    [Tooltip("Direction the curve points when the ball arrives, degrees. Positive = to the right.")]
    public float entryHeading = 30f;
    [Tooltip("Direction the curve points when the ball leaves, degrees. Positive = to the right.")]
    public float exitHeading = -35f;
    [Tooltip("Radius of the curve, measured at the bottom edge. Bigger = gentler curve, and the ball needs more speed to ride high.")]
    public float radius = 2.5f;
    [Tooltip("Tilt of the riding surface. 0 = flat floor, 90 = vertical wall.")]
    [Range(10f, 80f)] public float bankAngle = 45f;
    [Tooltip("Width of the riding surface, measured along the slope.")]
    public float surfaceWidth = 1f;
    public float thickness = 0.08f;
    [Tooltip("How much lower the end of the wall is than the start.")]
    public float drop = 0.1f;
    [Range(4, 80)] public int segments = 30;

    [System.NonSerialized] Mesh mesh;

    int Side => entryHeading >= exitHeading ? 1 : -1; // 1 = bulges right, -1 = bulges left

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    // Direction pointing away from the centre of the curve at a given heading.
    Vector3 Outward(float headingDeg)
    {
        float r = headingDeg * Mathf.Deg2Rad;
        return Side * new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
    }

    static Vector3 Dir(float headingDeg)
    {
        float r = headingDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
    }

    // Bottom inner edge of the wall at fraction t (0 = start, 1 = end), in local space.
    public Vector3 EdgePoint(float t)
    {
        float h = Mathf.Lerp(entryHeading, exitHeading, t);
        return radius * (Outward(h) - Outward(entryHeading)) + Vector3.down * drop * t;
    }

    public void Rebuild()
    {
        int n = Mathf.Max(2, segments);
        float arc = radius * Mathf.Abs(exitHeading - entryHeading) * Mathf.Deg2Rad;
        float b = bankAngle * Mathf.Deg2Rad;

        var frames = new List<TrackMesh.Frame>();
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            float h = Mathf.Lerp(entryHeading, exitHeading, t);
            Vector3 o = Outward(h);
            var f = new TrackMesh.Frame();
            f.pos = EdgePoint(t);
            f.fwd = (Dir(h) + Vector3.down * (arc > 0.01f ? drop / arc : 0f)).normalized;
            f.right = Mathf.Cos(b) * o + Mathf.Sin(b) * Vector3.up;  // up the slope, away from the centre
            f.up = -Mathf.Sin(b) * o + Mathf.Cos(b) * Vector3.up;    // riding surface faces up and inward
            frames.Add(f);
        }

        var tm = new TrackMesh();
        tm.AddSweep(frames, 0f, surfaceWidth, -thickness, 0f, TrackMesh.Body);   // a wall: all white plastic
        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));
    }

    void OnDrawGizmosSelected()
    {
        // Arrows showing the entry and exit directions
        Vector3 a = transform.TransformPoint(EdgePoint(0f));
        Vector3 z = transform.TransformPoint(EdgePoint(1f));
        Gizmos.color = Color.green;
        Gizmos.DrawLine(a, a + transform.TransformDirection(Dir(entryHeading)) * 0.8f);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(z, z + transform.TransformDirection(Dir(exitHeading)) * 0.8f);
    }
}
