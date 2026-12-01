using UnityEngine;
using UnityEngine.InputSystem;

// Keyboard test throw, until the real VR throw exists.
//   Left / Right arrows   move the ball sideways on the lane
//   J / L                 turn the throw angle left / right
//   Up / Down arrows      change the speed
//   1 / 2 / 3             light / medium / heavy ball
//   Enter                 throw
//   R                     new game (ball and pins reset, score cleared)
public class TestBall : MonoBehaviour
{
    public PinRack rack;
    public float speed = 7f;
    public float sidewaysSpeed = 0f;

    [Header("Aim (before the throw)")]
    [Tooltip("Sideways start position on the lane, in metres. Negative = left.")]
    [Range(-0.4f, 0.4f)] public float offset = 0f;
    [Tooltip("Throw angle in degrees. Positive = to the right.")]
    [Range(-30f, 30f)] public float aimAngle = 0f;
    public bool showAimLine = true;

    [System.Serializable]
    public struct BallWeight
    {
        public string name;
        public float mass;   // kg (pins are 1.5 kg)
        public Color color;  // only used if no material is found
        [Tooltip("Leave empty to use Resources/Bowling Balls/Ball <name>.")]
        public Material material;
    }

    [Header("Ball weights (keys 1 / 2 / 3)")]
    public BallWeight[] weights =
    {
        new BallWeight { name = "Light",  mass = 3.0f, color = new Color(0.30f, 0.75f, 1.00f) },
        new BallWeight { name = "Medium", mass = 5.5f, color = new Color(0.20f, 0.80f, 0.30f) },
        new BallWeight { name = "Heavy",  mass = 7.25f, color = new Color(0.85f, 0.20f, 0.20f) },
    };
    public int weightIndex = 1;

    [Tooltip("On: every throw uses the same effort, so a light ball leaves faster and a heavy ball slower (like a real throw). " +
             "Off: every ball leaves at exactly 'Speed'.")]
    public bool sameThrowEffort = true;
    [Tooltip("'Speed' is the speed of a ball of this weight; other weights are scaled from it.")]
    public float referenceMass = 5.5f;
    Renderer ballRenderer;

    Rigidbody rb;
    Vector3 startPos;
    Quaternion startRot;
    bool launched;      // let go / thrown (physics running)
    bool committed;     // rolled far enough toward the pins: this roll counts
    bool held;          // in a VR hand (see VRBallThrow)
    LineRenderer aimLine;
    GUIStyle style;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // Unity limits how fast a body can spin (50 radians per second by default, about 8 turns per second).
        // For our 0.22 m ball that caps rolling at about 5.5 m/s, so faster balls skid instead of roll
        // and hop randomly on curves. 300 allows proper rolling up to about 33 m/s.
        rb.maxAngularVelocity = 300f;

        startPos = transform.position;
        startRot = transform.rotation;
        rb.isKinematic = true; // held still until the throw
        // More solver iterations so the ball/pin weight difference shows up properly
        // in collisions (the project default of 1 velocity iteration is quite soft).
        rb.solverIterations = 12;
        rb.solverVelocityIterations = 8;
        ballRenderer = GetComponent<Renderer>();
        SetWeight(weightIndex);
        CreateAimLine();
        PlaceAtStart();
    }

    void Update()
    {
        CheckLooseBall();

        var kb = Keyboard.current;
        if (kb == null) return;

        if (!launched && !held)
        {
            float dt = Time.deltaTime;
            if (kb.leftArrowKey.isPressed) offset -= 0.5f * dt;
            if (kb.rightArrowKey.isPressed) offset += 0.5f * dt;
            if (kb.jKey.isPressed) aimAngle -= 15f * dt;
            if (kb.lKey.isPressed) aimAngle += 15f * dt;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SetWeight(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SetWeight(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SetWeight(2);
            if (kb.upArrowKey.wasPressedThisFrame) speed += 0.5f;
            if (kb.downArrowKey.wasPressedThisFrame) speed = Mathf.Max(0.5f, speed - 0.5f);
            offset = Mathf.Clamp(offset, -0.4f, 0.4f);
            aimAngle = Mathf.Clamp(aimAngle, -30f, 30f);
            PlaceAtStart();

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Launch();
        }

        if (kb.leftBracketKey.wasPressedThisFrame) AdjustSpeedMultiplier(-SpeedMultiplierStep);
        if (kb.rightBracketKey.wasPressedThisFrame) AdjustSpeedMultiplier(SpeedMultiplierStep);
        if (kb.bKey.wasPressedThisFrame) ToggleBoost();

        if (kb.rKey.wasPressedThisFrame) ResetAll();
        UpdateAimLine();
    }

    // Raises or lowers the speed multiplier by 'step', in quarter steps between 0.5 and 6.
    public void AdjustSpeedMultiplier(float step)
    {
        releaseSpeedMultiplier = Mathf.Clamp(Mathf.Round((releaseSpeedMultiplier + step) / SpeedMultiplierStep) * SpeedMultiplierStep, 0.5f, 6f);
    }

    public void SetWeight(int index)
    {
        if (weights == null || weights.Length == 0) return;
        weightIndex = Mathf.Clamp(index, 0, weights.Length - 1);
        rb.mass = weights[weightIndex].mass;
        if (ballRenderer == null) return;
        var w = weights[weightIndex];
        var mat = w.material != null ? w.material : Resources.Load<Material>($"Bowling Balls/Ball {w.name}");
        if (mat != null) ballRenderer.sharedMaterial = mat;
        else ballRenderer.material.color = w.color;
    }

    string WeightLabel => weights != null && weights.Length > 0
        ? $"{weights[weightIndex].name} {weights[weightIndex].mass:0.0} kg" : $"{rb.mass:0.0} kg";

    // Same effort = same energy: 1/2 m v^2 stays constant, so v scales with sqrt(refMass / m).
    // The heavy ball is slower but carries more momentum, so it knocks pins harder and
    // gets pushed off its line less; the light one is quick but deflects off the pins.
    float LaunchSpeed => sameThrowEffort && rb.mass > 0f
        ? speed * Mathf.Sqrt(referenceMass / rb.mass)
        : speed;

    Vector3 AimDirection => Quaternion.Euler(0f, aimAngle, 0f) * Vector3.forward;

    void PlaceAtStart()
    {
        transform.position = startPos + Vector3.right * offset;
    }

    void OnEnable() => GameEvents.OnBallReturn += ResetBall;
    void OnDisable() => GameEvents.OnBallReturn -= ResetBall;

    void Launch()
    {
        var game = BowlingGame.Instance;
        if (game != null && !game.CanThrow) return;
        if (rack == null) return;   // no track yet (Arena: the first track is still coming up)
        if (hasLaunchPosition) transform.position = launchPosition + Vector3.right * offset;   // the ball waits on the pedestal; a keyboard throw starts at the track
        launched = true;
        rb.isKinematic = false;
        rb.linearVelocity = AimDirection * LaunchSpeed + Vector3.right * sidewaysSpeed;
        rb.angularVelocity = Vector3.zero;
        Commit();
    }

    // ---------- VR hand throw (called by VRBallThrow) ----------

    [Header("VR hand throw")]
    [Tooltip("Hand speeds above this are capped, so a wild flick can't fire the ball unrealistically fast (m/s).")]
    public float maxHandSpeed = 10f;
    [Tooltip("Multiplies the hand speed. Raise it if throws feel weak in the simulator.")]
    public float throwStrength = 1f;
    [Tooltip("Multiplies the ball's speed once it has left the hand, so an ordinary roll crosses the lane quickly. " +
             "Changed in the game with the right thumbstick (VR) or [ and ] (keyboard).")]
    public float releaseSpeedMultiplier = 1.5f;
    public const float SpeedMultiplierStep = 0.25f;
    [Tooltip("BOOST: while it is on, throws use this multiplier instead of the one above. " +
             "Toggled with a click of the right thumbstick (VR) or B (keyboard).")]
    public float boostMultiplier = 3.5f;

    public bool BoostActive { get; private set; }
    // The multiplier a throw uses right now.
    public float EffectiveSpeedMultiplier => BoostActive ? boostMultiplier : releaseSpeedMultiplier;
    public void ToggleBoost() => BoostActive = !BoostActive;
    [Tooltip("The ball never leaves the hand faster than this (m/s). Very fast balls can pass through pins and the lane.")]
    public float maxBallSpeed = 20f;
    [Tooltip("A released ball only counts as a roll once it has travelled this far toward the pins (m). " +
             "Before that it is just dropped, and you can pick it up again.")]
    public float commitDistance = 1.5f;
    [Tooltip("A dropped ball that falls this far below its start (off the edge) comes back to the start (m).")]
    public float fallResetDepth = 3f;

    // Released, but not yet rolled far enough toward the pins to count.
    public bool IsLoose => launched && !committed;

    public bool CanBeGrabbed
    {
        get
        {
            var game = BowlingGame.Instance;
            return !held && (!launched || IsLoose) && (game == null || game.CanThrow);
        }
    }
    public bool IsHeld => held;

    // Ball radius in metres (from its collider, else its mesh).
    public float Radius
    {
        get
        {
            var sc = GetComponent<SphereCollider>();
            Vector3 ls = transform.lossyScale;
            float scale = Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z));
            if (sc != null) return sc.radius * scale;
            return ballRenderer != null ? ballRenderer.bounds.extents.x : 0.108f;
        }
    }

    Quaternion heldRotationOffset;   // ball rotation relative to the hand, kept while held
    bool heldRotationSet;
    public float LastThrowSpeed { get; private set; }

    public void Grab()
    {
        if (!CanBeGrabbed) return;
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        held = true;
        heldRotationSet = false;
        launched = false;   // picking a dropped ball back up cancels that drop
        rb.isKinematic = true;
        GameEvents.OnBallGrabbed?.Invoke(transform.position);
    }

    public void MoveWithHand(Vector3 position)
    {
        if (held) transform.position = position;
    }

    // Follows the hand and turns with it, keeping the angle it had when grabbed.
    public void MoveWithHand(Vector3 position, Quaternion handRotation)
    {
        if (!held) return;
        if (!heldRotationSet)
        {
            heldRotationOffset = Quaternion.Inverse(handRotation) * transform.rotation;
            heldRotationSet = true;
        }
        transform.SetPositionAndRotation(position, handRotation * heldRotationOffset);
    }

    // The hand's speed is the throwing effort. With 'Same Throw Effort' on, the same
    // swing sends a light ball off faster and a heavy ball slower (same rule as the
    // keyboard throw: a ball of 'Reference Mass' leaves at the hand's speed).
    public void ReleaseFromHand(Vector3 handVelocity)
    {
        if (!held) return;
        held = false;

        float handSpeed = Mathf.Min(handVelocity.magnitude, maxHandSpeed) * throwStrength;
        float ballSpeed = sameThrowEffort && rb.mass > 0f ? handSpeed * Mathf.Sqrt(referenceMass / rb.mass) : handSpeed;
        Vector3 dir = handVelocity.sqrMagnitude > 1e-6f ? handVelocity.normalized : Vector3.zero;

        // A real throw leaves faster (releaseSpeedMultiplier). Just letting go (below 0.3 m/s) is a drop and keeps its speed.
        if (ballSpeed >= 0.3f) ballSpeed = Mathf.Min(ballSpeed * EffectiveSpeedMultiplier, maxBallSpeed);
        LastThrowSpeed = ballSpeed;

        // The ball is now free. It only counts as a roll once it rolls far enough toward
        // the pins (see CheckLooseBall); if you just drop it, pick it up again.
        launched = true;
        committed = false;
        rb.isKinematic = false;
        rb.linearVelocity = dir * ballSpeed;
        rb.angularVelocity = Vector3.zero;
    }

    // Towards the pins, flat.
    Vector3 LaneDirection
    {
        get
        {
            Vector3 d = rack != null ? rack.transform.position - startPos : Vector3.forward;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }
    }

    void CheckLooseBall()
    {
        if (!IsLoose) return;

        float progress = Vector3.Dot(transform.position - startPos, LaneDirection);
        if (progress >= commitDistance && rack != null) Commit();   // no rack yet (Arena): stays loose
        else if (transform.position.y < startPos.y - fallResetDepth) ResetBall();   // fell off the edge
    }

    void Commit()
    {
        committed = true;
        rack.GetComponent<PinSettleDetector>().StartWatching();
    }

    // B / Y in VR: same as R on the keyboard.
    public void ResetBallAndPins() => ResetAll();

    public void NextWeight()
    {
        if (CanBeGrabbed) SetWeight((weightIndex + 1) % weights.Length);
    }

    // R: new game (or just re-rack if there is no BowlingGame).
    void ResetAll()
    {
        var game = BowlingGame.Instance;
        if (game != null) { game.NewGame(); return; }
        ResetBall();
        rack.SpawnPins();
    }

    // Moves the spot the ball is thrown from. Used by LevelStage when a new track comes up
    // and the player's platform moves to its start height.
    // Where a keyboard throw (Enter) starts, when the ball waits somewhere else (the Arena's pedestal).
    Vector3 launchPosition;
    bool hasLaunchPosition;
    public void SetKeyboardLaunchPosition(Vector3 position)
    {
        launchPosition = position;
        hasLaunchPosition = true;
    }

    public void SetStartPosition(Vector3 position)
    {
        startPos = position;
        if (!launched) PlaceAtStart();
    }

    // Brings the ball back to the start for the next roll (pins untouched).
    public void ResetBall()
    {
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = true;
        launched = false;
        committed = false;
        held = false;
        transform.rotation = startRot;
        PlaceAtStart();
    }

    void CreateAimLine()
    {
        var go = new GameObject("AimLine");
        aimLine = go.AddComponent<LineRenderer>();
        aimLine.useWorldSpace = true;
        aimLine.positionCount = 2;
        aimLine.widthMultiplier = 0.02f;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) aimLine.material = new Material(shader);
        aimLine.startColor = aimLine.endColor = Color.yellow;
    }

    void UpdateAimLine()
    {
        if (aimLine == null) return;
        aimLine.enabled = showAimLine && !launched && !held;
        if (!aimLine.enabled) return;
        Vector3 p = transform.position;
        aimLine.SetPosition(0, p);
        aimLine.SetPosition(1, p + AimDirection * 3f);
    }

    void OnGUI()
    {
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        GUI.Label(new Rect(10, 10, 900, 30),
            $"Position {offset:+0.00;-0.00} m    Angle {aimAngle:+0;-0} deg    Speed {LaunchSpeed:0.0} m/s    Ball {WeightLabel}", style);
        GUI.Label(new Rect(10, 35, 900, 30),
            "Arrows Left/Right move    J / L angle    Arrows Up/Down speed    1/2/3 weight    [ ] throw speed    B boost    Enter throw    R new game", style);
        if (VRHeadTracking.Rig != null)
            GUI.Label(new Rect(10, 60, 900, 30),
                $"VR: grip near ball = grab (trigger = pull it to your hand), swing + let go = throw (dropped? grab it again), A = next level, X = previous level, Y = restart level, B = weight    Last throw {LastThrowSpeed:0.0} m/s", style);
    }
}
