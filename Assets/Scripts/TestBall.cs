using UnityEngine;
using UnityEngine.InputSystem;

// Keyboard test throw, until the real VR throw exists.
//   Left / Right arrows   move the ball sideways on the lane
//   J / L                 turn the throw angle left / right
//   Up / Down arrows      change the speed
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

    Rigidbody rb;
    Vector3 startPos;
    Quaternion startRot;
    bool launched;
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
        CreateAimLine();
        PlaceAtStart();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (!launched)
        {
            float dt = Time.deltaTime;
            if (kb.leftArrowKey.isPressed) offset -= 0.5f * dt;
            if (kb.rightArrowKey.isPressed) offset += 0.5f * dt;
            if (kb.jKey.isPressed) aimAngle -= 15f * dt;
            if (kb.lKey.isPressed) aimAngle += 15f * dt;
            if (kb.upArrowKey.wasPressedThisFrame) speed += 0.5f;
            if (kb.downArrowKey.wasPressedThisFrame) speed = Mathf.Max(0.5f, speed - 0.5f);
            offset = Mathf.Clamp(offset, -0.4f, 0.4f);
            aimAngle = Mathf.Clamp(aimAngle, -30f, 30f);
            PlaceAtStart();

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Launch();
        }

        if (kb.rKey.wasPressedThisFrame) ResetAll();
        UpdateAimLine();
    }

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
        launched = true;
        rb.isKinematic = false;
        rb.linearVelocity = AimDirection * speed + Vector3.right * sidewaysSpeed;
        rb.angularVelocity = Vector3.zero;
        rack.GetComponent<PinSettleDetector>().StartWatching();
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
        aimLine.enabled = showAimLine && !launched;
        if (!aimLine.enabled) return;
        Vector3 p = transform.position;
        aimLine.SetPosition(0, p);
        aimLine.SetPosition(1, p + AimDirection * 3f);
    }

    void OnGUI()
    {
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        GUI.Label(new Rect(10, 10, 900, 30),
            $"Position {offset:+0.00;-0.00} m    Angle {aimAngle:+0;-0} deg    Speed {speed:0.0} m/s", style);
        GUI.Label(new Rect(10, 35, 900, 30),
            "Arrows Left/Right move    J / L angle    Arrows Up/Down speed    Enter throw    R new game", style);
    }
}
