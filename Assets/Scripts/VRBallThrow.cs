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
        public InputAction position, grip, trigger, primary, secondary;
        public Transform visual;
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
        return new Hand
        {
            name = side,
            position = pos,
            grip = Button("GripButton", "gripPressed"),
            trigger = Button("TriggerButton", "triggerPressed"),
            primary = Button("PrimaryButton", "primaryButton"),
            secondary = Button("SecondaryButton", "secondaryButton"),
        };
    }

    void OnDestroy()
    {
        foreach (var h in hands)
        {
            h.position.Dispose(); h.grip.Dispose(); h.trigger.Dispose();
            h.primary.Dispose(); h.secondary.Dispose();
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
            h.history.Enqueue((Time.time, h.worldPos));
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

            if (holdingHand == null && ball.CanBeGrabbed)
            {
                bool nearBall = Vector3.Distance(h.worldPos, ball.transform.position) <= grabRadius;
                if ((h.grip.WasPressedThisFrame() && nearBall) || h.trigger.WasPressedThisFrame())
                {
                    holdingHand = h;
                    ball.Grab();
                }
            }
        }

        if (holdingHand != null)
        {
            if (!ball.IsHeld) { holdingHand = null; return; }   // e.g. reset by keyboard
            ball.MoveWithHand(holdingHand.worldPos);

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
        return dt > 1e-4f ? (h.worldPos - oldest.p) / dt : Vector3.zero;
    }

    // Small spheres so you can see where the controllers are (useful in the simulator).
    void UpdateVisual(Hand h, Transform rig)
    {
        if (h.visual == null)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = $"VR {h.name}";
            Destroy(s.GetComponent<Collider>());
            s.transform.localScale = Vector3.one * 0.05f;
            h.visual = s.transform;
        }
        h.visual.gameObject.SetActive(true);
        h.visual.position = h.worldPos;
    }

    void SetVisuals(bool on)
    {
        if (hands == null) return;
        foreach (var h in hands)
            if (h.visual != null) h.visual.gameObject.SetActive(on);
    }
}
