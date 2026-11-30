using UnityEngine;

public class PinSettleDetector : MonoBehaviour
{
    public float deckY = 0f;
    public float stillTime = 1.5f;
    public float maxWaitTime = 10f;

    bool watching;
    bool anyMoved;
    float timer;
    float stillTimer;

    public void StartWatching()
    {
        watching = true;
        anyMoved = false;
        timer = 0f;
        stillTimer = 0f;
    }

    public void StopWatching()
    {
        watching = false;
    }

    void Update()
    {
        if (!watching) return;

        timer += Time.deltaTime;
        Pin[] pins = GetComponentsInChildren<Pin>();

        bool allStill = true;
        foreach (var p in pins)
            if (!p.IsStill()) allStill = false;

        if (!allStill) anyMoved = true;
        stillTimer = allStill ? stillTimer + Time.deltaTime : 0f;

        bool settled = anyMoved && stillTimer >= stillTime;
        if (settled || timer >= maxWaitTime)
        {
            watching = false;
            int down = 0;
            foreach (var p in pins)
                if (p.IsDown(deckY)) down++;

            Debug.Log("Pins down " + down);
            GameEvents.OnPinsSettled?.Invoke(down);
        }
    }
}