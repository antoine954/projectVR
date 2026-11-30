using UnityEngine;
using UnityEngine.InputSystem;

public class FlyCamera : MonoBehaviour
{
    public float speed = 3f;
    public float lookSensitivity = 0.1f;
    public float scrollLookSensitivity = 0.5f; // trackpad two-finger swipe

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
            look += mouse.scroll.ReadValue() * scrollLookSensitivity;
        }

        // (Arrow keys are not used here: TestBall uses them to aim and set the speed.)
        yaw   += look.x * lookSensitivity;
        pitch -= look.y * lookSensitivity;
        pitch = Mathf.Clamp(pitch, -85f, 85f);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        if (!keysForGame) return;

        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += Vector3.forward;
        if (kb.sKey.isPressed) move -= Vector3.forward;
        if (kb.dKey.isPressed) move += Vector3.right;
        if (kb.aKey.isPressed) move -= Vector3.right;
        if (kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.leftShiftKey.isPressed) move -= Vector3.up;

        transform.position += move.normalized * speed * Time.deltaTime;
    }

#if UNITY_EDITOR
    static bool IsGameView(UnityEditor.EditorWindow w)
    {
        return w != null && w.GetType().Name == "GameView";
    }
#endif
}
