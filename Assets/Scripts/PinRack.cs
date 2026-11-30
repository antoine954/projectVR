using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PinRack : MonoBehaviour
{
    public GameObject pinPrefab;
    public float spacing = 0.305f;

    [Header("Magic pinsetter")]
    [Tooltip("How high the standing pins float between two rolls.")]
    public float levitateHeight = 1.2f;
    [Tooltip("Height new pins fall from when the rack is reset.")]
    public float skyHeight = 3f;
    public float liftTime = 0.9f;
    public float descendTime = 1.0f;

    [Header("Sliding floor")]
    public float doorOpenTime = 0.45f;
    [Tooltip("How long the floor stays open so the pins can fall.")]
    public float doorHoldTime = 0.7f;
    public float doorCloseTime = 0.5f;

    const float PinCenterHeight = 0.193f; // pin is 0.381 m tall: centre 2 mm above the deck

    GameObject[] pins = new GameObject[10];
    PinDeckTrapdoor trapdoor;

    void Start()
    {
        trapdoor = GetComponent<PinDeckTrapdoor>();
        if (trapdoor == null) trapdoor = gameObject.AddComponent<PinDeckTrapdoor>();
        trapdoor.Setup(); // before spawning, so the floor raycast doesn't hit pins
        SpawnPins();
    }

    Vector3 Spot(int n)
    {
        int row = 0;
        while (n > row) { n -= row + 1; row++; }
        float x = (n - row / 2f) * spacing;
        float z = row * spacing * 0.866f;
        return transform.position + new Vector3(x, PinCenterHeight, z);
    }

    public void SpawnPins()
    {
        ClearPins();
        for (int n = 0; n < 10; n++)
            pins[n] = Instantiate(pinPrefab, Spot(n), Quaternion.identity, transform);
    }

    public void ClearPins()
    {
        for (int i = 0; i < pins.Length; i++)
        {
            if (pins[i] != null) Destroy(pins[i]);
            pins[i] = null;
        }
    }

    // ---------- Magic pinsetter ----------

    // Between two rolls:
    //  fullRack = false: fallen pins sink through the platform, standing pins levitate,
    //                    then float back down upright where they were.
    //  fullRack = true : every pin sinks through the platform and 10 new pins
    //                    descend from the sky onto their spots.
    public IEnumerator MagicReset(bool fullRack, float deckY)
    {
        bool slidingFloor = trapdoor != null && trapdoor.Ready;

        if (fullRack)
        {
            var all = new List<GameObject>();
            for (int i = 0; i < pins.Length; i++)
            {
                if (pins[i] != null) all.Add(pins[i]);
                pins[i] = null;
            }

            if (slidingFloor)
            {
                // The floor slides open under every pin, they all fall.
                foreach (var go in all) LetFall(go);
                yield return Animate(doorOpenTime, t => trapdoor.SetOpen(EaseInOut(t)));
                yield return new WaitForSeconds(doorHoldTime);
                foreach (var go in all) if (go != null && go.transform.position.y > deckY - 0.15f) DropThrough(go); // ones resting outside the hole
                yield return Animate(doorCloseTime, t => trapdoor.SetOpen(1f - EaseInOut(t)));
            }
            else
            {
                foreach (var go in all) DropThrough(go);
                yield return new WaitForSeconds(0.6f);
            }

            yield return DescendFromSky();
            yield break;
        }

        var fallen = new List<GameObject>();
        var standing = new List<Rigidbody>();
        var targets = new List<Vector3>();
        for (int i = 0; i < pins.Length; i++)
        {
            var go = pins[i];
            if (go == null) continue;
            var pin = go.GetComponent<Pin>();
            if (pin == null || pin.IsDown(deckY))
            {
                fallen.Add(go);
                pins[i] = null;
                continue;
            }
            var rb = go.GetComponent<Rigidbody>();
            MakeKinematic(rb);
            standing.Add(rb);
            Vector3 p = go.transform.position;
            targets.Add(new Vector3(p.x, transform.position.y + PinCenterHeight, p.z));
        }
        if (!slidingFloor) foreach (var go in fallen) DropThrough(go);
        else foreach (var go in fallen) LetFall(go);

        var startPos = new List<Vector3>();
        var startRot = new List<Quaternion>();
        foreach (var rb in standing) { startPos.Add(rb.position); startRot.Add(rb.rotation); }

        // 1. Lift off, straightening up.
        yield return Animate(liftTime, t =>
        {
            float e = EaseInOut(t);
            for (int i = 0; i < standing.Count; i++)
            {
                Vector3 up = targets[i] + Vector3.up * levitateHeight;
                Quaternion upright = Quaternion.Euler(0f, startRot[i].eulerAngles.y, 0f);
                standing[i].MovePosition(Vector3.Lerp(startPos[i], up, e));
                standing[i].MoveRotation(Quaternion.Slerp(startRot[i], upright, e));
            }
        });

        // 2. Hover (gentle bobbing and slow spin) while the floor slides open,
        //    the fallen pins drop through, and the floor closes again.
        var yaw = new List<float>();
        foreach (var rb in standing) yaw.Add(rb.rotation.eulerAngles.y);
        float hoverClock = 0f;
        System.Action<float> hover = dt =>
        {
            hoverClock += dt;
            float spin = Mathf.Sin(hoverClock * 1.5f) * 40f;
            for (int i = 0; i < standing.Count; i++)
            {
                float bob = Mathf.Sin(hoverClock * 4f + i * 0.9f) * 0.05f;
                standing[i].MovePosition(targets[i] + Vector3.up * (levitateHeight + bob));
                standing[i].MoveRotation(Quaternion.Euler(0f, yaw[i] + spin, 0f));
            }
        };

        float dtStep = Time.fixedDeltaTime;
        if (slidingFloor)
        {
            yield return Animate(doorOpenTime, t => { hover(dtStep); trapdoor.SetOpen(EaseInOut(t)); });
            yield return Animate(doorHoldTime, t => hover(dtStep));
            foreach (var go in fallen) if (go != null && go.transform.position.y > deckY - 0.15f) DropThrough(go); // ones resting outside the hole
            yield return Animate(doorCloseTime, t => { hover(dtStep); trapdoor.SetOpen(1f - EaseInOut(t)); });
        }
        else
        {
            yield return Animate(0.8f, t => hover(dtStep));
        }

        // 3. Float back down onto the deck.
        var hoverPos = new List<Vector3>();
        var hoverRot = new List<Quaternion>();
        foreach (var rb in standing) { hoverPos.Add(rb.position); hoverRot.Add(rb.rotation); }
        yield return Animate(descendTime, t =>
        {
            float e = EaseOutBounce(t);
            for (int i = 0; i < standing.Count; i++)
            {
                standing[i].MovePosition(Vector3.Lerp(hoverPos[i], targets[i], e));
                standing[i].MoveRotation(Quaternion.Slerp(hoverRot[i], Quaternion.Euler(0f, yaw[i], 0f), EaseInOut(t)));
            }
        });

        foreach (var rb in standing) Release(rb);
    }

    IEnumerator DescendFromSky()
    {
        var rbs = new Rigidbody[10];
        for (int n = 0; n < 10; n++)
        {
            pins[n] = Instantiate(pinPrefab, Spot(n) + Vector3.up * skyHeight, Quaternion.identity, transform);
            rbs[n] = pins[n].GetComponent<Rigidbody>();
            rbs[n].isKinematic = true;
        }

        const float stagger = 0.08f;
        float total = descendTime + stagger * 9;
        yield return Animate(total, t =>
        {
            float time = t * total;
            for (int n = 0; n < 10; n++)
            {
                if (rbs[n] == null) continue;
                float local = Mathf.Clamp01((time - n * stagger) / descendTime);
                Vector3 spot = Spot(n);
                rbs[n].MovePosition(Vector3.Lerp(spot + Vector3.up * skyHeight, spot, EaseOutBounce(local)));
            }
        });

        foreach (var rb in rbs) if (rb != null) Release(rb);
    }

    // The pin stays physical and will fall into the hole when the floor slides away.
    static void LetFall(GameObject go)
    {
        go.transform.SetParent(null, true);
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.WakeUp();
        }
        Destroy(go, 4f);
    }

    // The pin loses its collider and falls through the platform, then disappears.
    static void DropThrough(GameObject go)
    {
        go.transform.SetParent(null, true);
        foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.WakeUp();
            rb.linearVelocity = Vector3.down * 0.5f;
        }
        Destroy(go, 2f);
    }

    static void MakeKinematic(Rigidbody rb)
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
    }

    static void Release(Rigidbody rb)
    {
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();
    }

    static IEnumerator Animate(float duration, System.Action<float> step)
    {
        float time = 0f;
        while (time < duration)
        {
            step(time / duration);
            yield return new WaitForFixedUpdate();
            time += Time.fixedDeltaTime;
        }
        step(1f);
        yield return new WaitForFixedUpdate();
    }

    static float EaseInOut(float t) => t * t * (3f - 2f * t);

    static float EaseOutBounce(float t)
    {
        // Lands with a small soft bounce.
        if (t < 0.8f) { float u = t / 0.8f; return 1f - (1f - u) * (1f - u); }
        float b = (t - 0.8f) / 0.2f;
        return 1f - Mathf.Sin(b * Mathf.PI) * 0.03f;
    }
}
