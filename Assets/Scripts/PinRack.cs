using UnityEngine;

public class PinRack : MonoBehaviour
{
    public GameObject pinPrefab;
    public float spacing = 0.305f;
    GameObject[] pins = new GameObject[10];

    void Start()
    {
        SpawnPins();
    }

    public void SpawnPins()
    {
        ClearPins();
        int n = 0;
        for (int row = 0; row < 4; row++)
        {
            for (int i = 0; i <= row; i++)
            {
                float x = (i - row / 2f) * spacing;
                float z = row * spacing * 0.866f;
                Vector3 pos = transform.position + new Vector3(x, 0.19f, z);
                pins[n++] = Instantiate(pinPrefab, pos, Quaternion.identity, transform);
            }
        }
    }

    public void ClearPins()
    {
        foreach (var p in pins)
            if (p != null) Destroy(p);
    }
}