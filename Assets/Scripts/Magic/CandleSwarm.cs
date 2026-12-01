using System.Collections.Generic;
using UnityEngine;

// Scatters many candles (copies of a candle prefab) inside a box. Use the "Scatter Candles" button
// in the Inspector. Each candle is then a normal object you can move, delete or edit by hand.
// The yellow box in the Scene view shows the area.
public class CandleSwarm : MonoBehaviour
{
    public MagicCandle candlePrefab;
    [Range(1, 200)] public int count = 40;
    [Tooltip("Size of the box the candles are placed in (centred on this object).")]
    public Vector3 area = new Vector3(12f, 2f, 24f);
    [Tooltip("Change this to get a different random arrangement.")]
    public int seed = 1;
    [Tooltip("No candles closer to each other than this, in metres.")]
    public float minSpacing = 0.8f;
    [Range(0.5f, 2f)] public float minSize = 0.9f;
    [Range(0.5f, 2.5f)] public float maxSize = 1.4f;

    [Header("Applied to every candle when scattering")]
    [Range(0f, 0.3f)] public float floatHeight = 0.08f;
    public bool sparklesOn = true;
    [Tooltip("Only this many candles get a real light (they are expensive in VR).")]
    [Range(0, 12)] public int candlesWithLight = 4;

    // The editor button calls this (see CandleSwarmEditor). It is also used by the Arena builder.
    public List<Vector3> PickPositions()
    {
        var rng = new System.Random(seed);
        var result = new List<Vector3>();
        int tries = 0;
        while (result.Count < count && tries < count * 40)
        {
            tries++;
            var p = new Vector3(
                ((float)rng.NextDouble() - 0.5f) * area.x,
                ((float)rng.NextDouble() - 0.5f) * area.y,
                ((float)rng.NextDouble() - 0.5f) * area.z);
            bool ok = true;
            foreach (var q in result) if ((q - p).sqrMagnitude < minSpacing * minSpacing) { ok = false; break; }
            if (ok) result.Add(p);
        }
        return result;
    }

    public float SizeFor(int index)
    {
        var rng = new System.Random(seed * 7919 + index);
        return Mathf.Lerp(minSize, maxSize, (float)rng.NextDouble());
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, area);
    }
}
