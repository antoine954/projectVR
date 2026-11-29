using UnityEngine;
using UnityEngine.InputSystem;

public class TestBall : MonoBehaviour
{
    public PinRack rack;
    public float speed = 7f;
    public float sidewaysSpeed = 0f;

    Rigidbody rb;
    Vector3 startPos;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        startPos = transform.position;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.enterKey.wasPressedThisFrame) Launch();
        if (kb.rKey.wasPressedThisFrame) ResetAll();
    }

    void Launch()
    {
        rb.linearVelocity = new Vector3(sidewaysSpeed, 0f, speed);
        rack.GetComponent<PinSettleDetector>().StartWatching();
    }

    void ResetAll()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.position = startPos;
        rack.SpawnPins();
    }
}