using System.Collections.Generic;
using UnityEngine;

// A floor made of blades that open like a camera shutter (iris).
// Build() cuts a rectangle (the room's floor) into wedge-shaped blades around its centre.
// Open (0 = closed, 1 = fully open) slides every blade outward, turns it a little and drops it
// slightly, so the blades disappear under the walls.
// ExecuteAlways: the Level Stage preview builds the iris outside Play mode, and Open then works from the Inspector.
[ExecuteAlways]
public class IrisFloor : MonoBehaviour
{
    [Range(4, 16)] public int blades = 8;
    public float thickness = 0.1f;
    [Tooltip("How many degrees each blade turns while opening (the shutter twist).")]
    public float twist = 30f;
    [Tooltip("How far the blades drop while opening, so they slide under the walls.")]
    public float dropWhenOpen = 0.6f;
    [Range(0f, 1f)] public float open = 0f;

    readonly List<Transform> bladeObjects = new List<Transform>();
    readonly List<Vector3> bladeDirections = new List<Vector3>();
    float slideDistance;

    // area = floor rectangle in world X/Z, topY = height of the floor surface.
    // hole (optional) = rectangle in world X/Z left open when the iris is closed (the trench the track sits in).
    public void Build(Rect area, float topY, Material material, Rect? hole = null)
    {
        // Blades from an earlier Build, including ones a preview left behind before the scripts reloaded
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var old = transform.GetChild(i).gameObject;
            if (!old.name.StartsWith("Blade")) continue;
            if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
        }
        bladeObjects.Clear();
        bladeDirections.Clear();

        transform.position = new Vector3(area.center.x, topY, area.center.y);
        transform.rotation = Quaternion.identity;

        float hw = area.width / 2f, hl = area.height / 2f;
        float diag = Mathf.Sqrt(hw * hw + hl * hl);
        float reach = diag * 2.2f;           // big enough that the wedges cover the whole rectangle
        slideDistance = diag * 1.05f;

        int n = Mathf.Max(4, blades);
        float offset = Mathf.PI / n;        // so no blade edge runs straight down the lane
        for (int i = 0; i < n; i++)
        {
            float a0 = offset + i * 2f * Mathf.PI / n, a1 = offset + (i + 1) * 2f * Mathf.PI / n;
            var poly = new List<Vector2>
            {
                Vector2.zero,
                new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * reach,
                new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * reach,
            };
            poly = ClipToRect(poly, -hw, hw, -hl, hl);
            if (poly.Count < 3) continue;

            // Cut the trench out of the blade. What is left is up to 4 convex pieces
            // (left of the hole, right of it, and in front of / behind it).
            var pieces = new List<List<Vector2>>();
            if (hole.HasValue)
            {
                Rect h = hole.Value;
                float x0 = h.xMin - area.center.x, x1 = h.xMax - area.center.x;
                float z0 = h.yMin - area.center.y, z1 = h.yMax - area.center.y;
                pieces.Add(Clip(poly, p => x0 - p.x));
                pieces.Add(Clip(poly, p => p.x - x1));
                var middle = Clip(Clip(poly, p => p.x - x0), p => x1 - p.x);
                pieces.Add(Clip(middle, p => z0 - p.y));
                pieces.Add(Clip(middle, p => p.y - z1));
            }
            else pieces.Add(poly);
            pieces.RemoveAll(p => p.Count < 3 || Mathf.Abs(Area(p)) < 0.001f);
            if (pieces.Count == 0) continue;

            var go = new GameObject("Blade" + (i + 1));
            go.transform.SetParent(transform, false);
            var mesh = Prisms(pieces, thickness);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var col = go.AddComponent<MeshCollider>();   // not convex: a blade with a trench cut out can be any shape
            col.sharedMesh = mesh;
            var rb = go.AddComponent<Rigidbody>();   // kinematic, so moving it is cheap and pushes things properly
            rb.isKinematic = true;

            float mid = (a0 + a1) / 2f;
            bladeObjects.Add(go.transform);
            bladeDirections.Add(new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid)));
        }
        Apply();
    }

    void Update() => Apply();

    void Apply()
    {
        float t = Mathf.SmoothStep(0f, 1f, open);
        for (int i = 0; i < bladeObjects.Count; i++)
        {
            var b = bladeObjects[i];
            if (b == null) continue;
            b.localPosition = bladeDirections[i] * slideDistance * t + Vector3.down * dropWhenOpen * t;
            b.localRotation = Quaternion.Euler(0f, twist * t, 0f);
            b.gameObject.SetActive(t < 0.999f);   // fully open: switch the blades off entirely
        }
    }

    // ---------- geometry ----------

    // Sutherland-Hodgman clipping of a convex polygon (X/Z points) to a rectangle.
    static List<Vector2> ClipToRect(List<Vector2> poly, float xMin, float xMax, float zMin, float zMax)
    {
        poly = Clip(poly, p => p.x - xMin);
        poly = Clip(poly, p => xMax - p.x);
        poly = Clip(poly, p => p.y - zMin);
        poly = Clip(poly, p => zMax - p.y);
        return poly;
    }

    // Keeps the part where inside(p) >= 0.
    static List<Vector2> Clip(List<Vector2> poly, System.Func<Vector2, float> inside)
    {
        var result = new List<Vector2>();
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
            float da = inside(a), db = inside(b);
            if (da >= 0f) result.Add(a);
            if ((da >= 0f) != (db >= 0f)) result.Add(Vector2.Lerp(a, b, da / (da - db)));
        }
        return result;
    }

    static float Area(List<Vector2> poly)
    {
        float area = 0f;
        for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; area += a.x * b.y - b.x * a.y; }
        return area / 2f;
    }

    // Several flat slabs in one mesh: each polygon is a top surface at y = 0, 'thick' metres deep.
    static Mesh Prisms(List<List<Vector2>> polys, float thick)
    {
        var v = new List<Vector3>();
        var tris = new List<int>();
        foreach (var p in polys) AddPrism(new List<Vector2>(p), thick, v, tris);

        var mesh = new Mesh { name = "IrisBlade" };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        // Simple planar UVs from above, so floor textures line up across blades
        var uv = new List<Vector2>();
        foreach (var q in v) uv.Add(new Vector2(q.x, q.z) * 0.25f);
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddPrism(List<Vector2> poly, float thick, List<Vector3> v, List<int> tris)
    {
        int n = poly.Count;

        // Make sure the points go clockwise seen from above (Unity's front faces are clockwise)
        if (Area(poly) > 0f) poly.Reverse();

        // Top
        int top = v.Count;
        foreach (var p in poly) v.Add(new Vector3(p.x, 0f, p.y));
        for (int i = 1; i < n - 1; i++) tris.AddRange(new[] { top, top + i, top + i + 1 });
        // Bottom
        int bot = v.Count;
        foreach (var p in poly) v.Add(new Vector3(p.x, -thick, p.y));
        for (int i = 1; i < n - 1; i++) tris.AddRange(new[] { bot, bot + i + 1, bot + i });
        // Sides
        for (int i = 0; i < n; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % n];
            int s = v.Count;
            v.Add(new Vector3(a.x, 0f, a.y)); v.Add(new Vector3(b.x, 0f, b.y));
            v.Add(new Vector3(b.x, -thick, b.y)); v.Add(new Vector3(a.x, -thick, a.y));
            tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }
    }
}
