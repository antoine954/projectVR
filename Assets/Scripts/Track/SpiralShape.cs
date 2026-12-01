using System.Collections.Generic;
using UnityEngine;

// A spiral that winds down around a pit, tunable live in the Inspector.
// The whole track (approach, spiral, exit) is ONE smooth U-shaped channel, like a marble run or a
// bobsleigh track. The ball only ever touches one curved surface, so it rolls instead of scraping,
// and in the bends it rides up the outer side by itself (higher when faster).
// The sides are high all the way, so the ball cannot fly off.
//
// The object's position is the start of the approach, at the bottom of the channel, heading +Z.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class SpiralShape : MonoBehaviour
{
    [Header("Spiral")]
    [Tooltip("Turn right (clockwise seen from above) or left.")]
    public bool turnRight = true;
    [Tooltip("Radius of the spiral, measured to the bottom of the channel.")]
    public float radius = 1.5f;
    [Tooltip("Number of full turns.")]
    public float turns = 2f;
    [Tooltip("Total height lost over the spiral.")]
    public float descent = 2.5f;
    [Tooltip("Length of the gentle start and end of the descent, measured along the spiral.")]
    public float blend = 1f;

    [Header("Channel shape (U section)")]
    [Tooltip("Radius of the U-shaped channel. The ball is 0.11 m. Bigger = wider, flatter channel.")]
    public float channelRadius = 0.55f;
    [Tooltip("How far up the INSIDE of the curve the channel goes, in degrees. 90 = vertical side.")]
    [Range(20f, 120f)] public float innerSide = 90f;
    [Tooltip("How far up the OUTSIDE of the curve the channel goes, in degrees. 90 = vertical side, " +
             "above 90 curls inward over the ball.")]
    [Range(30f, 135f)] public float outerSide = 120f;
    [Tooltip("Side height of the straight parts, in degrees. 90 = vertical side.")]
    [Range(30f, 120f)] public float straightSide = 90f;
    public float thickness = 0.05f;
    [Tooltip("How many degrees around the spiral it takes to go smoothly from the straight's sides to the spiral's sides.")]
    public float sideTransition = 25f;

    [Header("Straights")]
    [Tooltip("Straight approach before the spiral.")]
    public float leadIn = 4f;
    [Tooltip("Straight after the spiral.")]
    public float leadOut = 3f;

    [Header("Pin deck")]
    [Tooltip("The pin deck object. It is moved to the exit automatically whenever the spiral changes.")]
    public Transform pinDeck;
    [Tooltip("How far the exit straight runs onto the pin deck (the deck sits 1 mm lower, so the ball rolls off smoothly).")]
    public float deckOverlap = 0.3f;

    [Tooltip("Distance between mesh points along the track. Smaller = smoother.")]
    [Range(0.02f, 0.3f)] public float step = 0.05f;
    [Tooltip("Number of points across the channel. More = rounder.")]
    [Range(8, 64)] public int profilePoints = 24;

    [System.NonSerialized] Mesh mesh;

    int Dir => turnRight ? 1 : -1;
    float SpiralLength => Mathf.Max(0.1f, turns * 2f * Mathf.PI * radius); // measured flat, from above

    Vector3 SpiralPoint(float s)
    {
        float a = s / radius;
        float y = TrackPath.Height(s, SpiralLength, -descent, blend);
        return new Vector3(Dir * radius * (1f - Mathf.Cos(a)), y, leadIn + radius * Mathf.Sin(a));
    }

    Vector3 SpiralDirection(float s)
    {
        float a = s / radius;
        float dy = TrackPath.Slope(s, SpiralLength, -descent, blend);
        return new Vector3(Dir * Mathf.Sin(a), dy, Mathf.Cos(a)).normalized;
    }

    Vector3 ExitDirection
    {
        get { Vector3 d = SpiralDirection(SpiralLength); d.y = 0f; return d.normalized; }
    }

    // End of the straight after the spiral, in local space.
    public Vector3 ExitLocal => SpiralPoint(SpiralLength) + ExitDirection * leadOut;

    // Direction of travel at the exit, in local space.
    public Vector3 ExitForward => ExitDirection;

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

    // 0..1 smooth step from a to b
    static float Smooth(float x, float a, float b)
    {
        if (b <= a) return x >= a ? 1f : 0f;
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    public void Rebuild()
    {
        float L = SpiralLength;
        float totalDeg = L / radius * Mathf.Rad2Deg;
        int n = Mathf.Max(8, Mathf.CeilToInt(L / Mathf.Max(0.02f, step)));
        float tr = Mathf.Max(0.05f, sideTransition);

        var frames = new List<TrackMesh.Frame>();
        var inner = new List<float>();   // side height on the inside of the curve, degrees
        var outer = new List<float>();   // side height on the outside of the curve, degrees

        if (leadIn > 0.001f)
        {
            frames.Add(MakeFrame(Vector3.zero, Vector3.forward));
            inner.Add(straightSide); outer.Add(straightSide);
        }
        for (int i = 0; i <= n; i++)
        {
            float s = L * i / n;
            float deg = s / radius * Mathf.Rad2Deg;
            frames.Add(MakeFrame(SpiralPoint(s), SpiralDirection(s)));

            // Ease from the straight's sides into the spiral's sides at the start and back at the end
            float into = Smooth(deg, 0f, tr) * (1f - Smooth(deg, totalDeg - tr, totalDeg));
            inner.Add(Mathf.Lerp(straightSide, innerSide, into));
            outer.Add(Mathf.Lerp(straightSide, outerSide, into));
        }
        if (leadOut > 0.001f)
        {
            frames.Add(MakeFrame(ExitLocal, ExitDirection));
            inner.Add(straightSide); outer.Add(straightSide);
        }

        float R = channelRadius, t = thickness;
        float outerSign = -Dir; // turning right, the outside of the curve is on the left
        int m = Mathf.Max(8, profilePoints);

        Vector2[] Profile(int i, float r)
        {
            var p = new Vector2[m];
            for (int k = 0; k < m; k++)
            {
                float a = Mathf.Lerp(-inner[i], outer[i], (float)k / (m - 1)) * Mathf.Deg2Rad;
                p[k] = new Vector2(outerSign * r * Mathf.Sin(a), R - r * Mathf.Cos(a));
            }
            return p;
        }

        var tm = new TrackMesh();
        tm.AddProfileSweep(frames, i => Profile(i, R), i => Profile(i, R + t), i => new Vector2(0f, R), TrackMesh.Body, TrackMesh.RollingSurface);
        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));

        MovePinDeck();
    }

    // Keeps the pin deck (and the pin height used for counting) at the end of the exit straight.
    void MovePinDeck()
    {
        if (pinDeck == null || Application.isPlaying) return;
        Vector3 start = transform.TransformPoint(ExitLocal - ExitForward * deckOverlap) + Vector3.down * 0.001f;
        Quaternion rot = Quaternion.LookRotation(transform.TransformDirection(ExitForward), Vector3.up);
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
        Gizmos.DrawWireSphere(transform.TransformPoint(ExitLocal), 0.08f);
    }
}
