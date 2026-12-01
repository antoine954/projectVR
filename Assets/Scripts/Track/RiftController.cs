using System.Collections.Generic;
using UnityEngine;

// The Rift (bonus level). Runs the whole show:
//   1. When the ball passes Open At, the entry portal opens and the magic track fades in.
//   2. At the entry portal the ball is captured: physics off, it rides the magic track
//      (crossing above the lane, back over and behind the player, an overhead loop, a corkscrew),
//      with ghost copies trailing behind it.
//   3. It comes out of the exit portal mirrored left/right, physics back on, at
//      clamp(0.5 x entry speed + 3.5, 5.5, 8.5) m/s. Portals close, the track dissolves.
// All positions are relative to this object, which sits at the start of the lane (lane runs along +Z).
// Nothing here has colliders, it is only visuals plus moving the ball.
public class RiftController : MonoBehaviour
{
    [Tooltip("The ball's Rigidbody.")]
    public Rigidbody ball;

    [Header("Portals (distances along the lane, metres)")]
    public float openAt = 5.5f;
    public float entryZ = 7f;
    public float exitZ = 11f;
    [Tooltip("Radius of the portal rings.")]
    public float portalRadius = 0.45f;
    public Color portalColor = new Color(0.65f, 0.25f, 1f, 1f);

    [Header("Ride")]
    [Tooltip("Speed of the ball along the magic track, in m/s.")]
    public float rideSpeed = 8f;
    [Tooltip("Width of the glowing magic track.")]
    public float trackWidth = 0.18f;
    public Color trackColor = new Color(0.7f, 0.4f, 1f, 0.8f);
    [Tooltip("Number of ghost balls trailing behind.")]
    [Range(0, 6)] public int ghosts = 3;
    [Tooltip("Distance between ghost balls along the track, in metres.")]
    public float ghostSpacing = 0.6f;

    [Header("Exit speed = clamp(Factor x entry speed + Add, Min, Max)")]
    public float exitFactor = 0.5f;
    public float exitAdd = 3.5f;
    public float exitMin = 5.5f;
    public float exitMax = 8.5f;

    [Header("Timings (seconds)")]
    public float portalOpenTime = 0.25f;
    public float trackFadeIn = 0.3f;
    public float dissolveTime = 1.2f;

    enum State { Waiting, Opening, Riding, Closing, Done }
    State state = State.Waiting;

    LineRenderer entryRing, exitRing, magicTrack;
    readonly List<Transform> ghostBalls = new List<Transform>();
    Material glowMat;

    // Path (world space), sampled densely, with distance along it
    readonly List<Vector3> path = new List<Vector3>();
    readonly List<float> pathDist = new List<float>();
    float rideDistance, entrySpeed, timer;
    Vector3 lastPlaced;

    void Awake()
    {
        var shader = Shader.Find("Sprites/Default");
        glowMat = new Material(shader != null ? shader : Shader.Find("Unlit/Color"));

        entryRing = MakeRing("EntryPortal", entryZ);
        exitRing = MakeRing("ExitPortal", exitZ);

        var trackGo = new GameObject("MagicTrack");
        trackGo.transform.SetParent(transform, false);
        magicTrack = trackGo.AddComponent<LineRenderer>();
        magicTrack.material = glowMat;
        magicTrack.widthMultiplier = trackWidth;
        magicTrack.numCornerVertices = 4;
        magicTrack.enabled = false;

        for (int i = 0; i < ghosts; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Ghost" + (i + 1);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            g.transform.localScale = Vector3.one * 0.22f;
            var r = g.GetComponent<MeshRenderer>();
            r.material = new Material(glowMat);
            var c = trackColor; c.a = 0.45f * (1f - (float)i / Mathf.Max(1, ghosts));
            r.material.color = c;
            g.SetActive(false);
            ghostBalls.Add(g.transform);
        }
        SetRing(entryRing, 0f);
        SetRing(exitRing, 0f);
    }

    LineRenderer MakeRing(string name, float z)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, portalRadius, z);
        var lr = go.AddComponent<LineRenderer>();
        lr.material = glowMat;
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.widthMultiplier = 0.07f;
        lr.startColor = lr.endColor = portalColor;
        const int n = 48;
        lr.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * portalRadius);
        }
        return lr;
    }

    static void SetRing(LineRenderer ring, float open)
    {
        ring.transform.localScale = Vector3.one * Mathf.Max(0.001f, open);
        ring.enabled = open > 0.001f;
    }

    Vector3 BallLocal => transform.InverseTransformPoint(ball.position);

    void Update()
    {
        if (ball == null) return;
        switch (state)
        {
            case State.Waiting:
                if (!ball.isKinematic && BallLocal.z >= openAt && Vector3.Dot(ball.linearVelocity, transform.forward) > 0f)
                {
                    BuildPath(BallLocal.x);
                    state = State.Opening;
                    timer = 0f;
                }
                break;

            case State.Opening:
                timer += Time.deltaTime;
                SetRing(entryRing, Mathf.Clamp01(timer / portalOpenTime));
                SetTrackAlpha(Mathf.Clamp01(timer / trackFadeIn));
                if (BallLocal.z >= entryZ) Capture();
                if (ball.isKinematic && state == State.Opening) Cancel(); // ball was reset
                break;

            case State.Riding:
                Ride();
                break;

            case State.Closing:
                timer += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(timer / dissolveTime);
                SetRing(entryRing, k);
                SetRing(exitRing, k);
                SetTrackAlpha(k);
                if (k <= 0f) { magicTrack.enabled = false; state = State.Done; }
                break;

            case State.Done:
                // Ready again once the ball is back at the start (reset for the next roll)
                if (ball.isKinematic && BallLocal.z < 1f) state = State.Waiting;
                break;
        }
    }

    void Capture()
    {
        entrySpeed = ball.linearVelocity.magnitude;
        ball.linearVelocity = Vector3.zero;
        ball.angularVelocity = Vector3.zero;
        ball.isKinematic = true;
        rideDistance = 0f;
        SetRing(entryRing, 1f);
        SetTrackAlpha(1f);
        foreach (var g in ghostBalls) g.gameObject.SetActive(true);
        lastPlaced = ball.position;
        state = State.Riding;
    }

    void Ride()
    {
        // Someone reset the ball during the ride (for example the R key)
        if ((ball.position - lastPlaced).sqrMagnitude > 0.25f) { Cancel(); return; }

        float total = pathDist[pathDist.Count - 1];
        rideDistance += rideSpeed * Time.deltaTime;

        // Exit portal opens shortly before the ball gets there
        SetRing(exitRing, Mathf.Clamp01((rideDistance - (total - 3f)) / 1.5f));

        Vector3 p = PointAt(rideDistance);
        Vector3 ahead = PointAt(rideDistance + 0.05f);
        ball.transform.position = p;
        ball.position = p;
        lastPlaced = p;

        // Spin the ball as if it were rolling
        Vector3 dir = (ahead - p).normalized;
        Vector3 axis = Vector3.Cross(Vector3.up, dir);
        if (axis.sqrMagnitude > 1e-6f)
            ball.transform.Rotate(axis.normalized, rideSpeed * Time.deltaTime / 0.11f * Mathf.Rad2Deg, Space.World);

        for (int i = 0; i < ghostBalls.Count; i++)
        {
            float d = rideDistance - (i + 1) * ghostSpacing;
            ghostBalls[i].gameObject.SetActive(d > 0f);
            if (d > 0f) ghostBalls[i].position = PointAt(d);
        }

        if (rideDistance >= total) Release();
    }

    void Release()
    {
        Vector3 fwd = transform.forward;
        float exitSpeed = Mathf.Clamp(exitFactor * entrySpeed + exitAdd, exitMin, exitMax);
        Vector3 p = path[path.Count - 1];
        ball.transform.position = p;
        ball.isKinematic = false;
        ball.linearVelocity = fwd * exitSpeed;
        ball.angularVelocity = Vector3.Cross(Vector3.up, fwd) * (exitSpeed / 0.11f); // already rolling

        foreach (var g in ghostBalls) g.gameObject.SetActive(false);

        // The ride took a while, so restart the pin watcher so it waits for the ball
        var settle = FindFirstObjectByType<PinSettleDetector>();
        if (settle != null) settle.StartWatching();

        timer = 0f;
        state = State.Closing;
    }

    void Cancel()
    {
        foreach (var g in ghostBalls) g.gameObject.SetActive(false);
        SetRing(entryRing, 0f);
        SetRing(exitRing, 0f);
        magicTrack.enabled = false;
        state = State.Waiting;
    }

    void SetTrackAlpha(float a)
    {
        magicTrack.enabled = a > 0.001f;
        var c = trackColor; c.a *= a;
        magicTrack.startColor = magicTrack.endColor = c;
    }

    // ------------------------------------------------------------------ the magic track

    // Builds the path for a ball entering at sideways position xIn. It leaves mirrored at -xIn.
    void BuildPath(float xIn)
    {
        float xOut = -xIn;
        const float r = 0.11f; // ball radius, the path is the ball's centre
        var pts = new List<Vector3>();

        // Into the entry portal and up
        pts.Add(new Vector3(xIn, r, entryZ - 0.5f));
        pts.Add(new Vector3(xIn, r, entryZ));
        pts.Add(new Vector3(xIn * 0.5f, 0.9f, entryZ + 1.2f));

        // 1. Crossing track, 3 m above the lane, from right to left
        pts.Add(new Vector3(2.2f, 3f, entryZ + 2.2f));
        pts.Add(new Vector3(0f, 3.1f, entryZ + 2f));
        pts.Add(new Vector3(-2.2f, 3f, entryZ + 1.5f));

        // 2. Return track, back over the player and behind them (at least 1.5 m away), round to the right
        pts.Add(new Vector3(-2.4f, 3.4f, 3.5f));
        pts.Add(new Vector3(-1.2f, 3.8f, 0f));
        pts.Add(new Vector3(0f, 3.6f, -2.2f));
        pts.Add(new Vector3(1.4f, 3.4f, -1.2f));
        pts.Add(new Vector3(2.2f, 3.0f, 1.5f));

        // 3. Overhead loop, radius 1.2, standing on the right side of the lane
        float lx = 1.8f, lz = 4.5f, ly = 3.0f, R = 1.2f;
        pts.Add(new Vector3(lx, ly - R, lz - 1.2f));
        for (int i = 0; i <= 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;                      // starts at the bottom, goes forward and up
            float drift = 0.15f * i / 8f;                          // shift sideways a little so it does not cross itself
            pts.Add(new Vector3(lx + drift, ly - R * Mathf.Cos(a), lz + R * Mathf.Sin(a)));
        }
        pts.Add(new Vector3(lx, ly - R, lz + 1.3f));

        // 4. Corkscrew near the pins, around the lane, coming down
        float cz0 = entryZ + 0.5f, cz1 = exitZ - 1.2f, cr = 0.9f;
        const int turnsPts = 12;                                    // 1.5 turns
        for (int i = 0; i <= turnsPts; i++)
        {
            float t = (float)i / turnsPts;
            float a = t * Mathf.PI * 3f;
            float y = Mathf.Lerp(2.2f, 1.2f, t);
            pts.Add(new Vector3(cr * Mathf.Cos(a), y + cr * Mathf.Sin(a), Mathf.Lerp(cz0, cz1, t)));
        }

        // Down into the exit portal, mirrored side, and out along the lane
        pts.Add(new Vector3(xOut, 0.5f, exitZ - 0.5f));
        pts.Add(new Vector3(xOut, r, exitZ));
        pts.Add(new Vector3(xOut, r, exitZ + 0.5f));

        // Smooth curve through the points (Catmull-Rom), sampled every few centimetres
        path.Clear();
        pathDist.Clear();
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
            int steps = Mathf.Max(4, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.05f));
            for (int s = (i == 0 ? 0 : 1); s <= steps; s++)
            {
                float t = (float)s / steps;
                Vector3 local = CatmullRom(p0, p1, p2, p3, t);
                Vector3 world = transform.TransformPoint(local);
                pathDist.Add(path.Count == 0 ? 0f : pathDist[pathDist.Count - 1] + Vector3.Distance(path[path.Count - 1], world));
                path.Add(world);
            }
        }

        // The ball starts the ride at the entry portal, so skip the bit before it
        float startD = 0f;
        Vector3 entryWorld = transform.TransformPoint(new Vector3(xIn, r, entryZ));
        float best = float.MaxValue;
        for (int i = 0; i < path.Count; i++)
        {
            float d = (path[i] - entryWorld).sqrMagnitude;
            if (d < best) { best = d; startD = pathDist[i]; }
        }
        for (int i = 0; i < pathDist.Count; i++) pathDist[i] -= startD;
        int first = 0;
        while (first < pathDist.Count - 1 && pathDist[first] < 0f) first++;
        path.RemoveRange(0, first);
        pathDist.RemoveRange(0, first);

        magicTrack.positionCount = path.Count;
        magicTrack.SetPositions(path.ToArray());
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    Vector3 PointAt(float d)
    {
        if (path.Count == 0) return ball.position;
        if (d <= 0f) return path[0];
        if (d >= pathDist[pathDist.Count - 1]) return path[path.Count - 1];
        int lo = 0, hi = pathDist.Count - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (pathDist[mid] < d) lo = mid; else hi = mid; }
        float t = (d - pathDist[lo]) / Mathf.Max(1e-5f, pathDist[hi] - pathDist[lo]);
        return Vector3.Lerp(path[lo], path[hi], t);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.65f, 0.25f, 1f);
        Gizmos.DrawWireSphere(transform.TransformPoint(new Vector3(0f, 0.3f, openAt)), 0.1f);
        Gizmos.DrawWireSphere(transform.TransformPoint(new Vector3(0f, portalRadius, entryZ)), portalRadius);
        Gizmos.DrawWireSphere(transform.TransformPoint(new Vector3(0f, portalRadius, exitZ)), portalRadius);
    }
}
