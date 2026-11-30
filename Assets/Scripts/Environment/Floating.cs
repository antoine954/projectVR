using UnityEngine;

public class Floating : MonoBehaviour
{

    [Header("Paramètres de flottement")]
    [Tooltip("Hauteur du déplacement vertical en mètres")]
    public float amplitudeFlottement = 0.15f;
    [Tooltip("Vitesse de montée et de descente")]
    public float vitesseFlottement = 1.5f;

    [Header("Oscillation de la lumière")]
    [Tooltip("Laissez vide pour détecter automatiquement la Point Light enfant")]
    public Light pointLight;
    public float intensiteMin = 1.5f;
    public float intensiteMax = 3.0f;
    [Tooltip("Rapidité du scintillement de la flamme")]
    public float vitesseScintillement = 4.0f;

    private Vector3 positionInitiale;
    private float decalageAleatoire;

    void Start()
    {
        positionInitiale = transform.position;
        decalageAleatoire = Random.Range(0f, 100f);

        if (pointLight == null)
        {
            pointLight = GetComponentInChildren<Light>();
        }
    }

    void Update()
    {
        // Mouvement vertical fluide de flottement
        float nouveauY = positionInitiale.y + Mathf.Sin(Time.time * vitesseFlottement) * amplitudeFlottement;
        transform.position = new Vector3(positionInitiale.x, nouveauY, positionInitiale.z);

        // Oscillation organique de l'intensité lumineuse
        if (pointLight != null)
        {
            float bruit = Mathf.PerlinNoise(decalageAleatoire, Time.time * vitesseScintillement);
            pointLight.intensity = Mathf.Lerp(intensiteMin, intensiteMax, bruit);
        }
    }
}
