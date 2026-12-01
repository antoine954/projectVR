using UnityEngine;

// A magic candle: wax body, flickering flame, glow, smoke, optional sparkles, light and floating.
// The flame and glow always face the camera.
// Everything is set in the Inspector. The parts are child objects you can also select and edit:
//   Wax, Wick, Drips, Flame, Glow, Smoke, Sparkles, Light
public class MagicCandle : MonoBehaviour
{
    [Header("Parts (filled in by the builder)")]
    public Transform wax;
    public Renderer flame;
    public Renderer glow;
    public ParticleSystem smoke;
    public ParticleSystem sparkles;
    public Light flameLight;

    [Header("Shape")]
    [Tooltip("Height of the wax body in metres.")]
    [Range(0.05f, 0.6f)] public float height = 0.24f;
    [Tooltip("Radius of the wax body in metres.")]
    [Range(0.01f, 0.1f)] public float radius = 0.03f;
    public Color waxColor = new Color(0.95f, 0.9f, 0.78f);

    [Header("Flame")]
    [ColorUsage(true, true)] public Color flameColor = new Color(1f, 0.75f, 0.35f, 1f);
    [Tooltip("How much the flame size changes when it flickers (0 = steady).")]
    [Range(0f, 0.8f)] public float flicker = 0.25f;
    [Tooltip("How fast it flickers.")]
    [Range(0.5f, 20f)] public float flickerSpeed = 8f;
    [Tooltip("How far the flame leans from side to side, in degrees.")]
    [Range(0f, 25f)] public float sway = 6f;
    [Tooltip("Size of the flame.")]
    [Range(0.3f, 3f)] public float flameSize = 1f;
    [Tooltip("Brightness of the glow around the flame (0 = no glow).")]
    [Range(0f, 2f)] public float glowStrength = 0.6f;

    [Header("Smoke and magic")]
    public bool smokeOn = true;
    [Tooltip("Little magic sparkles drifting up from the flame.")]
    public bool sparklesOn = false;
    [ColorUsage(true, true)] public Color sparkleColor = new Color(0.7f, 0.5f, 1f, 1f);

    [Header("Light (costs performance in VR, use on a few candles only)")]
    public bool lightOn = false;
    [Range(0f, 5f)] public float lightIntensity = 0.8f;
    [Range(0.2f, 6f)] public float lightRange = 2f;

    [Header("Floating")]
    [Tooltip("How far it bobs up and down, in metres (0 = stays still, like a candle on a table).")]
    [Range(0f, 0.3f)] public float floatHeight = 0f;
    [Range(0.05f, 2f)] public float floatSpeed = 0.4f;

    MaterialPropertyBlock block;
    Vector3 basePos;
    float seed;
    Vector3 flameBaseScale = Vector3.one, glowBaseScale = Vector3.one;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void OnValidate() => ApplySettings();

    void Awake()
    {
        seed = Random.Range(0f, 1000f);
        basePos = transform.localPosition;
        ApplySettings();
    }

    // Applies the Inspector settings to the parts (also works outside Play mode).
    public void ApplySettings()
    {
        if (block == null) block = new MaterialPropertyBlock();
        float top = height;
        if (wax != null)
        {
            wax.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);   // a Unity cylinder is 2 m tall
            wax.localPosition = new Vector3(0f, height / 2f, 0f);
            var r = wax.GetComponent<Renderer>();
            if (r != null) { r.GetPropertyBlock(block); block.SetColor(BaseColor, waxColor); r.SetPropertyBlock(block); }
            foreach (Transform child in transform)
                if (child.name.StartsWith("Drip"))
                {
                    var p = child.localPosition;
                    var dir = new Vector3(p.x, 0f, p.z).normalized;
                    child.localPosition = dir * radius * 0.95f + Vector3.up * (top - 0.02f);
                    var dr = child.GetComponent<Renderer>();
                    if (dr != null) { dr.GetPropertyBlock(block); block.SetColor(BaseColor, waxColor); dr.SetPropertyBlock(block); }
                }
            var wick = transform.Find("Wick");
            if (wick != null) wick.localPosition = Vector3.up * (top + 0.008f);
        }
        float flameY = top + 0.045f * flameSize;
        if (flame != null)
        {
            flameBaseScale = new Vector3(0.05f, 0.1f, 1f) * flameSize;
            flame.transform.localPosition = Vector3.up * flameY;
            flame.transform.localScale = flameBaseScale;
            SetColor(flame, flameColor);
        }
        if (glow != null)
        {
            glowBaseScale = Vector3.one * 0.3f * flameSize;
            glow.transform.localPosition = Vector3.up * flameY;
            glow.transform.localScale = glowBaseScale;
            glow.enabled = glowStrength > 0.001f;
            SetColor(glow, flameColor * glowStrength);
        }
        if (smoke != null)
        {
            smoke.transform.localPosition = Vector3.up * (flameY + 0.05f * flameSize);
            var em = smoke.emission; em.enabled = smokeOn;
        }
        if (sparkles != null)
        {
            sparkles.transform.localPosition = Vector3.up * flameY;
            var em = sparkles.emission; em.enabled = sparklesOn;
            var main = sparkles.main; main.startColor = sparkleColor;
        }
        if (flameLight != null)
        {
            flameLight.transform.localPosition = Vector3.up * (flameY + 0.02f);
            flameLight.enabled = lightOn;
            flameLight.range = lightRange;
            flameLight.intensity = lightIntensity;
            flameLight.color = new Color(flameColor.r, flameColor.g, flameColor.b);
        }
    }

    void SetColor(Renderer r, Color c)
    {
        r.GetPropertyBlock(block);
        block.SetColor(BaseColor, c);
        r.SetPropertyBlock(block);
    }

    void Update()
    {
        float t = Time.time;

        // Flicker: two layers of smooth noise, a slow one and a fast one
        float n = Mathf.PerlinNoise(seed, t * flickerSpeed * 0.3f) * 0.6f + Mathf.PerlinNoise(seed + 7f, t * flickerSpeed) * 0.4f;
        float k = 1f + (n - 0.5f) * 2f * flicker;

        if (flame != null)
        {
            // Taller flicker = slightly thinner flame
            flame.transform.localScale = new Vector3(flameBaseScale.x * (1f + (1f - k) * 0.5f), flameBaseScale.y * k, 1f);
        }
        if (glow != null && glow.enabled)
        {
            glow.transform.localScale = glowBaseScale * (0.9f + 0.1f * k);
            SetColor(glow, flameColor * glowStrength * (0.8f + 0.2f * k));
        }
        if (flameLight != null && flameLight.enabled) flameLight.intensity = lightIntensity * (0.85f + 0.15f * k);

        if (floatHeight > 0f)
            transform.localPosition = basePos + Vector3.up * Mathf.Sin((t * floatSpeed + seed) * Mathf.PI * 2f) * floatHeight;
    }

    // Turn the flame and glow to face the camera (staying upright), then lean the flame for the sway.
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        foreach (var r in new[] { flame, glow })
        {
            if (r == null) continue;
            Vector3 toCam = cam.transform.position - r.transform.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 1e-6f) continue;
            r.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }
        if (flame != null && sway > 0f)
        {
            float lean = (Mathf.PerlinNoise(seed + 3f, Time.time * 1.3f) - 0.5f) * 2f * sway;
            flame.transform.Rotate(0f, 0f, lean, Space.Self);
        }
    }
}
