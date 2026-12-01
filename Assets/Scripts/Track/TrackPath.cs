using System.Collections.Generic;
using UnityEngine;

// A whole straight-line track (flats and ramps) built as ONE continuous surface.
// No joints means no hidden edges for a fast ball to hit.
// Add, remove or change sections in the Inspector and the track rebuilds instantly.
// The object's position is the start of the track, on the floor surface, in the middle of the lane.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class TrackPath : MonoBehaviour
{
    [System.Serializable]
    public class Section
    {
        [Tooltip("Length of this section along the lane, in metres.")]
        public float length = 2f;
        [Tooltip("Height gained over this section. Positive = ramp up, negative = ramp down, 0 = flat.")]
        public float rise = 0f;
        [Tooltip("Length of the rounded part at each end of a ramp. Longer = gentler bends " +
                 "(the ball is less likely to take off at the top of a down ramp), but a steeper middle.")]
        public float blend = 0.8f;
        [Tooltip("Lane width at the END of this section. The width changes smoothly over the section. " +
                 "0 = keep the width the previous section ended with.")]
        public float endWidth = 0f;

        public Section() { }
        public Section(float length, float rise, float blend = 0.8f, float endWidth = 0f)
        { this.length = length; this.rise = rise; this.blend = blend; this.endWidth = endWidth; }
    }

    public List<Section> sections = new List<Section> { new Section(6f, 0f) };
    [Tooltip("Width between the side walls at the start. The lane is 1.05 m. Sections can change it (End Width).")]
    public float width = 1.05f;
    [Tooltip("Height of the side walls.")]
    public float wallHeight = 0.3f;
    [Tooltip("Build the wall on the left side.")]
    public bool leftWall = true;
    [Tooltip("Build the wall on the right side.")]
    public bool rightWall = true;
    [Tooltip("Distance between mesh points along the track. Smaller = smoother curves.")]
    [Range(0.02f, 0.5f)] public float step = 0.05f;

    [System.NonSerialized] Mesh mesh;

    // End of the whole track, in local space.
    public Vector3 EndLocal
    {
        get
        {
            float z = 0f, y = 0f;
            foreach (var s in sections) { z += Mathf.Max(0.01f, s.length); y += s.rise; }
            return new Vector3(0f, y, z);
        }
    }

    // Start of a section, in local space (for placing things like the pin rack).
    public Vector3 SectionStartLocal(int index)
    {
        float z = 0f, y = 0f;
        for (int i = 0; i < index && i < sections.Count; i++) { z += Mathf.Max(0.01f, sections[i].length); y += sections[i].rise; }
        return new Vector3(0f, y, z);
    }

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    public void Rebuild()
    {
        if (sections == null || sections.Count == 0) return;

        var frames = new List<TrackMesh.Frame>();
        var half = new List<float>();   // half width at each frame
        float z0 = 0f, y0 = 0f, w0 = width;
        for (int si = 0; si < sections.Count; si++)
        {
            var s = sections[si];
            float L = Mathf.Max(0.01f, s.length);
            float w1 = s.endWidth > 0.001f ? s.endWidth : w0;
            int n = Mathf.Max(1, Mathf.CeilToInt(L / Mathf.Max(0.02f, step)));
            if (Mathf.Abs(s.rise) < 0.0001f) n = 1; // flat sections only need their two ends

            for (int i = (si == 0 ? 0 : 1); i <= n; i++) // skip the first point after section 0, it equals the previous end
            {
                float z = L * i / n;
                var f = new TrackMesh.Frame();
                f.pos = new Vector3(0f, y0 + Height(z, L, s.rise, s.blend), z0 + z);
                f.fwd = new Vector3(0f, Slope(z, L, s.rise, s.blend), 1f).normalized;
                f.right = Vector3.right;
                f.up = Vector3.Cross(f.fwd, f.right);
                frames.Add(f);
                half.Add(Mathf.Lerp(w0, w1, (float)i / n) / 2f);
            }
            z0 += L;
            y0 += s.rise;
            w0 = w1;
        }

        var tm = new TrackMesh();
        tm.AddSweep(frames, i => new Vector4(-half[i], half[i], -0.1f, 0f), TrackMesh.Body, TrackMesh.RollingSurface);   // floor
        if (leftWall) tm.AddSweep(frames, i => new Vector4(-half[i] - 0.05f, -half[i], 0f, wallHeight), TrackMesh.Body);   // left wall
        if (rightWall) tm.AddSweep(frames, i => new Vector4(half[i], half[i] + 0.05f, 0f, wallHeight), TrackMesh.Body);    // right wall
        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));
    }

    // Ramp profile. Straight slope in the middle, rounded at both ends so it starts and ends flat.
    public static float Height(float z, float L, float H, float b)
    {
        if (Mathf.Abs(H) < 0.0001f) return 0f;
        b = Mathf.Clamp(b, 0.01f, L / 2f);
        float k = H / (L - b);
        if (z < b) return k * z * z / (2f * b);
        if (z > L - b) { float r = L - z; return H - k * r * r / (2f * b); }
        return k * b / 2f + k * (z - b);
    }

    public static float Slope(float z, float L, float H, float b)
    {
        if (Mathf.Abs(H) < 0.0001f) return 0f;
        b = Mathf.Clamp(b, 0.01f, L / 2f);
        float k = H / (L - b);
        if (z < b) return k * z / b;
        if (z > L - b) return k * (L - z) / b;
        return k;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.08f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(EndLocal), 0.08f);
    }
}
