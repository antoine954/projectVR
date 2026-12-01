using UnityEngine;
using UnityEngine.InputSystem;

// Free camera for testing in the Game view.
//   Two-finger scroll      look around (trackpad)
//   Middle / right mouse + move    look around (right-click drag = two-finger click on a trackpad)
//   W / S                  move forward / back in the direction you face, staying level
//   A / D                  move left / right relative to the direction you face, staying level
//   Space / Left Shift     move straight up / down
//   Hold Left Ctrl         move 3 times faster
//   Q / E                  lower / raise the move speed
public class FlyCamera : MonoBehaviour
{
    public float speed = 3f;
    public float lookSensitivity = 0.1f;
    public float scrollLookSensitivity = 0.5f; // trackpad two-finger swipe, multiplied by lookSensitivity
    public bool invertScrollX;
    public bool invertScrollY;
    public float fastMultiplier = 3f;

    float yaw;
    float pitch;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
    }

    void Update()
    {
        var mouse = Mouse.current;
        var kb = Keyboard.current;
        if (mouse == null || kb == null) return;

        // In the Editor, ignore input meant for other windows (e.g. editing Speed in the
        // Inspector with the arrow keys or scrolling the Inspector with the trackpad).
        bool keysForGame = true, pointerForGame = true;
#if UNITY_EDITOR
        keysForGame    = IsGameView(UnityEditor.EditorWindow.focusedWindow);
        pointerForGame = IsGameView(UnityEditor.EditorWindow.mouseOverWindow);
#endif

        // Look: middle-mouse drag, right-click drag (two-finger click on a trackpad),
        // or two-finger swipe (scroll).
        Vector2 look = Vector2.zero;
        if (pointerForGame)
        {
            if (mouse.middleButton.isPressed || mouse.rightButton.isPressed)
                look += mouse.delta.ReadValue();
            Vector2 scroll = mouse.scroll.ReadValue() * scrollLookSensitivity;
            look += new Vector2(scroll.x * (invertScrollX ? -1f : 1f), scroll.y * (invertScrollY ? -1f : 1f));
        }

        // (Arrow keys are not used here: TestBall uses them to aim and set the speed.)
        yaw   += look.x * lookSensitivity;
        pitch -= look.y * lookSensitivity;
        pitch = Mathf.Clamp(pitch, -85f, 85f);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        if (!keysForGame) return;

        // Q / E change the move speed
        if (kb.eKey.isPressed) speed = Mathf.Clamp(speed * (1f + Time.deltaTime), 0.5f, 30f);
        if (kb.qKey.isPressed) speed = Mathf.Clamp(speed / (1f + Time.deltaTime), 0.5f, 30f);

        // WASD follows the direction you face, but stays level (no height change).
        // Height only changes with Space and Left Shift.
        Vector3 flatForward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 flatRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += flatForward;
        if (kb.sKey.isPressed) move -= flatForward;
        if (kb.dKey.isPressed) move += flatRight;
        if (kb.aKey.isPressed) move -= flatRight;
        if (kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.leftShiftKey.isPressed) move -= Vector3.up;

        float s = speed * (kb.leftCtrlKey.isPressed ? fastMultiplier : 1f);
        transform.position += move.normalized * s * Time.deltaTime;
    }

#if UNITY_EDITOR
    static bool IsGameView(UnityEditor.EditorWindow w)
    {
        return w != null && w.GetType().Name == "GameView";
    }
#endif
}
