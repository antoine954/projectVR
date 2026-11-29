using UnityEngine;
using UnityEngine.InputSystem;

public class FlyCamera : MonoBehaviour
{
    public float speed = 3f;
    public float lookSensitivity = 0.1f;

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

        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += Vector3.forward;
        if (kb.sKey.isPressed) move -= Vector3.forward;
        if (kb.dKey.isPressed) move += Vector3.right;
        if (kb.aKey.isPressed) move -= Vector3.right;
        if (kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.leftShiftKey.isPressed) move -= Vector3.up;

        transform.position += move.normalized * speed * Time.deltaTime;
    }
}