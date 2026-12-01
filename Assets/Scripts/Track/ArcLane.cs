using System.Collections.Generic;
using UnityEngine;

// A flat lane whose ends can be straight or rounded, tunable live in the Inspector.
// Rounded ends let a lane meet a turning piece (like a turntable bridge) with an even, tiny gap.
//   Concave  the end is hollowed in, hugging a circle beyond it (a lane end next to a turntable)
//   Convex   the end bulges out, as part of a circle (the ends of a turntable bridge)
// The object's position is the middle of the START of the lane, on the floor, heading +Z.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class ArcLane : MonoBehaviour
{
    public enum EndShape { Straight, Concave, Convex }

    [Tooltip("Length of the lane along its middle line, in metres.")]
    public float length = 4f;
    [Tooltip("Width between the side walls. The lane is 1.05 m.")]
    public float width = 1.05f;
    [Tooltip("Height of the side walls.")]
    public float wallHeight = 0.3f;

    [Header("Start")]
    public EndShape startShape = EndShape.Straight;
    [Tooltip("Radius of the rounded start. Must be bigger than half the width plus the walls (0.58 m).")]
    public float startRadius = 1.25f;

    [Header("End")]
    public EndShape endShape = EndShape.Straight;
    [Tooltip("Radius of the rounded end. Must be bigger than half the width plus the walls (0.58 m).")]
    public float endRadius = 1.25f;

    [Range(8, 96)] public int roundness = 40;

    const float WallThickness = 0.05f;
    const float FloorThickness = 0.1f;

    [System.NonSerialized] Mesh mesh;

    // End of the lane on its middle line, in local space.
    public Vector3 EndLocal => new Vector3(0f, 0f, length);

    void OnEnable() => Rebuild();

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
#endif

    // How far the curve of a circle of radius r moves away from its tip, at sideways position x.
    static float Sag(float r, float x)
    {
        float d = r * r - x * x;
        return r - Mathf.Sqrt(Mathf.Max(0f, d));
    }

    float StartZ(float x)
    {
        switch (startShape)
        {
            case EndShape.Concave: return -Sag(startRadius, x);   // edges reach further back
            case EndShape.Convex: return Sag(startRadius, x);     // edges are cut back
            default: return 0f;
        }
    }

    float EndZ(float x)
    {
        switch (endShape)
        {
            case EndShape.Concave: return length + Sag(endRadius, x);  // edges reach further forward
            case EndShape.Convex: return length - Sag(endRadius, x);   // edges are cut back
            default: return length;
        }
    }

    public void Rebuild()
    {
        float hw = width / 2f;
        var tm = new TrackMesh();

        // Floor: swept ACROSS the lane (along X), so each slice can have its own start and end.
        // The top stays one flat, joined surface.
        int n = Mathf.Max(8, roundness);
        var across = new List<TrackMesh.Frame>();
        var zs = new List<Vector2>();
        for (int i = 0; i <= n; i++)
        {
            float x = Mathf.Lerp(-hw, hw, (float)i / n);
            var f = new TrackMesh.Frame();
            f.pos = new Vector3(x, 0f, 0f);
            f.fwd = Vector3.right;
            f.right = Vector3.forward;
            f.up = Vector3.up;
            across.Add(f);
            zs.Add(new Vector2(StartZ(x), EndZ(x)));
        }
        tm.AddSweep(across, i => new Vector4(zs[i].x, zs[i].y, -FloorThickness, 0f), TrackMesh.Body, TrackMesh.RollingSurface);

        // Side walls, cut so they never stick out past a rounded end
        foreach (float side in new[] { -1f, 1f })
        {
            float xa = side * hw, xb = side * (hw + WallThickness);
            float z0 = Mathf.Max(StartZ(xa), StartZ(xb));
            float z1 = Mathf.Min(EndZ(xa), EndZ(xb));
            if (z1 - z0 < 0.01f) continue;
            var along = new List<TrackMesh.Frame>();
            foreach (float z in new[] { z0, z1 })
            {
                var f = new TrackMesh.Frame();
                f.pos = new Vector3(0f, 0f, z);
                f.fwd = Vector3.forward;
                f.right = Vector3.right;
                f.up = Vector3.up;
                along.Add(f);
            }
            tm.AddSweep(along, Mathf.Min(xa, xb), Mathf.Max(xa, xb), 0f, wallHeight, TrackMesh.Body);
        }

        TrackMesh.Apply(gameObject, ref mesh, tm.ToMesh(name));
    }
}
