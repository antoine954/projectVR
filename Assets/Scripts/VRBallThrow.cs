using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Throw the bowling ball with a VR controller (real one, or the XR Interaction
// Simulator's fake one).
//
//   Grip (near the ball)   pick it up
//   Trigger                pull the ball into your hand from anywhere
//   Swing, release grip    throw: the hand's speed is the throwing effort, and
//                          TestBall turns that into ball speed based on its weight
//   A (right hand)         next level
//   X (left hand)          previous level
//   Y (left hand)          restart this level (its frame is cleared, all 10 pins come back)
//   B (right hand)         next ball weight
//   Right thumbstick       up / down: throw speed multiplier faster / slower
//                          click: BOOST on / off (fixed 3.5x multiplier while it is on)
//
// Like VRHeadTracking it sets itself up; nothing to add to the scenes. It only does
// something once VRHeadTracking has built the VR rig (headset or simulator running).
public class VRBallThrow : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("VRBallThrow (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<VRBallThrow>();
    }

    public float grabRadius = 0.3f;        // how close the hand must be to grab (m)
    public float velocityWindow = 0.1f;    // average the hand speed over this much time (s)

    class Hand
    {
        public string name;
        public InputAction position, rotation, grip, trigger, primary, secondary, stick, stickClick;
        public bool stickPushed;                // the thumbstick is held past the threshold (one step per push)
        public Transform visual;
        public Transform[] knuckles, middles;   // finger joints (curl around the palm)
        public Transform thumb, thumbTip;
        public float[] fingerLengths;
        public float curl;                      // 0 = open hand, 1 = fist
        // While holding the ball: how far each finger (0-3) and the thumb (4) curls
        // before it touches the ball. Worked out once at the moment of the grab.
        public readonly float[] gripCurl = new float[5];
        public readonly float[] currentCurl = new float[5];
        public Quaternion worldRot = Quaternion.identity;
        // Where the ball's centre sits while held: against the palm.
        public Vector3 holdPoint;
        public readonly Queue<(float t, Vector3 p)> history = new Queue<(float, Vector3)>();
        public Vector3 worldPos;
        public bool tracked;
    }

    Hand[] hands;
    Hand holdingHand;
    TestBall ball;
    LevelStage stage;

    void Awake()
    {
        hands = new[] { MakeHand("LeftHand"), MakeHand("RightHand") };
    }

    Hand MakeHand(string side)
    {
        InputAction Button(string usage, string alias)
        {
            var a = new InputAction($"{side} {usage}", InputActionType.Button);
            a.AddBinding($"<XRController>{{{side}}}/{{{usage}}}");
            a.AddBinding($"<XRController>{{{side}}}/{alias}");
            a.Enable();
            return a;
        }
        var pos = new InputAction($"{side} Position", InputActionType.Value, expectedControlType: "Vector3");
        pos.AddBinding($"<XRController>{{{side}}}/devicePosition");
        pos.AddBinding($"<XRController>{{{side}}}/{{DevicePosition}}");
        pos.Enable();
        var rot = new InputAction($"{side} Rotation", InputActionType.Value, expectedControlType: "Quaternion");
        rot.AddBinding($"<XRController>{{{side}}}/deviceRotation");
        rot.AddBinding($"<XRController>{{{side}}}/{{DeviceRotation}}");
        rot.Enable();
        var stick = new InputAction($"{side} Stick", InputActionType.Value, expectedControlType: "Vector2");
        stick.AddBinding($"<XRController>{{{side}}}/{{Primary2DAxis}}");
        stick.AddBinding($"<XRController>{{{side}}}/thumbstick");
        stick.Enable();
        return new Hand
        {
            name = side,
            position = pos,
            rotation = rot,
            grip = Button("GripButton", "gripPressed"),
            trigger = Button("TriggerButton", "triggerPressed"),
            primary = Button("PrimaryButton", "primaryButton"),
            secondary = Button("SecondaryButton", "secondaryButton"),
            stick = stick,
            stickClick = Button("Primary2DAxisClick", "thumbstickClicked"),
        };
    }

    void OnDestroy()
    {
        foreach (var h in hands)
        {
            h.position.Dispose(); h.rotation.Dispose(); h.grip.Dispose(); h.trigger.Dispose();
            h.primary.Dispose(); h.secondary.Dispose(); h.stick.Dispose(); h.stickClick.Dispose();
        }
    }

    void Update()
    {
        Transform rig = VRHeadTracking.Rig;
        if (rig == null) { SetVisuals(false); return; }
        if (ball == null) ball = FindAnyObjectByType<TestBall>();
        if (ball == null) return;
        if (stage == null) stage = FindAnyObjectByType<LevelStage>();

        foreach (var h in hands)
        {
            h.tracked = h.position.controls.Count > 0;   // a controller for this hand exists
            if (!h.tracked) continue;

            h.worldPos = rig.TransformPoint(h.position.ReadValue<Vector3>());
            h.worldRot = rig.rotation * h.rotation.ReadValue<Quaternion>();
            h.holdPoint = h.worldPos + h.worldRot * BallLocalPosition(h, ball.Radius);
            // Track the hold point (not the controller): flicking the wrist moves the ball too.
            h.history.Enqueue((Time.time, h.holdPoint));
            while (h.history.Count > 2 && Time.time - h.history.Peek().t > velocityWindow)
                h.history.Dequeue();

            UpdateVisual(h, rig);

            // Left hand: X = previous level, Y = restart. Right hand: A = next level, B = next ball weight.
            // (Without the Arena, in a single-track scene, A / X change the weight and B / Y reset the ball and pins.)
            bool left = h.name == "LeftHand";
            if (h.primary.WasPressedThisFrame())
            {
                if (stage == null) ball.NextWeight();
                else if (left) stage.PreviousLevel();
                else stage.NextLevel();
            }
            if (h.secondary.WasPressedThisFrame())
            {
                if (stage == null) { holdingHand = null; ball.ResetBallAndPins(); }
                else if (left) stage.RestartLevel();
                else ball.NextWeight();
            }

            // Right thumbstick: click = BOOST on / off, up / down = ball speed multiplier (one step per push)
            if (!left)
            {
                if (h.stickClick.WasPressedThisFrame()) ball.ToggleBoost();

                float push = h.stick.ReadValue<Vector2>().y;
                if (!h.stickPushed && Mathf.Abs(push) > 0.7f)
                {
                    ball.AdjustSpeedMultiplier(push > 0f ? TestBall.SpeedMultiplierStep : -TestBall.SpeedMultiplierStep);
                    h.stickPushed = true;
                }
                else if (Mathf.Abs(push) < 0.3f) h.stickPushed = false;
            }

            if (holdingHand == null && ball.CanBeGrabbed)
            {
                bool nearBall = Vector3.Distance(h.worldPos, ball.transform.position) <= grabRadius;
                if ((h.grip.WasPressedThisFrame() && nearBall) || h.trigger.WasPressedThisFrame())
                {
                    holdingHand = h;
                    ball.Grab();
                    if (ball.IsHeld) FitFingersToBall(h, ball.Radius);
                }
            }
        }

        if (holdingHand != null)
        {
            if (!ball.IsHeld) { holdingHand = null; return; }   // e.g. reset by keyboard
            ball.MoveWithHand(holdingHand.holdPoint, holdingHand.worldRot);

            bool stillHolding = holdingHand.grip.IsPressed() || holdingHand.trigger.IsPressed();
            if (!stillHolding)
            {
                ball.ReleaseFromHand(HandVelocity(holdingHand));
                holdingHand = null;
            }
        }
    }

    static Vector3 HandVelocity(Hand h)
    {
        if (h.history.Count < 2) return Vector3.zero;
        var oldest = h.history.Peek();
        float dt = Time.time - oldest.t;
        return dt > 1e-4f ? (h.holdPoint - oldest.p) / dt : Vector3.zero;
    }

    // ---------- Cartoon hands ----------
    // Chunky, rounded hands built from spheres and capsules: a palm, four fingers and a
    // thumb. They follow the controller (position and rotation) and close into a fist
    // when you press grip or trigger.

    [Header("Hands")]
    public Color handColor = new Color(1.00f, 0.82f, 0.68f);   // soft skin tone
    [Tooltip("How fast the fingers open and close.")]
    public float curlSpeed = 12f;

    Material handMaterial;

    void UpdateVisual(Hand h, Transform rig)
    {
        if (h.visual == null) BuildHand(h);
        h.visual.gameObject.SetActive(true);
        h.visual.SetPositionAndRotation(h.worldPos, h.worldRot);

        // Holding the ball: each finger closes until it touches the ball.
        // Otherwise: fist while grip/trigger is held, open hand when not.
        bool pressed = h.grip.IsPressed() || h.trigger.IsPressed();
        bool holding = h == holdingHand;
        h.curl = Mathf.MoveTowards(h.curl, pressed ? 1f : 0f, curlSpeed * Time.deltaTime);
        for (int i = 0; i < 5; i++)
        {
            float target = holding ? h.gripCurl[i] : h.curl;
            h.currentCurl[i] = Mathf.MoveTowards(h.currentCurl[i], target, curlSpeed * Time.deltaTime);
        }
        PoseHand(h);
    }

    const float PalmHalfThickness = 0.021f;   // half the palm sphere's X size
    const float FingerThickness = 0.024f;

    // Ball centre in the hand's own space: resting against the palm, slightly toward the fingers.
    static Vector3 BallLocalPosition(Hand h, float radius)
    {
        float s = PalmSide(h);
        float back = -s * 0.018f;
        return new Vector3(back + s * (PalmHalfThickness + radius), 0f, 0.03f);
    }

    // For each finger and the thumb, find the smallest curl at which it touches the ball.
    void FitFingersToBall(Hand h, float radius)
    {
        if (h.visual == null) BuildHand(h);
        Vector3 center = BallLocalPosition(h, radius);
        float contact = radius + FingerThickness * 0.5f;
        const int steps = 40;

        float[] saved = (float[])h.currentCurl.Clone();
        for (int f = 0; f < 5; f++)
        {
            float found = 1f;
            for (int k = 0; k <= steps; k++)
            {
                float c = k / (float)steps;
                h.currentCurl[f] = c;
                PoseHand(h);
                if (FingerTouches(h, f, center, contact)) { found = c; break; }
            }
            h.gripCurl[f] = found;
            h.currentCurl[f] = saved[f];
        }
        PoseHand(h);
    }

    // Samples points along the finger (in the hand's local space) and checks if any reaches the ball.
    static bool FingerTouches(Hand h, int f, Vector3 center, float contact)
    {
        Transform root = h.visual;
        Transform a = f < 4 ? h.knuckles[f] : h.thumb;
        Transform b = f < 4 ? h.middles[f] : h.thumbTip;
        float tipLength = f < 4 ? h.fingerLengths[f] * 0.52f : 0.028f;

        Vector3 pa = root.InverseTransformPoint(a.position);
        Vector3 pb = root.InverseTransformPoint(b.position);
        Vector3 pt = root.InverseTransformPoint(b.TransformPoint(new Vector3(0f, 0f, tipLength)));
        for (int i = 1; i <= 4; i++)
        {
            float t = i / 4f;
            if (Vector3.Distance(Vector3.Lerp(pa, pb, t), center) <= contact) return true;
            if (Vector3.Distance(Vector3.Lerp(pb, pt, t), center) <= contact) return true;
        }
        return false;
    }

    // Controller axes: +Z points forward (where the controller points), +Y up.
    // The palm faces inward: -X for the right hand, +X for the left.
    static float PalmSide(Hand h) => h.name == "RightHand" ? -1f : 1f;

    void BuildHand(Hand h)
    {
        float s = PalmSide(h);
        float back = -s * 0.018f;   // the hand sits a little to the outside of the grip point

        var root = new GameObject($"VR {h.name}").transform;
        h.visual = root;

        // Palm and wrist
        Part(PrimitiveType.Sphere, root, new Vector3(back, 0f, -0.01f), Quaternion.identity, new Vector3(0.042f, 0.085f, 0.09f));
        Part(PrimitiveType.Capsule, root, new Vector3(back, -0.005f, -0.075f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.04f, 0.03f, 0.05f));

        // Fingers, index (top) to pinky (bottom): knuckle -> segment -> middle joint -> segment
        float[] heights = { 0.029f, 0.010f, -0.009f, -0.027f };
        float[] lengths = { 0.062f, 0.068f, 0.062f, 0.050f };
        const float thick = FingerThickness;
        h.fingerLengths = lengths;
        h.knuckles = new Transform[4];
        h.middles = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            float len = lengths[i];
            var knuckle = Joint(root, new Vector3(back, heights[i], 0.028f));
            Segment(knuckle, len * 0.55f, thick);
            var middle = Joint(knuckle, new Vector3(0f, 0f, len * 0.48f));
            Segment(middle, len * 0.52f, thick * 0.95f);
            h.knuckles[i] = knuckle;
            h.middles[i] = middle;
        }

        // Thumb: starts on the palm side near the top, points forward and folds over the index
        h.thumb = Joint(root, new Vector3(back + s * 0.016f, 0.03f, -0.02f));
        Segment(h.thumb, 0.032f, 0.027f);
        h.thumbTip = Joint(h.thumb, new Vector3(0f, 0f, 0.028f));
        Segment(h.thumbTip, 0.028f, 0.025f);

        PoseHand(h);
    }

    void PoseHand(Hand h)
    {
        if (h.knuckles == null) return;
        float s = PalmSide(h);
        // Turning around Y swings the fingers sideways toward the palm.
        for (int i = 0; i < 4; i++)
        {
            float c = h.currentCurl[i];
            float spread = (i - 1.5f) * -4f * (1f - c);   // fingers fan out a little when open
            h.knuckles[i].localRotation = Quaternion.Euler(spread, s * Mathf.Lerp(8f, 85f, c), 0f);
            h.middles[i].localRotation = Quaternion.Euler(0f, s * Mathf.Lerp(5f, 95f, c), 0f);
        }
        float ct = h.currentCurl[4];
        h.thumb.localRotation = Quaternion.Euler(Mathf.Lerp(-25f, 10f, ct), s * Mathf.Lerp(30f, 55f, ct), 0f);
        h.thumbTip.localRotation = Quaternion.Euler(0f, s * Mathf.Lerp(5f, 40f, ct), 0f);
    }

    static Transform Joint(Transform parent, Vector3 localPos)
    {
        var t = new GameObject("Joint").transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    // A rounded finger segment pointing along the joint's +Z.
    void Segment(Transform joint, float length, float thickness)
    {
        Part(PrimitiveType.Capsule, joint, new Vector3(0f, 0f, length * 0.5f), Quaternion.Euler(90f, 0f, 0f),
             new Vector3(thickness, Mathf.Max(length, thickness) * 0.5f, thickness));
    }

    void Part(PrimitiveType type, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());   // purely visual: never bumps the ball or pins
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = scale;

        var r = go.GetComponent<Renderer>();
        if (handMaterial == null) handMaterial = CreateHandMaterial(r.sharedMaterial);
        r.sharedMaterial = handMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Uses the URP Lit material in Resources/VR Hands, so it (and its shader) is always
    // part of the build. The default material Unity puts on a primitive created from
    // code is not a project asset: on the Quest its shader can be missing (drawn magenta)
    // and, with single-pass stereo, the hand then shows up offset/doubled.
    Material CreateHandMaterial(Material fallback)
    {
        var source = Resources.Load<Material>("VR Hands/Cartoon Hand");
        if (source == null)
        {
            Debug.LogWarning("VRBallThrow: Resources/VR Hands/Cartoon Hand material not found, hands may render wrong in VR.");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            source = lit != null ? new Material(lit) : fallback;
        }
        var m = new Material(source) { name = "Cartoon Hand (runtime)" };
        m.enableInstancing = true;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", handColor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", handColor);
        return m;
    }

    void SetVisuals(bool on)
    {
        if (hands == null) return;
        foreach (var h in hands)
            if (h.visual != null) h.visual.gameObject.SetActive(on);
    }
}
