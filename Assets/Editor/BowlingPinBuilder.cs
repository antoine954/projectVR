using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Generates a realistic bowling pin (lathe mesh from the USBC profile, red-striped
// texture, glossy URP material) and applies it to Assets/Prefabs/Pin.prefab.
// Physics components (Rigidbody, CapsuleCollider, Pin) are left untouched.
[InitializeOnLoad]
public static class BowlingPinBuilder
{
    // Runs once automatically after compile if the prefab doesn't have the pin mesh yet.
    static BowlingPinBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return;
            var mf = prefab.GetComponent<MeshFilter>();
            var col = prefab.GetComponent<MeshCollider>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "BowlingPin"
                && col != null && col.sharedMesh != null && col.sharedMesh.name == "BowlingPin_Collider") return;
            Build();
        };
    }

    const string PrefabPath   = "Assets/Prefabs/Pin.prefab";
    const string MeshPath     = "Assets/Models/BowlingPin.asset";
    const string TexturePath  = "Assets/Textures/BowlingPin_Albedo.png";
    const string MaterialPath = "Assets/Materials/BowlingPin.mat";

    const float Inch = 0.0254f;
    const float PinHeightIn = 15f;
    const int RadialSegments = 48;
    const int ProfileSamples = 160;

    // USBC pin profile: (height from base, diameter), in inches.
    static readonly Vector2[] Profile =
    {
        new Vector2(0.000f, 2.031f),
        new Vector2(0.375f, 2.420f),
        new Vector2(0.750f, 2.828f),
        new Vector2(1.500f, 3.400f),
        new Vector2(2.250f, 3.906f),
        new Vector2(3.375f, 4.510f),
        new Vector2(4.500f, 4.766f),
        new Vector2(5.875f, 4.563f),
        new Vector2(7.250f, 3.703f),
        new Vector2(8.625f, 2.472f),
        new Vector2(9.375f, 1.965f),
        new Vector2(10.000f, 1.797f),
        new Vector2(10.875f, 1.870f),
        new Vector2(11.750f, 2.231f),
        new Vector2(12.500f, 2.472f),
        new Vector2(13.500f, 2.547f),
        new Vector2(14.375f, 2.406f),
        new Vector2(14.700f, 2.000f),
        new Vector2(14.900f, 1.400f),
        new Vector2(14.980f, 0.700f),
        new Vector2(15.000f, 0.000f),
    };

    // Red neck stripes (inches from base).
    static readonly Vector2[] Stripes =
    {
        new Vector2(8.70f, 9.15f),
        new Vector2(9.55f, 10.25f),
    };

    [MenuItem("Tools/Bowling/Build Realistic Pin")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Models");
        Directory.CreateDirectory("Assets/Textures");

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Vector3 scale = root.transform.localScale;

            Mesh mesh = BuildMesh(scale);
            SaveOrReplace(mesh, MeshPath);
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);

            Texture2D tex = BuildTexture();
            Material mat = BuildMaterial(tex);

            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = mat;

            Mesh colMesh = BuildColliderMesh(scale);
            SaveOrReplace(colMesh, ColliderMeshPath);
            colMesh = AssetDatabase.LoadAssetAtPath<Mesh>(ColliderMeshPath);

            ApplyPhysics(root, colMesh);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Bowling pin built and applied to " + PrefabPath);
    }

    // ---------- Physics ----------

    const string PhysicsMaterialPath = "Assets/Materials/BowlingPin_Physics.asset";

    static void ApplyPhysics(GameObject root, Mesh mesh)
    {
        // Collider that follows the real pin shape instead of a capsule.
        foreach (var cap in root.GetComponents<CapsuleCollider>())
            Object.DestroyImmediate(cap, true);
        var mc = root.GetComponent<MeshCollider>();
        if (mc == null) mc = root.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        mc.convex = true;

        // Lacquered maple on lane / pin / ball: moderate friction, lively bounce.
        var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMaterialPath);
        if (pm == null)
        {
            pm = new PhysicsMaterial("BowlingPin");
            AssetDatabase.CreateAsset(pm, PhysicsMaterialPath);
        }
        pm.dynamicFriction = 0.3f;
        pm.staticFriction = 0.4f;
        pm.bounciness = 0.45f;
        pm.frictionCombine = PhysicsMaterialCombine.Average;
        pm.bounceCombine = PhysicsMaterialCombine.Average;
        EditorUtility.SetDirty(pm);
        mc.sharedMaterial = pm;

        // Regulation pin: 3 lb 6 oz ≈ 1.53 kg.
        var rb = root.GetComponent<Rigidbody>();
        rb.mass = 1.53f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.1f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    // ---------- Collider mesh ----------

    const string ColliderMeshPath = "Assets/Models/BowlingPin_Collider.asset";

    // Low-poly hull (< 255 verts so PhysX never simplifies it) with an exactly flat base.
    // The neck is inside the convex hull anyway, so only the outer rings matter.
    static Mesh BuildColliderMesh(Vector3 scale)
    {
        float[] heightsIn = { 0f, 0.75f, 2.25f, 3.375f, 4.5f, 5.875f, 7.25f, 13.5f, 14.375f, 14.7f, 14.9f };
        const int seg = 20;
        float halfH = PinHeightIn * Inch * 0.5f;

        var verts = new List<Vector3>();
        foreach (float h in heightsIn)
        {
            float d = DiameterAt(h);
            float r = d * 0.5f * Inch / scale.x;
            float y = (h * Inch - halfH) / scale.y;
            for (int j = 0; j < seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2f;
                verts.Add(new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)));
            }
        }
        int top = verts.Count;
        verts.Add(new Vector3(0f, halfH / scale.y, 0f));
        int bottom = verts.Count;
        verts.Add(new Vector3(0f, -halfH / scale.y, 0f));

        var tris = new List<int>();
        for (int s = 0; s < heightsIn.Length - 1; s++)
            for (int j = 0; j < seg; j++)
            {
                int a = s * seg + j, b = s * seg + (j + 1) % seg, c = a + seg, d = b + seg;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        int last = (heightsIn.Length - 1) * seg;
        for (int j = 0; j < seg; j++)
        {
            tris.Add(last + j); tris.Add(top); tris.Add(last + (j + 1) % seg);
            tris.Add(bottom); tris.Add(j); tris.Add((j + 1) % seg);
        }

        var mesh = new Mesh { name = "BowlingPin_Collider" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static float DiameterAt(float hIn)
    {
        for (int i = 0; i < Profile.Length - 1; i++)
            if (hIn <= Profile[i + 1].x)
                return Mathf.Lerp(Profile[i].y, Profile[i + 1].y,
                    Mathf.InverseLerp(Profile[i].x, Profile[i + 1].x, hIn));
        return 0f;
    }

    // ---------- Mesh ----------

    static Vector2 SampleProfile(float t)
    {
        // Catmull-Rom through the profile points, t in [0,1].
        int n = Profile.Length - 1;
        float f = Mathf.Clamp01(t) * n;
        int i = Mathf.Min(Mathf.FloorToInt(f), n - 1);
        float u = f - i;
        Vector2 p0 = Profile[Mathf.Max(i - 1, 0)];
        Vector2 p1 = Profile[i];
        Vector2 p2 = Profile[i + 1];
        Vector2 p3 = Profile[Mathf.Min(i + 2, n)];
        float u2 = u * u, u3 = u2 * u;
        return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2
                       + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
    }

    static Mesh BuildMesh(Vector3 scale)
    {
        float halfH = PinHeightIn * Inch * 0.5f;

        // Profile in local space: x = radius, y = height (centred on origin to match the capsule).
        var ring = new List<Vector2>();
        var ringV = new List<float>();
        for (int s = 0; s <= ProfileSamples; s++)
        {
            Vector2 p = SampleProfile(s / (float)ProfileSamples);
            float radiusM = Mathf.Max(0f, p.y * 0.5f * Inch);
            float heightM = p.x * Inch;
            ring.Add(new Vector2(radiusM / scale.x, (heightM - halfH) / scale.y));
            ringV.Add(p.x / PinHeightIn);
        }
        ring[ring.Count - 1] = new Vector2(0f, ring[ring.Count - 1].y);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int cols = RadialSegments + 1;
        for (int s = 0; s < ring.Count; s++)
        {
            Vector2 prev = ring[Mathf.Max(s - 1, 0)];
            Vector2 next = ring[Mathf.Min(s + 1, ring.Count - 1)];
            Vector2 tan = (next - prev).normalized;
            Vector2 n2 = new Vector2(tan.y, -tan.x); // outward in (radius, height)
            if (s == ring.Count - 1) n2 = new Vector2(0f, 1f);

            for (int j = 0; j < cols; j++)
            {
                float a = j / (float)RadialSegments * Mathf.PI * 2f;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                verts.Add(new Vector3(ring[s].x * c, ring[s].y, ring[s].x * sn));
                norms.Add(new Vector3(n2.x * c, n2.y, n2.x * sn).normalized);
                uvs.Add(new Vector2(j / (float)RadialSegments, ringV[s]));
            }
        }
        for (int s = 0; s < ring.Count - 1; s++)
        {
            for (int j = 0; j < RadialSegments; j++)
            {
                int a = s * cols + j, b = a + 1, c = a + cols, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        // Flat base cap.
        int center = verts.Count;
        verts.Add(new Vector3(0f, ring[0].y, 0f));
        norms.Add(Vector3.down);
        uvs.Add(new Vector2(0.5f, 0f));
        for (int j = 0; j < cols; j++)
        {
            float a = j / (float)RadialSegments * Mathf.PI * 2f;
            verts.Add(new Vector3(ring[0].x * Mathf.Cos(a), ring[0].y, ring[0].x * Mathf.Sin(a)));
            norms.Add(Vector3.down);
            uvs.Add(new Vector2(j / (float)RadialSegments, 0f));
        }
        for (int j = 0; j < RadialSegments; j++)
        {
            tris.Add(center); tris.Add(center + 1 + j); tris.Add(center + 2 + j);
        }

        var mesh = new Mesh { name = "BowlingPin" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------- Texture ----------

    static Texture2D BuildTexture()
    {
        const int W = 256, H = 1024;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
        Color ivory = new Color(0.97f, 0.96f, 0.93f);
        Color red = new Color(0.78f, 0.04f, 0.05f);
        float edge = 0.04f; // stripe edge softness (inches)

        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        {
            float hIn = (y + 0.5f) / H * PinHeightIn;
            float stripe = 0f;
            foreach (var s in Stripes)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.x - edge, s.x + edge, hIn))
                        * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.y - edge, s.y + edge, hIn)));
                stripe = Mathf.Max(stripe, k);
            }
            for (int x = 0; x < W; x++)
            {
                // Subtle lacquer variation so the surface doesn't look like flat CG white.
                float n = Mathf.PerlinNoise(x * 0.05f, y * 0.02f) * 0.03f
                        + Mathf.PerlinNoise(x * 0.4f, y * 0.4f) * 0.01f - 0.02f;
                Color c = Color.Lerp(ivory, red, stripe);
                px[y * W + x] = new Color(c.r + n, c.g + n, c.b + n, 1f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.wrapModeU = TextureWrapMode.Repeat;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.anisoLevel = 4;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
    }

    // ---------- Material ----------

    static Material BuildMaterial(Texture2D tex)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.88f); // glossy lacquer finish
        mat.SetFloat("_EnvironmentReflections", 1f);
        mat.SetFloat("_SpecularHighlights", 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SaveOrReplace(Object asset, string path)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
            AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
    }
}
