using System.Collections.Generic;
using UnityEngine;

// A track made of straights and turns, built as ONE smooth U-shaped channel (no joints, no corners).
// In the turns the outer side is raised, and the ball rides up it by itself (higher when faster),
// like a bobsleigh. Add, remove or change segments in the Inspector and it rebuilds instantly.
// The object's position is the start of the track, at the bottom of the channel, heading +Z.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class ChannelPath : MonoBehaviour
{
    [System.Serializable]
    public class Segment
    {
        [Tooltip("Length of this segment, measured along the middle of the channel, in metres.")]
        public float length = 2f;
        [Tooltip("How much this segment turns, in degrees. Positive = right, negative = left, 0 = straight.")]
        public float turn = 0f;
        [Tooltip("Height lost over this segment, in metres. Negative goes up.")]
        public float drop = 0f;

        public Segment() { }
        public Segment(float length, float turn, float drop = 0f) { this.length = length; this.turn = turn; this.drop = drop; }
    }

    public List<Segment> segments = new List<Segment> { new Segment(4f, 0f) };

    [Header("Channel shape (U section)")]
    [Tooltip("Radius of the U-shaped channel. The ball is 0.11 m.")]
    public float channelRadius = 0.55f;
    [Tooltip("Side height on straights, in degrees. 90 = vertical side.")]
    [Range(30f, 120f)] public float straightSide = 90f;
    [Tooltip("Side height on the OUTSIDE of turns, in degrees. Above 90 curls over the ball.")]
    [Range(30f, 135f)] public float turnOuterSide = 120f;
    [Tooltip("Side height on the INSIDE of turns, in degrees.")]
    [Range(20f, 120f)] public float turnInnerSide = 80f;
    [Tooltip("Distance over which the side heights change smoothly between straights and turns, in metres.")]
    public float sideTransition = 1f;
    public float thickness = 0.05f;

    [Header("Pin deck")]
    [Tooltip("The pin deck object. It is moved to the end of the track automatically whenever the track changes.")]
    public Transform pinDeck;
    [Tooltip("How far the end of the track runs onto the pin deck (the deck sits 1 mm lower, so the ball rolls off smoothly).")]
    public float deckOverlap = 0.3f;

    [Tooltip("Distance between mesh points along the track. Smaller = smoother.")]
    [Range(0.02f, 0.3f)] public float step = 0.05f;
    [Range(8, 64)] public int profilePoints = 24;

    [System.NonSerialized] Mesh mesh;

    // Filled by Rebuild
    Vector3 exitPos = Vector3.zero;
    Vector3 exitFwd = Vector3.forward;

    public Vector3 ExitLocal { get { Rebuild(false); return exitPos; } }
    public Vector3 ExitForward { get { Rebuild(false); return exitFwd; } }

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    static TrackMesh.Frame MakeFrame(Vector3 pos, Vector3 fwd)
    {
        var f = new TrackMesh.Frame();
        f.pos = pos;
        f.fwd = fwd.normalized;
        f.right = Vector3.Cross(Vector3.up, f.fwd).normalized;
        f.up = Vector3.Cross(f.fwd, f.right);
        return f;
    }

    public void Rebuild() => Rebuild(true);

    void Rebuild(bool makeMesh)
    {
        if (segments == null || segments.Count == 0) return;

        var frames = new List<TrackMesh.Frame>();
        var dist = new List<float>();
        var bend = new List<float>();   // +1 turning right, -1 turning left, 0 straight
        Vector3 p = Vector3.zero;
        float heading = 0f;              // radians, 0 = +Z, positive = right
        float travelled = 0f;
        float ds = Mathf.Max(0.02f, step);

        frames.Add(MakeFrame(p, Vector3.forward));
        dist.Add(0f);
        bend.Add(segments[0].turn > 0.01f ? 1f : segments[0].turn < -0.01f ? -1f : 0f);

        foreach (var seg in segments)
        {
            float L = Mathf.Max(0.05f, seg.length);
            int n = Mathf.Max(1, Mathf.CeilToInt(L / ds));
            float turnRad = seg.turn * Mathf.Deg2Rad;
            float b = seg.turn > 0.01f ? 1f : seg.turn < -0.01f ? -1f : 0f;
            float prevY = 0f;
            for (int i = 1; i <= n; i++)
            {
                float s0 = L * (i - 1) / n, s1 = L * i / n;
                float h0 = heading + turnRad * s0 / L, h1 = heading + turnRad * s1 / L;
                float hm = (h0 + h1) / 2f;
                float y = TrackPath.Height(s1, L, -seg.drop, Mathf.Min(1f, L / 2f));
                p += new Vector3(Mathf.Sin(hm) * (s1 - s0), y - prevY, Mathf.Cos(hm) * (s1 - s0));
                prevY = y;
                float slope = TrackPath.Slope(s1, L, -seg.drop, Mathf.Min(1f, L / 2f));
                frames.Add(MakeFrame(p, new Vector3(Mathf.Sin(h1), slope, Mathf.Cos(h1))));
                dist.Add(travelled + s1);
                bend.Add(b);
            }
            heading += turnRad;
            travelled += L;
        }

        exitPos = p;
        exitFwd = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
        if (!makeMesh) return;

        // Side heights per frame, then smoothed so they change gradually
        int count = frames.Count;
        var left = new float[count];
        var right = new float[count];
        for (int i = 0; i < count; i++)
        {
            if (bend[i] > 0f) { left[i] = turnOuterSide; right[i] = turnInnerSide; }       // turning right, outside is left
            else if (bend[i] < 0f) { left[i] = turnInnerSide; right[i] = turnOuterSide; }  // turning left, outside is right
            else { left[i] = right[i] = straightSide; }
        }
        left = SmoothAlong(left, dist, sideTransition);
        right = SmoothAlong(right, dist, sideTransition);

        float R = channelRadius, t = thickness;
        int m = Mathf.Max(8, profilePoints);
        Vector2[] Profile(int i, float r)
        {
            var pts = new Vector2[m];
            for (int k = 0; k < m; k++)
            {
                float a = Mathf.Lerp(-left[i], right[i], (float)k / (m - 1)) * Mathf.Deg2Rad;
                pts[k] = new Vector2(r * Mathf.Sin(a), R - r * Mathf.Cos(a));
            }
            return pts;
        }

        var tm = new TrackMesh();
        tm.AddProfileSweep(frames, i => Profile(i, R), i => Profile(i, R + t), i => new Vector2(0f, R), TrackMesh.Body, TrackMesh.RollingSurface);
        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));

        MovePinDeck();
    }

    // Average of the values within +-width/2 metres, so steps become smooth ramps.
    static float[] SmoothAlong(float[] v, List<float> dist, float width)
    {
        if (width <= 0.001f) return v;
        var result = new float[v.Length];
        int lo = 0, hi = 0;
        float sum = 0f;
        for (int i = 0; i < v.Length; i++)
        {
            while (hi < v.Length && dist[hi] <= dist[i] + width / 2f) { sum += v[hi]; hi++; }
            while (lo < hi && dist[lo] < dist[i] - width / 2f) { sum -= v[lo]; lo++; }
            result[i] = sum / Mathf.Max(1, hi - lo);
        }
        return result;
    }

    // Keeps the pin deck (and the pin height used for counting) at the end of the track.
    void MovePinDeck()
    {
        if (pinDeck == null || Application.isPlaying) return;
        Vector3 start = transform.TransformPoint(exitPos - exitFwd * deckOverlap) + Vector3.down * 0.001f;
        Quaternion rot = Quaternion.LookRotation(transform.TransformDirection(exitFwd), Vector3.up);
        if ((pinDeck.position - start).sqrMagnitude < 1e-8f && Quaternion.Angle(pinDeck.rotation, rot) < 0.01f) return;

        pinDeck.SetPositionAndRotation(start, rot);
        var settle = pinDeck.GetComponentInChildren<PinSettleDetector>();
        if (settle != null) settle.deckY = start.y;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(pinDeck);
        if (settle != null) UnityEditor.EditorUtility.SetDirty(settle);
        if (!string.IsNullOrEmpty(gameObject.scene.path))
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.08f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(exitPos), 0.08f);
    }
}
