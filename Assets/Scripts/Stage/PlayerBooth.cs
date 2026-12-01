using UnityEngine;
using UnityEngine.UI;

// The player's booth on top of the piston: a metal barrier around the platform and three screens
// on the left, above the barrier.
//   Left screen    side view (isometric) of the whole current track, reframed for each track
//   Middle screen  the scoreboard and the level name
//   Right screen   a camera that follows the ball
// The barrier and screens are rebuilt whenever you change a setting in the Inspector.
// The platform top is this object's position; the platform runs from Z = -Depth to Z = 0 (the lane starts at 0).
[ExecuteAlways]
public class PlayerBooth : MonoBehaviour
{
    [Header("Platform")]
    [Tooltip("Width (X) and depth (Z) of the platform, in metres.")]
    public Vector2 size = new Vector2(2.4f, 2.4f);

    [Header("Barrier")]
    [Range(1, 5)] public int bars = 3;
    [Tooltip("Height of the top bar above the platform.")]
    [Range(0.4f, 1.6f)] public float barrierHeight = 1.05f;
    [Range(0.01f, 0.06f)] public float barRadius = 0.022f;
    [Range(0.02f, 0.08f)] public float postRadius = 0.035f;
    [Tooltip("Inset of the barrier from the platform edge.")]
    public float inset = 0.06f;
    public bool leftSide = true, rightSide = true, backSide = true;
    [Tooltip("A barrier across the front too (the side facing the lane). Usually off so the player can throw.")]
    public bool frontSide = false;
    public Material metal;

    [Header("Screens")]
    [Range(0.6f, 2.5f)] public float screenWidth = 1.2f;
    [Tooltip("Height of the screen centres above the platform.")]
    public float screenHeight = 1.85f;
    [Tooltip("How far outside the left barrier the screens are.")]
    public float screenOutside = 0.25f;
    public float screenGap = 0.1f;
    [Tooltip("Where the player's head is (used to turn the screens towards them).")]
    public Vector3 headPosition = new Vector3(0f, 1.7f, -1.5f);
    public Material frameMaterial;
    public Material displayMaterial;

    [Header("Track overview camera (left screen)")]
    [Tooltip("Tilt of the view, degrees down.")]
    [Range(0f, 80f)] public float overviewPitch = 30f;
    [Tooltip("Direction of the view, degrees. 90 = from the left side looking right.")]
    public float overviewYaw = 90f;
    [Tooltip("Extra space around the track in the picture, in metres.")]
    public float overviewMargin = 0.6f;
    [Tooltip("Film a clean copy of the level prefab instead of the real track, so the room, the iris floor and the trench are not in the picture.")]
    public bool overviewShowsPrefabCopy = true;
    [Tooltip("Where the copy is placed. Far from the Arena, so nothing else is in the picture.")]
    public Vector3 overviewCopyOrigin = new Vector3(0f, 0f, 5000f);
    [Tooltip("Draw the copy with flat, unlit materials (same colours and textures). The Arena is dark and the copy is far from its lights, so lit materials would come out black.")]
    public bool overviewUnlit = true;
    [Tooltip("Makes the unlit colours a little lighter, since they get no light.")]
    [Range(1f, 2f)] public float overviewBrightness = 1.3f;
    [Tooltip("Colour behind the track on the overview screen. Mid-tone, so both the wood and the white plastic stand out.")]
    public Color overviewBackdrop = new Color(0.30f, 0.36f, 0.46f);

    [Header("Ball pedestal (left side, under the screens)")]
    [Tooltip("The ball waits on a pedestal beside the player, at hand height, instead of at the start of the track.")]
    public bool ballPedestal = true;
    [Tooltip("Where the pedestal stands on the platform: x (left is negative) and z, in metres. The platform top is height 0.")]
    public Vector2 pedestalPosition = new Vector2(-0.7f, -1.3f);
    [Tooltip("Height of the pedestal top above the platform, in metres.")]
    public float pedestalHeight = 0.95f;
    public float pedestalRadius = 0.17f;

    [Header("Ball camera (right screen)")]
    public Transform ball;
    public float followDistance = 2.2f;
    public float followHeight = 0.9f;
    [Tooltip("How far ahead of the ball the camera looks.")]
    public float lookAhead = 1.5f;
    [Tooltip("Smaller = the camera catches up with the ball faster.")]
    [Range(0.02f, 1f)] public float followSmoothing = 0.15f;
    [Tooltip("The camera stops following this far before the head pin, and watches the pins fall.")]
    public float stopBeforePins = 1.2f;

    [Header("Picture quality")]
    public Vector2Int resolution = new Vector2Int(640, 360);

    Transform generated;
    // NonSerialized: otherwise Unity restores the old 3-slot array after a script reload and screens[3] throws.
    [System.NonSerialized] Transform[] screens = new Transform[4];   // 0 left (overview), 1 middle (score), 2 right (ball), 3 the controls (on the right side of the platform)
    Camera overviewCam, ballCam;
    ScoreBoard board;
    Text title;
    Vector3 followVel, lastBallPos, followDir = Vector3.forward;
    Transform pins;
    GameObject overviewCopy;   // the clean copy of the level shown on the overview screen
    readonly System.Collections.Generic.List<Material> overviewMaterials = new System.Collections.Generic.List<Material>();
    bool frozen;   // stopped near the pins

    float ScreenH => screenWidth * 9f / 16f;

    // ------------------------------------------------------------------ build

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && !Application.isPlaying) Rebuild(); };
    }
#endif

    void OnEnable()
    {
        if (transform.Find("Generated") == null) Rebuild();
        FindScreens();
    }

    void FindScreens()
    {
        if (screens == null || screens.Length < 4) screens = new Transform[4];
        generated = transform.Find("Generated");
        if (generated == null) return;
        screens[0] = generated.Find("Screen_TrackView");
        screens[1] = generated.Find("Screen_Score");
        screens[2] = generated.Find("Screen_BallCam");
        // The controls screen was added later: build it into a booth that was generated without it
        screens[3] = generated.Find("Screen_Controls");
        if (screens[3] == null) screens[3] = ControlsScreen();
        // The pedestal was added later too
        if (ballPedestal && generated.Find("Pedestal") == null) Pedestal();
    }

    // Where the ball waits: on top of the pedestal. A world position, so it moves with the piston.
    public Vector3 BallSpot
    {
        get
        {
            var testBall = ball != null ? ball.GetComponent<TestBall>() : null;
            float radius = testBall != null ? testBall.Radius : 0.108f;
            return transform.TransformPoint(new Vector3(pedestalPosition.x, pedestalHeight + radius, pedestalPosition.y));
        }
    }

    // A short column with a round plate on top, where the ball waits
    Transform Pedestal()
    {
        var root = new GameObject("Pedestal").transform;
        root.SetParent(generated, false);
        root.localPosition = new Vector3(pedestalPosition.x, 0f, pedestalPosition.y);

        const float plate = 0.05f;
        float column = Mathf.Max(0.1f, pedestalHeight - plate);

        var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // a cylinder primitive is 2 m tall, 1 m wide
        stem.name = "Column";
        stem.transform.SetParent(root, false);
        stem.transform.localPosition = new Vector3(0f, column / 2f, 0f);
        stem.transform.localScale = new Vector3(pedestalRadius * 1.2f, column / 2f, pedestalRadius * 1.2f);
        DestroyCollider(stem);

        var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        top.name = "Plate";
        top.transform.SetParent(root, false);
        top.transform.localPosition = new Vector3(0f, pedestalHeight - plate / 2f, 0f);
        top.transform.localScale = new Vector3(pedestalRadius * 2f, plate / 2f, pedestalRadius * 2f);
        DestroyCollider(top);

        if (metal != null)
        {
            stem.GetComponent<MeshRenderer>().sharedMaterial = metal;
            top.GetComponent<MeshRenderer>().sharedMaterial = metal;
        }
        return root;
    }

    // On the right side of the platform, same style as the three screens on the left
    Transform ControlsScreen()
    {
        return Screen("Screen_Controls", new Vector3(size.x / 2f + screenOutside, screenHeight, -size.y / 2f));
    }

    public void Rebuild()
    {
        if (screens == null || screens.Length < 4) screens = new Transform[4];
        var old = transform.Find("Generated");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
        }
        generated = new GameObject("Generated").transform;
        generated.SetParent(transform, false);

        // Barrier
        float hw = size.x / 2f - inset, z0 = -size.y + inset, z1 = -inset;
        var corners = new[] { new Vector3(-hw, 0f, z0), new Vector3(hw, 0f, z0), new Vector3(hw, 0f, z1), new Vector3(-hw, 0f, z1) };
        // sides: back (0-1), right (1-2), front (2-3), left (3-0)
        bool[] on = { backSide, rightSide, frontSide, leftSide };
        var posts = new System.Collections.Generic.HashSet<int>();
        for (int s = 0; s < 4; s++)
        {
            if (!on[s]) continue;
            Vector3 a = corners[s], b = corners[(s + 1) % 4];
            for (int i = 1; i <= bars; i++)
            {
                float h = barrierHeight * i / bars;
                Rod("Bar", a + Vector3.up * h, b + Vector3.up * h, barRadius, metal);
            }
            posts.Add(s); posts.Add((s + 1) % 4);
        }
        foreach (int p in posts)
            Rod("Post", corners[p], corners[p] + Vector3.up * (barrierHeight + 0.03f), postRadius, metal);

        // Screens, on the left above the barrier, in a row along the platform, turned to face the player
        float x = -size.x / 2f - screenOutside;
        float midZ = -size.y / 2f;
        float step = screenWidth + screenGap;
        screens[0] = Screen("Screen_TrackView", new Vector3(x, screenHeight, midZ - step));
        screens[1] = Screen("Screen_Score", new Vector3(x, screenHeight, midZ));
        screens[2] = Screen("Screen_BallCam", new Vector3(x, screenHeight, midZ + step));
        screens[3] = ControlsScreen();
        if (ballPedestal) Pedestal();
    }

    Transform Rod(string name, Vector3 a, Vector3 b, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(generated, false);
        go.transform.localPosition = (a + b) / 2f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        go.transform.localScale = new Vector3(radius * 2f, (b - a).magnitude / 2f, radius * 2f);
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    Transform Screen(string name, Vector3 localPos)
    {
        var s = new GameObject(name).transform;
        s.SetParent(generated, false);
        s.localPosition = localPos;
        // Forward points away from the player (the side they look at)
        Vector3 away = localPos - headPosition; away.y = 0f;
        s.localRotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = "Frame";
        frame.transform.SetParent(s, false);
        frame.transform.localPosition = new Vector3(0f, 0f, 0.03f);
        frame.transform.localScale = new Vector3(screenWidth + 0.08f, ScreenH + 0.08f, 0.04f);
        DestroyCollider(frame);
        if (frameMaterial != null) frame.GetComponent<MeshRenderer>().sharedMaterial = frameMaterial;

        var display = GameObject.CreatePrimitive(PrimitiveType.Quad);
        display.name = "Display";
        display.transform.SetParent(s, false);
        display.transform.localScale = new Vector3(screenWidth, ScreenH, 1f);
        DestroyCollider(display);
        if (displayMaterial != null) display.GetComponent<MeshRenderer>().sharedMaterial = displayMaterial;

        // A short pole from the screen down to the barrier, so it does not float
        Rod("Pole", localPos + Vector3.down * (ScreenH / 2f + 0.04f), new Vector3(localPos.x, barrierHeight, localPos.z), 0.02f, metal)
            .SetParent(generated, true);
        return s;
    }

    static void DestroyCollider(GameObject go)
    {
        var c = go.GetComponent<Collider>();
        if (c == null) return;
        if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
    }

    // ------------------------------------------------------------------ play

    void Start()
    {
        if (!Application.isPlaying) return;
        FindScreens();
        overviewCam = MakeCamera("TrackOverviewCamera", screens[0], true);
        if (overviewCam != null && overviewShowsPrefabCopy)
        {
            overviewCam.clearFlags = CameraClearFlags.SolidColor;
            overviewCam.backgroundColor = overviewBackdrop;
        }
        ballCam = MakeCamera("BallCamera", screens[2], false);
        if (ball != null) lastBallPos = ball.position;
        MakeTitle();
        if (screens[3] != null) ControlsPanel.Create(screens[3], screenWidth, ScreenH);
    }

    Camera MakeCamera(string name, Transform screen, bool orthographic)
    {
        if (screen == null) return null;
        var rt = new RenderTexture(resolution.x, resolution.y, 24) { name = name + "_Picture" };
        var go = new GameObject(name);
        var cam = go.AddComponent<Camera>();
        cam.orthographic = orthographic;
        cam.fieldOfView = 55f;
        cam.targetTexture = rt;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;

        var display = screen.Find("Display");
        if (display != null)
        {
            var r = display.GetComponent<MeshRenderer>();
            var mat = new Material(r.sharedMaterial != null ? r.sharedMaterial : new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            mat.SetTexture("_BaseMap", rt);
            mat.SetColor("_BaseColor", Color.white);
            r.material = mat;
        }
        return cam;
    }

    void MakeTitle()
    {
        var anchor = screens[1];
        if (anchor == null) return;
        var go = new GameObject("LevelTitle", typeof(RectTransform));
        go.transform.SetParent(anchor, false);
        go.transform.localPosition = new Vector3(0f, ScreenH * 0.32f, -0.012f);
        go.transform.localScale = Vector3.one * (screenWidth / 1000f);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)go.transform).sizeDelta = new Vector2(1000f, 120f);
        title = go.AddComponent<Text>();
        title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title.fontSize = 64;
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color(0.85f, 0.75f, 1f);
        title.text = "";
    }

    // Swaps every material of the copy for a flat, unlit one with the same colour and texture, so the
    // overview screen shows the track however dark the Arena is. The shader is the one of the booth's
    // own screen material, which is certain to be in a build.
    void MakeOverviewUnlit(GameObject copy)
    {
        foreach (var m in overviewMaterials) if (m != null) Destroy(m);
        overviewMaterials.Clear();

        Shader shader = displayMaterial != null ? displayMaterial.shader : Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;

        var made = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (var r in copy.GetComponentsInChildren<Renderer>())
        {
            if (r is LineRenderer || r is ParticleSystemRenderer) continue;
            var from = r.sharedMaterials;
            var to = new Material[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                var source = from[i];
                if (source == null) continue;
                if (!made.TryGetValue(source, out var flat))
                {
                    flat = new Material(shader) { name = source.name + " (overview)" };
                    Color c = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
                    flat.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * overviewBrightness),
                                                          Mathf.Min(1f, c.g * overviewBrightness),
                                                          Mathf.Min(1f, c.b * overviewBrightness), 1f));
                    if (source.HasProperty("_BaseMap"))
                    {
                        flat.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                        flat.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                        flat.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                    }
                    made[source] = flat;
                    overviewMaterials.Add(flat);
                }
                to[i] = flat;
            }
            r.sharedMaterials = to;
        }
    }

    // A display-only copy of the level prefab for the overview screen, far from the Arena.
    // Returns its bounds. The copy has no pins and no Rift controller, and its colliders are off.
    // The track scripts stay: they build the track meshes when they start (the prefab does not
    // hold them), and the moving obstacles keep moving, so the picture shows them.
    Bounds MakeOverviewCopy(GameObject levelPrefab)
    {
        if (overviewCopy != null) Destroy(overviewCopy);

        // Built under an inactive parent, at its final position, so nothing in the prefab starts
        // (Awake, Start) before the parts that must not run have been removed.
        var holder = new GameObject("TrackOverviewHolder");
        holder.SetActive(false);
        holder.transform.SetPositionAndRotation(overviewCopyOrigin, transform.rotation);
        var copy = Instantiate(levelPrefab, holder.transform, false);
        copy.name = "TrackOverviewCopy";

        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (script is PinRack || script is PinSettleDetector || script is RiftController) DestroyImmediate(script);
        foreach (var col in copy.GetComponentsInChildren<Collider>(true)) col.enabled = false;

        copy.transform.SetParent(null, true);   // now it is active and starts, in place
        Destroy(holder);
        overviewCopy = copy;
        if (overviewUnlit) MakeOverviewUnlit(copy);

        bool any = false;
        var bounds = new Bounds(overviewCopyOrigin, Vector3.zero);
        foreach (var r in copy.GetComponentsInChildren<Renderer>())
        {
            if (r is LineRenderer || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    // Called by LevelStage when a new track is in place. pinRack = the new track's pins.
    // levelPrefab = the level's prefab; the overview screen shows a clean copy of it.
    public void OnLevelArrived(Bounds trackBounds, string levelName, Transform pinRack, GameObject levelPrefab = null)
    {
        pins = pinRack;
        frozen = false;
        if (title != null) title.text = levelName.ToUpperInvariant();
        if (overviewCam == null) return;

        if (overviewShowsPrefabCopy && levelPrefab != null) trackBounds = MakeOverviewCopy(levelPrefab);

        Quaternion rot = Quaternion.Euler(overviewPitch, overviewYaw, 0f);
        Vector3 c = trackBounds.center, e = trackBounds.extents;
        float mx = 0f, my = 0f, mz = 0f;
        for (int i = 0; i < 8; i++)
        {
            var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            Vector3 local = Quaternion.Inverse(rot) * (corner - c);
            mx = Mathf.Max(mx, Mathf.Abs(local.x));
            my = Mathf.Max(my, Mathf.Abs(local.y));
            mz = Mathf.Max(mz, Mathf.Abs(local.z));
        }
        float aspect = (float)resolution.x / resolution.y;
        overviewCam.orthographicSize = Mathf.Max(my, mx / aspect) + overviewMargin;
        // Orthographic: distance does not change the picture, so stay just outside the track.
        // (Further away, the room's walls would end up between the camera and the track.)
        float back = mz + 0.5f;
        overviewCam.transform.SetPositionAndRotation(c - rot * Vector3.forward * back, rot);
        overviewCam.nearClipPlane = 0.01f;
        overviewCam.farClipPlane = back + mz + 2f;
    }

    void Update()
    {
        if (!Application.isPlaying) return;

        // The scoreboard is created by the game once the first track is up: put it on the middle screen
        if (board == null && screens[1] != null)
        {
            board = FindAnyObjectByType<ScoreBoard>();
            if (board != null)
            {
                board.transform.SetParent(screens[1], false);
                board.transform.localPosition = new Vector3(0f, -ScreenH * 0.08f, -0.012f);
                board.transform.localRotation = Quaternion.identity;
                var rt = (RectTransform)board.transform;
                float w = rt.sizeDelta.x > 1f ? rt.sizeDelta.x : 1220f;
                board.transform.localScale = Vector3.one * (screenWidth * 0.96f / w);
            }
        }
    }

    void LateUpdate()
    {
        if (!Application.isPlaying || ballCam == null || ball == null) return;

        // Direction the ball is travelling (from its movement, so it also works during the Rift ride)
        Vector3 moved = ball.position - lastBallPos;
        lastBallPos = ball.position;
        if (moved.sqrMagnitude > 1e-6f && Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.3f)
        {
            Vector3 d = moved; d.y *= 0.3f;   // follow mostly horizontally, so loops do not flip the camera
            followDir = Vector3.Slerp(followDir, d.normalized, 1f - Mathf.Exp(-Time.deltaTime * 4f));
        }
        else if (moved.sqrMagnitude < 1e-8f)
        {
            // Ball waiting: look down the lane
            followDir = Vector3.Slerp(followDir, transform.forward, 1f - Mathf.Exp(-Time.deltaTime * 2f));
        }

        var t = ballCam.transform;

        // Near the pins: stop and watch them. Follow again once the ball is back with the player.
        if (pins != null)
        {
            Vector3 toPins = pins.position - ball.position; toPins.y = 0f;
            bool reachedPins = toPins.magnitude < stopBeforePins || Vector3.Dot(toPins, pins.forward) < 0f;
            bool waiting = moved.sqrMagnitude < 1e-8f;
            if (!frozen && reachedPins && !waiting) frozen = true;
            else if (frozen && waiting && toPins.magnitude > stopBeforePins + 3f) frozen = false;
        }

        if (frozen)
        {
            Vector3 look = pins.position + Vector3.up * 0.3f + pins.forward * 0.4f;
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(look - t.position, Vector3.up),
                                          1f - Mathf.Exp(-Time.deltaTime * 6f));
            followVel = Vector3.zero;
            return;
        }

        Vector3 desired = ball.position - followDir * followDistance + Vector3.up * followHeight;
        t.position = Vector3.SmoothDamp(t.position, desired, ref followVel, followSmoothing);
        t.rotation = Quaternion.LookRotation((ball.position + followDir * lookAhead) - t.position, Vector3.up);
    }

    void OnDestroy()
    {
        if (overviewCopy != null) Destroy(overviewCopy);
        foreach (var m in overviewMaterials) if (m != null) Destroy(m);
        foreach (var cam in new[] { overviewCam, ballCam })
            if (cam != null)
            {
                if (cam.targetTexture != null) cam.targetTexture.Release();
                Destroy(cam.gameObject);
            }
    }
}
