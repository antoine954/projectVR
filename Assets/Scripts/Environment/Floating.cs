using UnityEngine;

public class Floating : MonoBehaviour
{
    [Header("Paramètres de flottement")]
    [Tooltip("Hauteur du déplacement vertical en mètres")]
    public float amplitudeFlottement = 0.15f;
    [Tooltip("Vitesse moyenne de montée et de descente")]
    public float vitesseFlottement = 1.5f;

    [Header("Oscillation de la lumière")]
    [Tooltip("Laissez vide pour détecter automatiquement la Point Light enfant")]
    public Light pointLight;
    public float intensiteMin = 1.5f;
    public float intensiteMax = 3.0f;
    [Tooltip("Rapidité moyenne du scintillement de la flamme")]
    public float vitesseScintillement = 4.0f;

    [Header("Désynchronisation entre bougies")]
    [Range(0f, 0.5f)]
    [Tooltip("Écart aléatoire de vitesse (0.2 = ±20 %) pour éviter toute synchronisation au fil du temps")]
    public float variationAleatoire = 0.2f;

    private Vector3 positionInitiale;
    private float phaseFlottement;
    private float graineScintillement;
    private float vitesseFlottementReelle;
    private float vitesseScintillementReelle;

    void Start()
    {
        positionInitiale = transform.position;

        // Point de départ différent pour chaque bougie
        phaseFlottement = Random.Range(0f, Mathf.PI * 2f);
        graineScintillement = Random.Range(0f, 1000f);

        // Vitesse propre à chaque bougie pour décaler leurs cycles dans le temps
        vitesseFlottementReelle = vitesseFlottement * Random.Range(1f - variationAleatoire, 1f + variationAleatoire);
        vitesseScintillementReelle = vitesseScintillement * Random.Range(1f - variationAleatoire, 1f + variationAleatoire);

        if (pointLight == null)
        {
            pointLight = GetComponentInChildren<Light>();
        }
    }

    void Update()
    {
        // Mouvement vertical indépendant
        float nouveauY = positionInitiale.y + Mathf.Sin((Time.time * vitesseFlottementReelle) + phaseFlottement) * amplitudeFlottement;
        transform.position = new Vector3(positionInitiale.x, nouveauY, positionInitiale.z);

        // Oscillation lumineuse indépendante
        if (pointLight != null)
        {
            float bruit = Mathf.PerlinNoise(graineScintillement, Time.time * vitesseScintillementReelle);
            pointLight.intensity = Mathf.Lerp(intensiteMin, intensiteMax, bruit);
        }
    }

}
