using UnityEngine;
using UnityEngine.InputSystem;

// Free camera for testing in the Game view.
//   Middle mouse + move    look around
//   W / S                  move forward / back in the direction you face, staying level
//   A / D                  move left / right relative to the direction you face, staying level
//   Space / Left Shift     move straight up / down
//   Hold Left Ctrl         move 3 times faster
//   Mouse wheel            change the move speed
public class FlyCamera : MonoBehaviour
{
    public float speed = 3f;
    public float lookSensitivity = 0.1f;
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

        if (mouse.middleButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * lookSensitivity;
            pitch -= delta.y * lookSensitivity;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
        }

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Mouse wheel changes the move speed
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f) speed = Mathf.Clamp(speed * (scroll > 0f ? 1.2f : 1f / 1.2f), 0.5f, 30f);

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
}
