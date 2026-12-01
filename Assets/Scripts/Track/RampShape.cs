using System.Collections.Generic;
using UnityEngine;

// A ramp you can tune live in the Inspector. Used for the jump kicker and the landing ramp.
// The slope changes smoothly from Start Angle to End Angle over the length.
// The object's position is the start of the ramp, on the floor surface, in the middle of the lane.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class RampShape : MonoBehaviour
{
    public float length = 3f;
    [Tooltip("Slope at the start, in degrees. Positive goes up, negative goes down.")]
    public float startAngle = 0f;
    [Tooltip("Slope at the end, in degrees. Positive goes up, negative goes down.")]
    public float endAngle = 20f;
    [Tooltip("Lane width at the start, in metres.")]
    public float startWidth = 1.05f;
    [Tooltip("Lane width at the end, in metres.")]
    public float endWidth = 1.05f;
    [Tooltip("Side wall height. 0 removes the walls.")]
    public float wallHeight = 0.3f;
    [Range(4, 80)] public int segments = 30;

    [System.NonSerialized] Mesh mesh;

    // Height gained (or lost if negative) from start to end.
    public float Rise => length * (Tan(startAngle) + Tan(endAngle)) / 2f;

    static float Tan(float deg) => Mathf.Tan(deg * Mathf.Deg2Rad);

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    public void Rebuild()
    {
        float s0 = Tan(startAngle), s1 = Tan(endAngle);
        float L = Mathf.Max(0.1f, length);
        int n = Mathf.Max(2, segments);

        var frames = new List<TrackMesh.Frame>();
        var halfWidth = new float[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            float z = L * t;
            float y = s0 * z + (s1 - s0) * z * z / (2f * L);
            float slope = s0 + (s1 - s0) * t;
            var f = new TrackMesh.Frame();
            f.pos = new Vector3(0f, y, z);
            f.fwd = new Vector3(0f, slope, 1f).normalized;
            f.right = Vector3.right;
            f.up = Vector3.Cross(f.fwd, f.right);
            frames.Add(f);
            halfWidth[i] = Mathf.Lerp(startWidth, endWidth, t) / 2f;
        }

        var tm = new TrackMesh();
        tm.AddSweep(frames, i => new Vector4(-halfWidth[i], halfWidth[i], -0.1f, 0f), TrackMesh.Body, TrackMesh.RollingSurface);
        if (wallHeight > 0f)
        {
            tm.AddSweep(frames, i => new Vector4(-halfWidth[i] - 0.05f, -halfWidth[i], 0f, wallHeight), TrackMesh.Body);
            tm.AddSweep(frames, i => new Vector4(halfWidth[i], halfWidth[i] + 0.05f, 0f, wallHeight), TrackMesh.Body);
        }
        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.08f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(new Vector3(0f, Rise, length)), 0.08f);
    }
}
