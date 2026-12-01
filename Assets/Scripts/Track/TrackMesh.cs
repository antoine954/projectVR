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

    // Submesh numbers of a track mesh: 0 = the surface the ball rolls on, 1 = everything else (walls, undersides,
    // edges, ends). TrackMaterials gives them glossy wood and white plastic.
    public const int RollingSurface = 0, Body = 1;

    public void AddSweep(IList<Frame> f, float x0, float x1, float y0, float y1, int submesh = 0, int topSubmesh = -1)
    {
        AddSweep(f, i => new Vector4(x0, x1, y0, y1), submesh, topSubmesh);
    }

    // rect(i) returns (x0, x1, y0, y1) of the cross-section at frame i, along that frame's right and up axes.
    // topSubmesh (optional): the top face of the sweep (the side at y1) goes to this submesh, the rest to 'submesh'.
    public void AddSweep(IList<Frame> f, Func<int, Vector4> rect, int submesh = 0, int topSubmesh = -1)
    {
        List<int> Tris(int s)
        {
            while (subTris.Count <= s) subTris.Add(new List<int>());
            return subTris[s];
        }
        Tris(submesh);
        if (topSubmesh >= 0) Tris(topSubmesh);
        int n = f.Count;
        var dist = new float[n];
        for (int i = 1; i < n; i++) dist[i] = dist[i - 1] + Vector3.Distance(f[i].pos, f[i - 1].pos);

        for (int side = 0; side < 4; side++)
        {
            tris = Tris(side == 2 && topSubmesh >= 0 ? topSubmesh : submesh);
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

        tris = Tris(submesh);
        AddCap(f[0], rect(0), -f[0].fwd);
        AddCap(f[n - 1], rect(n - 1), f[n - 1].fwd);
    }

    // Sweeps a curved, thick strip (for example a U-shaped channel) along the frames.
    // top(i) = the surface points the ball rolls on at frame i, bottom(i) = the same points on the
    // underside. Both must have the same number of points at every frame. inside(i) = a point on the
    // ball's side of the surface, used to make the surfaces face the right way.
    // The rolling surface shares its vertices everywhere, so it is perfectly smooth (no hidden edges).
    public void AddProfileSweep(IList<Frame> f, Func<int, Vector2[]> top, Func<int, Vector2[]> bottom,
                                Func<int, Vector2> inside, int submesh = 0, int topSubmesh = -1)
    {
        // topSubmesh (optional): the rolling surface goes to this submesh, the underside, lips and ends to 'submesh'.
        List<int> Tris(int s)
        {
            while (subTris.Count <= s) subTris.Add(new List<int>());
            return subTris[s];
        }
        Tris(submesh);
        if (topSubmesh >= 0) Tris(topSubmesh);
        int n = f.Count;
        var T = new Vector3[n][];
        var B = new Vector3[n][];
        var I = new Vector3[n];
        int m = top(0).Length;
        for (int i = 0; i < n; i++)
        {
            var tp = top(i); var bp = bottom(i);
            T[i] = new Vector3[m]; B[i] = new Vector3[m];
            for (int j = 0; j < m; j++) { T[i][j] = P(f[i], tp[j]); B[i][j] = P(f[i], bp[j]); }
            I[i] = P(f[i], inside(i));
        }

        var dist = new float[n];
        for (int i = 1; i < n; i++) dist[i] = dist[i - 1] + Vector3.Distance(f[i].pos, f[i - 1].pos);

        // Rolling surface and underside: one grid each
        for (int pass = 0; pass < 2; pass++)
        {
            var G = pass == 0 ? T : B;
            tris = Tris(pass == 0 && topSubmesh >= 0 ? topSubmesh : submesh);
            int first = verts.Count;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++) { verts.Add(G[i][j]); uvs.Add(new Vector2((float)j / (m - 1), dist[i])); }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < m - 1; j++)
                {
                    int a = first + i * m + j;
                    Vector3 mid = (G[i][j] + G[i + 1][j + 1]) * 0.5f;
                    Vector3 toInside = I[i] - mid;
                    AddQuad(a, a + 1, a + m + 1, a + m, pass == 0 ? toInside : -toInside);
                }
        }

        // The two long edges (lips) of the strip
        tris = Tris(submesh);
        for (int side = 0; side < 2; side++)
        {
            int j = side == 0 ? 0 : m - 1, jn = side == 0 ? 1 : m - 2;
            int first = verts.Count;
            for (int i = 0; i < n; i++) { verts.Add(T[i][j]); uvs.Add(new Vector2(0, dist[i])); verts.Add(B[i][j]); uvs.Add(new Vector2(1, dist[i])); }
            for (int i = 0; i < n - 1; i++)
            {
                int a = first + 2 * i;
                AddQuad(a, a + 1, a + 3, a + 2, T[i][j] - T[i][jn]);
            }
        }

        // End caps
        for (int end = 0; end < 2; end++)
        {
            int i = end == 0 ? 0 : n - 1;
            Vector3 outward = end == 0 ? -f[i].fwd : f[i].fwd;
            int first = verts.Count;
            for (int j = 0; j < m; j++) { verts.Add(T[i][j]); uvs.Add(new Vector2(j, 0)); verts.Add(B[i][j]); uvs.Add(new Vector2(j, 1)); }
            for (int j = 0; j < m - 1; j++)
            {
                int a = first + 2 * j;
                AddQuad(a, a + 2, a + 3, a + 1, outward);
            }
        }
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
        TrackMaterials.Assign(go.GetComponent<MeshRenderer>(), fresh.subMeshCount);
        var col = go.GetComponent<MeshCollider>();
        col.sharedMesh = null;
        col.sharedMesh = fresh;
    }
}
