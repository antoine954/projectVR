using System;
using System.Collections.Generic;
using UnityEngine;

// Builds track meshes by sweeping a rectangle along a path.
// Used by the editor builder (prefabs) and by the live shapes (RampShape, BankedWall).
public class TrackMesh
{
    public struct Frame
    {
        public Vector3 pos;   // point on the path
        public Vector3 fwd;   // direction of travel
        public Vector3 right; // sideways axis of the cross-section
        public Vector3 up;    // upward axis of the cross-section
    }

    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<List<int>> subTris = new List<List<int>> { new List<int>() };
    List<int> tris; // triangles of the submesh being written (each submesh can have its own material)

    static readonly Vector2[] OutDir = { new Vector2(0, -1), new Vector2(1, 0), new Vector2(0, 1), new Vector2(-1, 0) };

    public void AddSweep(IList<Frame> f, float x0, float x1, float y0, float y1, int submesh = 0)
    {
        AddSweep(f, i => new Vector4(x0, x1, y0, y1), submesh);
    }

    // rect(i) returns (x0, x1, y0, y1) of the cross-section at frame i, along that frame's right and up axes.
    public void AddSweep(IList<Frame> f, Func<int, Vector4> rect, int submesh = 0)
    {
        while (subTris.Count <= submesh) subTris.Add(new List<int>());
        tris = subTris[submesh];
        int n = f.Count;
        var dist = new float[n];
        for (int i = 1; i < n; i++) dist[i] = dist[i - 1] + Vector3.Distance(f[i].pos, f[i - 1].pos);

        for (int side = 0; side < 4; side++)
        {
            int first = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(P(f[i], Corner(rect(i), side))); uvs.Add(new Vector2(0f, dist[i]));
                verts.Add(P(f[i], Corner(rect(i), (side + 1) % 4))); uvs.Add(new Vector2(1f, dist[i]));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = first + 2 * i;
                Vector3 outward = f[i].right * OutDir[side].x + f[i].up * OutDir[side].y;
                AddQuad(a, a + 1, a + 3, a + 2, outward);
            }
        }

        AddCap(f[0], rect(0), -f[0].fwd);
        AddCap(f[n - 1], rect(n - 1), f[n - 1].fwd);
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = subTris.Count;
        for (int s = 0; s < subTris.Count; s++) mesh.SetTriangles(subTris[s], s);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Vector2 Corner(Vector4 r, int k)
    {
        switch (k)
        {
            case 0: return new Vector2(r.x, r.z);
            case 1: return new Vector2(r.y, r.z);
            case 2: return new Vector2(r.y, r.w);
            default: return new Vector2(r.x, r.w);
        }
    }

    static Vector3 P(Frame fr, Vector2 c) => fr.pos + fr.right * c.x + fr.up * c.y;

    void AddCap(Frame fr, Vector4 r, Vector3 outward)
    {
        int first = verts.Count;
        for (int k = 0; k < 4; k++) { Vector2 c = Corner(r, k); verts.Add(P(fr, c)); uvs.Add(c); }
        AddQuad(first, first + 1, first + 2, first + 3, outward);
    }

    // Adds a quad and makes sure its visible side faces outward.
    void AddQuad(int a, int b, int c, int d, Vector3 outward)
    {
        Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
        if (Vector3.Dot(n, outward) >= 0f) tris.AddRange(new[] { a, b, c, a, c, d });
        else tris.AddRange(new[] { a, c, b, a, d, c });
    }

    // Puts a generated mesh on a GameObject (renderer and collider), replacing the previous one.
    public static void Apply(GameObject go, ref Mesh current, Mesh fresh)
    {
        fresh.hideFlags = HideFlags.DontSave;
        if (current != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(current);
            else UnityEngine.Object.DestroyImmediate(current);
        }
        current = fresh;
        go.GetComponent<MeshFilter>().sharedMesh = fresh;
        var col = go.GetComponent<MeshCollider>();
        col.sharedMesh = null;
        col.sharedMesh = fresh;
    }
}
