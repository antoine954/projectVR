using UnityEngine;

// Added to the ball by GameAudio: the rolling loop and the impact sounds.
public class BallAudio : MonoBehaviour
{
    Rigidbody rb;
    AudioSource rollSource;
    float lastGroundContact = -10f;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        var audio = GameAudio.Instance;
        rollSource = gameObject.AddComponent<AudioSource>();
        rollSource.clip = audio != null ? audio.RollClip : null;
        rollSource.loop = true;
        rollSource.playOnAwake = false;
        rollSource.volume = 0f;
        if (audio != null) audio.Make3D(rollSource);
        if (rollSource.clip != null) rollSource.Play();
    }

    void OnCollisionEnter(Collision c)
    {
        var audio = GameAudio.Instance;
        if (audio == null) return;
        float speed = c.relativeVelocity.magnitude;
        Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
        if (c.collider.GetComponentInParent<Pin>() != null) audio.BallHitPin(p, speed);
        else if (speed > 1.5f) audio.BallLanded(p, speed);
    }

    void OnCollisionStay(Collision c)
    {
        if (c.collider.GetComponentInParent<Pin>() == null) lastGroundContact = Time.time;
    }

    void Update()
    {
        if (rb == null || rollSource == null) return;
        var audio = GameAudio.Instance;
        float speed = rb.isKinematic ? 0f : rb.linearVelocity.magnitude;
        bool rolling = !rb.isKinematic && Time.time - lastGroundContact < 0.15f && speed > 0.15f;
        float max = audio != null ? audio.rollVolume * audio.effectsVolume : 0.5f;
        float target = rolling ? Mathf.Clamp01(speed / 5f) * max : 0f;
        rollSource.volume = Mathf.MoveTowards(rollSource.volume, target, 3f * Time.deltaTime);
        rollSource.pitch = Mathf.Lerp(0.7f, 1.5f, Mathf.Clamp01(speed / 10f));
    }
}
