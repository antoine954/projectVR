using System.Collections.Generic;
using UnityEngine;

// A vertical loop with an opening at the top, tunable live in the Inspector.
// The ball goes in heading +Z, climbs, flies across the opening upside down,
// lands on the falling part and comes out shifted sideways by Side Offset
// so the track does not hit itself.
//
// Part decides what this object builds.
//   Rising   the straight approach and the climb up to the opening.
//            Its position is the start of the approach.
//   Falling  the landing side after the opening, down to the bottom, plus the straight after it.
//            Its position is the bottom of the loop where the straight after it begins.
//   Full     both halves in one object (older levels).
//
// To line the two halves up, place Falling at (Side Offset, 0, Lead In) relative to Rising,
// and give both the same Radius, Side Offset and Gap Angle. After that you can move each one freely.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class LoopShape : MonoBehaviour
{
    public enum Part { Full, Rising, Falling }

    [Tooltip("Which half of the loop this object builds.")]
    public Part part = Part.Full;

    [Tooltip("Radius of the loop, measured to the floor.")]
    public float radius = 1f;
    [Tooltip("How far to the side the exit is from the entry. Positive = right. Keep it bigger than Inner Width + 0.2.")]
    public float sideOffset = 1.25f;
    [Tooltip("Size of the opening cut out of the top of the loop, in degrees. The ball flies across it upside down.")]
    [Range(0f, 150f)] public float gapAngle = 60f;
    [Tooltip("Height of the side walls.")]
    public float wallHeight = 0.3f;
    public float thickness = 0.05f;
    [Tooltip("How many flat strips a full circle would have. More = smoother ride.")]
    [Range(24, 480)] public int segments = 240;

    [Header("Rising part (before the opening)")]
    [Tooltip("Straight part before the climb starts.")]
    public float leadIn = 0.6f;
    [Tooltip("Width between the side walls of the lane and the rising part. The lane is 1.05 m, the ball is 0.22 m.")]
    public float innerWidth = 1.05f;

    [Header("Falling part (after the opening)")]
    [Tooltip("Width between the side walls of the falling part. Extra width is added on the RIGHT side only, " +
             "away from the approach lane. The straight after it narrows back to Inner Width.")]
    public float fallingWidth = 1.05f;
    [Tooltip("Shape of the top of the falling part, from the opening down to the back of the loop. " +
             "0 = round (circle). Positive = flatter top with a tighter bend lower down. Negative = more pointed top.")]
    [Range(-0.5f, 1f)] public float topFlatness = 0f;
    [Tooltip("Straight part after the loop.")]
    public float leadOut = 1.2f;
    [Tooltip("Width between the side walls at the very end of the straight after the loop, centred on the pins. " +
             "The straight changes smoothly from Falling Width to this. The pin deck is 1.05 m.")]
    public float exitWidth = 1.05f;

    [System.NonSerialized] Mesh mesh;

    // Where the next piece starts, in local space.
    public Vector3 ExitLocal
    {
        get
        {
            switch (part)
            {
                case Part.Falling: return new Vector3(0f, 0f, leadOut);
                case Part.Rising: return LoopPoint(180f - HalfGap);
                default: return new Vector3(sideOffset, 0f, leadIn + leadOut);
            }
        }
    }

    float HalfGap => Mathf.Clamp(gapAngle, 0f, 150f) / 2f;

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    public void Rebuild()
    {
        var tm = new TrackMesh();
        float half = HalfGap;

        // Each half is built as ONE continuous surface (straight + curve together).
        // Separate pieces leave a hidden edge at the joint that the ball can hit and jump on.
        // The loop runs from 0 to 360 degrees, with the top at 180.
        if (part == Part.Full && half < 0.01f)
        {
            var all = new List<TrackMesh.Frame>();
            if (leadIn > 0.001f) all.Add(FlatFrame(Vector3.zero));
            all.AddRange(LoopFrames(0f, 360f, Vector3.zero));
            if (leadOut > 0.001f) all.Add(FlatFrame(new Vector3(sideOffset, 0f, leadIn + leadOut)));
            int count = all.Count;
            AddTrack(tm, all, i => i < count - 1 || leadOut <= 0.001f ? LaneEdges(innerWidth) : CentredEdges(exitWidth));
        }
        else
        {
            if (part != Part.Falling)
            {
                var rising = new List<TrackMesh.Frame>();
                if (leadIn > 0.001f) rising.Add(FlatFrame(Vector3.zero));
                rising.AddRange(LoopFrames(0f, 180f - half, Vector3.zero));
                AddTrack(tm, rising, i => LaneEdges(innerWidth));
            }
            if (part != Part.Rising)
            {
                // The Falling object's origin is the bottom of the loop, so shift everything back to it
                Vector3 shift = part == Part.Falling ? new Vector3(sideOffset, 0f, leadIn) : Vector3.zero;
                var falling = LoopFrames(180f + half, 360f, shift, true);
                int loopCount = falling.Count;
                if (leadOut > 0.001f) falling.Add(FlatFrame(new Vector3(sideOffset, 0f, leadIn + leadOut) - shift));
                AddTrack(tm, falling, i => i < loopCount ? LaneEdges(fallingWidth) : CentredEdges(exitWidth));
            }
        }

        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));
    }

    static TrackMesh.Frame FlatFrame(Vector3 pos)
    {
        var f = new TrackMesh.Frame();
        f.pos = pos;
        f.fwd = Vector3.forward;
        f.right = Vector3.right;
        f.up = Vector3.up;
        return f;
    }

    // Point on the loop floor at an angle (degrees, 0 = entry at the bottom, 180 = top), in Rising/Full space.
    // With 'flatten', the quarter from the top (180) to the back (270) uses a squarer or pointier curve
    // (a superellipse) instead of a circle. It meets the circle at 180 and 270, so the joins stay smooth.
    Vector3 LoopPoint(float deg, bool flatten = false)
    {
        float t = deg / 360f, a = t * Mathf.PI * 2f, s = t * t * (3f - 2f * t);
        float sx = Mathf.Sin(a), cy = Mathf.Cos(a);
        if (flatten && deg > 180f && deg < 270f && Mathf.Abs(topFlatness) > 0.001f)
        {
            float power = topFlatness >= 0f ? 2f + 4f * topFlatness : 2f + topFlatness; // 2 = circle, up to 6 = very flat, down to 1.5 = pointed
            float e = 2f / power;
            sx = Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), e);
            cy = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), e);
        }
        return new Vector3(sideOffset * s, radius * (1f - cy), leadIn + radius * sx);
    }

    // Frames for the part of the loop between two angles, moved back by 'shift'.
    List<TrackMesh.Frame> LoopFrames(float fromDeg, float toDeg, Vector3 shift, bool flatten = false)
    {
        int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Max(24, segments) * (toDeg - fromDeg) / 360f));
        var list = new List<TrackMesh.Frame>();
        for (int i = 0; i <= n; i++)
        {
            float deg = Mathf.Lerp(fromDeg, toDeg, (float)i / n);
            float t = deg / 360f;
            float s = t * t * (3f - 2f * t);

            var f = new TrackMesh.Frame();
            f.pos = LoopPoint(deg, flatten);

            // Direction of travel, measured from the points just before and after
            const float eps = 0.05f;
            f.fwd = (LoopPoint(deg + eps, flatten) - LoopPoint(deg - eps, flatten)).normalized;

            // The floor faces the centre of the loop
            Vector3 centre = new Vector3(sideOffset * s, radius, leadIn);
            Vector3 up = centre - f.pos;
            up -= f.fwd * Vector3.Dot(up, f.fwd);
            f.up = up.normalized;
            f.right = Vector3.Cross(f.up, f.fwd);
            f.pos -= shift;
            list.Add(f);
        }
        return list;
    }

    // Wall positions (left, right) for a width where the left wall stays lined up with the lane
    // and any extra width goes to the right.
    Vector2 LaneEdges(float width) => new Vector2(-innerWidth / 2f, -innerWidth / 2f + width);

    // Wall positions (left, right) for a width centred on the track line (the pins).
    static Vector2 CentredEdges(float width) => new Vector2(-width / 2f, width / 2f);

    // edgesAt(i) = (left, right) positions of the inner side of the walls at frame i.
    // Between two frames the walls move in a straight line, so the exit straight tapers smoothly.
    void AddTrack(TrackMesh tm, List<TrackMesh.Frame> frames, System.Func<int, Vector2> edgesAt)
    {
        float t = thickness;

        tm.AddSweep(frames, i => { var e = edgesAt(i); return new Vector4(e.x - t, e.y + t, -t, 0f); }, TrackMesh.Body, TrackMesh.RollingSurface);   // floor
        tm.AddSweep(frames, i => { var e = edgesAt(i); return new Vector4(e.x - t, e.x, 0f, wallHeight); }, TrackMesh.Body);    // left wall
        tm.AddSweep(frames, i => { var e = edgesAt(i); return new Vector4(e.y, e.y + t, 0f, wallHeight); }, TrackMesh.Body);    // right wall
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.08f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(ExitLocal), 0.08f);
    }
}
