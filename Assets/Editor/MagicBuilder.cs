using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the magic alley assets.
// Menu  Bowling > Magic > Build Candle Assets
// Menu  Bowling > Magic > Add Floating Candles To Open Scene
//
// Textures are generated only if they do not exist yet, so a texture you replaced (same file name) is kept.
// Materials and the candle prefab are also only created once; edit them freely afterwards.
public static class MagicBuilder
{
    const string ArtFolder = "Assets/Art/Magic";
    const string TexFolder = ArtFolder + "/Textures";
    const string MatFolder = ArtFolder + "/Materials";
    const string PrefabFolder = "Assets/Prefabs/Magic";
    public const string CandlePrefabPath = PrefabFolder + "/MagicCandle.prefab";

    // ------------------------------------------------------------------ menus

    [MenuItem("Bowling/Magic/Build Candle Assets")]
    public static void BuildCandleAssetsMenu()
    {
        bool existed = File.Exists(CandlePrefabPath);
        if (existed && !EditorUtility.DisplayDialog("Magic Candle",
                "The MagicCandle prefab already exists. Rebuild it? (Your changes to the prefab will be lost. " +
                "Textures and materials are kept.)", "Rebuild", "Cancel"))
            return;
        BuildCandlePrefab();
        EditorUtility.DisplayDialog("Magic Candle", "Built " + CandlePrefabPath +
            "\nTextures: " + TexFolder + "\nMaterials: " + MatFolder, "OK");
    }

    [MenuItem("Bowling/Magic/Add Floating Candles To Open Scene")]
    public static void AddFloatingCandlesMenu()
    {
        var swarm = AddFloatingCandles(null, new Vector3(0f, 4.5f, 10f));
        Selection.activeObject = swarm.gameObject;
        EditorSceneManager.MarkSceneDirty(swarm.gameObject.scene);
    }

    // ------------------------------------------------------------------ used by the Arena builder

    public static MagicCandle EnsureCandlePrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<MagicCandle>(CandlePrefabPath);
        return existing != null ? existing : BuildCandlePrefab();
    }

    public static CandleSwarm AddFloatingCandles(Transform parent, Vector3 worldPosition)
    {
        var go = new GameObject("FloatingCandles");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = worldPosition;
        var swarm = go.AddComponent<CandleSwarm>();
        swarm.candlePrefab = EnsureCandlePrefab();
        swarm.count = 45;
        swarm.area = new Vector3(12f, 2.5f, 28f);
        swarm.minSpacing = 1.1f;
        CandleSwarmEditor.Scatter(swarm);
        return swarm;
    }

    // Booth materials: polished metal for the barrier, dark metal for screen frames, unlit for the screens.
    public static void BoothMaterials(out Material metal, out Material frame, out Material display)
    {
        EnsureFolder(MatFolder);
        metal = MetalMaterial("BoothMetal", new Color(0.78f, 0.78f, 0.82f), 0.85f);
        frame = MetalMaterial("ScreenFrame", new Color(0.12f, 0.1f, 0.16f), 0.6f);

        string path = MatFolder + "/ScreenDisplay.mat";
        display = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (display == null)
        {
            display = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            display.SetColor("_BaseColor", new Color(0.04f, 0.03f, 0.08f));
            AssetDatabase.CreateAsset(display, path);
        }
    }

    static Material MetalMaterial(string name, Color color, float smoothness)
    {
        string path = MatFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", 1f);
        m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ------------------------------------------------------------------ candle prefab

    static MagicCandle BuildCandlePrefab()
    {
        EnsureFolder(TexFolder);
        EnsureFolder(MatFolder);
        EnsureFolder(PrefabFolder);

        // Textures (generated once; replace the PNG files with your own to change the look)
        var flameTex = MakeTexture("Flame", 64, 128, false, FlamePixel);
        var glowTex = MakeTexture("Glow", 64, 64, false, GlowPixel);
        var smokeTex = MakeTexture("Smoke", 64, 64, false, SmokePixel);
        var sparkTex = MakeTexture("Spark", 32, 32, false, SparkPixel);
        var waxTex = MakeTexture("Wax", 64, 64, true, WaxPixel);

        // Materials
        var waxMat = LitMaterial("CandleWax", waxTex, Color.white, 0.35f);
        var wickMat = LitMaterial("CandleWick", null, new Color(0.08f, 0.06f, 0.05f), 0.1f);
        var flameMat = ParticleMaterial("CandleFlame", flameTex, true, Color.white);
        var glowMat = ParticleMaterial("CandleGlow", glowTex, true, new Color(1f, 0.7f, 0.35f, 1f));
        var smokeMat = ParticleMaterial("CandleSmoke", smokeTex, false, new Color(0.75f, 0.75f, 0.8f, 0.35f));
        var sparkMat = ParticleMaterial("CandleSpark", sparkTex, true, Color.white);

        var root = new GameObject("MagicCandle");
        var candle = root.AddComponent<MagicCandle>();

        var wax = Part(PrimitiveType.Cylinder, "Wax", root.transform, waxMat);
        candle.wax = wax.transform;

        float[] dripAngles = { 0f, 100f, 190f, 285f };
        for (int i = 0; i < dripAngles.Length; i++)
        {
            var drip = Part(PrimitiveType.Capsule, "Drip" + (i + 1), root.transform, waxMat);
            float a = dripAngles[i] * Mathf.Deg2Rad;
            drip.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.03f;
            drip.transform.localScale = new Vector3(0.012f, 0.018f + 0.008f * (i % 2), 0.012f);
        }

        var wick = Part(PrimitiveType.Cylinder, "Wick", root.transform, wickMat);
        wick.transform.localScale = new Vector3(0.004f, 0.008f, 0.004f);

        var flame = Part(PrimitiveType.Quad, "Flame", root.transform, flameMat);
        candle.flame = flame.GetComponent<Renderer>();
        var glow = Part(PrimitiveType.Quad, "Glow", root.transform, glowMat);
        candle.glow = glow.GetComponent<Renderer>();

        candle.smoke = MakeSmoke(root.transform, smokeMat);
        candle.sparkles = MakeSparkles(root.transform, sparkMat);

        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        candle.flameLight = light;

        candle.ApplySettings();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, CandlePrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab.GetComponent<MagicCandle>();
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (type == PrimitiveType.Quad)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return go;
    }

    static ParticleSystem MakeSmoke(Transform parent, Material mat)
    {
        var go = new GameObject("Smoke");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 3f;
        main.startSpeed = 0.06f;
        main.startSize = 0.05f;
        main.startColor = new Color(1f, 1f, 1f, 0.6f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 30;
        main.gravityModifier = -0.01f;
        var em = ps.emission; em.rateOverTime = 3f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 5f; shape.radius = 0.003f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4f));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white));
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 0.6f;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    static ParticleSystem MakeSparkles(Transform parent, Material mat)
    {
        var go = new GameObject("Sparkles");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.025f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 20;
        main.gravityModifier = -0.03f;
        var em = ps.emission; em.rateOverTime = 4f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.03f;
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white));
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 1.2f;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    // Fades in quickly, then out
    static Gradient FadeGradient(Color c)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // ------------------------------------------------------------------ materials

    static Material LitMaterial(string name, Texture2D tex, Color color, float smoothness)
    {
        string path = MatFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // Unlit see-through material for flames, glows, smoke and sparks.
    // additive = glowing (adds light), otherwise normal see-through.
    static Material ParticleMaterial(string name, Texture2D tex, bool additive, Color color)
    {
        string path = MatFolder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = new Material(shader);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);                       // transparent
        m.SetFloat("_Blend", additive ? 2f : 0f);         // 2 = additive, 0 = alpha
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);                          // visible from both sides
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ------------------------------------------------------------------ textures

    static Texture2D MakeTexture(string name, int w, int h, bool repeat, Func<float, float, Color> pixel)
    {
        string path = TexFolder + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel((x + 0.5f) / w, (y + 0.5f) / h));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Smooth(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    // Teardrop flame: white-yellow core, orange edges, a hint of blue at the base.
    static Color FlamePixel(float u, float v)
    {
        float x = (u - 0.5f) * 2f;
        float hw = 1.15f * Mathf.Pow(v, 0.45f) * Mathf.Pow(1f - v, 0.9f) + 1e-4f;
        float d = Mathf.Abs(x) / hw;
        float a = (1f - Smooth(0.55f, 1f, d)) * Smooth(0f, 0.08f, v);
        float core = 1f - Smooth(0f, 0.6f, d + Mathf.Max(0f, v - 0.4f) * 1.3f);
        Color c = Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.85f, 0.45f), 1f - d);
        c = Color.Lerp(c, new Color(1f, 0.98f, 0.92f), core);
        float blue = (1f - Smooth(0f, 0.2f, v)) * (1f - d);
        c = Color.Lerp(c, new Color(0.35f, 0.55f, 1f), blue * 0.6f);
        c.a = a;
        return c;
    }

    static Color GlowPixel(float u, float v)
    {
        float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
        float a = Mathf.Exp(-r * r * 4f) * Mathf.Clamp01(1f - r);
        return new Color(1f, 1f, 1f, a);
    }

    static Color SmokePixel(float u, float v)
    {
        float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
        float n = 0.55f + 0.45f * Mathf.PerlinNoise(u * 4f + 3.1f, v * 4f + 7.7f);
        float a = Mathf.Exp(-r * r * 3f) * Mathf.Clamp01(1f - r) * n;
        return new Color(1f, 1f, 1f, a);
    }

    static Color SparkPixel(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float r2 = x * x + y * y;
        float a = Mathf.Exp(-r2 * 25f) + 0.6f * Mathf.Max(Mathf.Exp(-Mathf.Abs(x) * 30f) * Mathf.Exp(-Mathf.Abs(y) * 5f),
                                                       Mathf.Exp(-Mathf.Abs(y) * 30f) * Mathf.Exp(-Mathf.Abs(x) * 5f));
        return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
    }

    static Color WaxPixel(float u, float v)
    {
        float n = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.6f + Mathf.PerlinNoise(u * 20f, v * 20f) * 0.4f;
        float c = 0.9f + 0.1f * n;
        return new Color(c, c * 0.97f, c * 0.9f, 1f);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
