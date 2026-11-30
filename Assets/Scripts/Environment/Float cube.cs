using UnityEngine;

public class Floatcube : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [Header("Paramètres de flottement")]
    [Tooltip("Hauteur du déplacement vertical en mètres")]
    public float amplitudeFlottement = 0.15f;
    [Tooltip("Vitesse moyenne de montée et de descente")]
    public float vitesseFlottement = 1.5f;
    [Header("Rotation aléatoire")]
    [Tooltip("Angle maximal d'inclinaison (en degrés) sur chaque axe X, Y et Z")]
    public Vector3 amplitudeRotation = new Vector3(15f, 45f, 15f);
    [Tooltip("Rapidité moyenne des changements d'orientation")]
    public float vitesseRotation = 1.0f;
    [Header("Désynchronisation entre cubes")]
    [Range(0f, 0.5f)]
    [Tooltip("Écart aléatoire de vitesse (0.2 = ±20 %) pour éviter toute synchronisation au fil du temps")]
    public float variationAleatoire = 0.2f;


    private Vector3 positionInitiale;
    private Quaternion rotationInitiale;
    private float phaseFlottement;
    private Vector3 grainesRotation;
    private float vitesseFlottementReelle;
    private float vitesseRotationReelle;

    void Start()
    {
        positionInitiale = transform.position;
        rotationInitiale = transform.rotation;

        // Décalages initiaux propres à chaque bougie
        phaseFlottement = Random.Range(0f, Mathf.PI * 2f);
        grainesRotation = new Vector3(
            Random.Range(0f, 1000f),
            Random.Range(0f, 1000f),
            Random.Range(0f, 1000f)
        );

        // Vitesses propres à chaque bougie pour décaler leurs cycles dans le temps
        vitesseFlottementReelle = vitesseFlottement * Random.Range(1f - variationAleatoire, 1f + variationAleatoire);
        vitesseRotationReelle = vitesseRotation * Random.Range(1f - variationAleatoire, 1f + variationAleatoire);
    }

    // Update is called once per frame
    void Update()
    {
        // Mouvement vertical indépendant
        float nouveauY = positionInitiale.y + Mathf.Sin((Time.time * vitesseFlottementReelle) + phaseFlottement) * amplitudeFlottement;
        transform.position = new Vector3(positionInitiale.x, nouveauY, positionInitiale.z);

        // Rotation aléatoire fluide sur les 3 axes autour de l'orientation de départ
        float tempsRotation = Time.time * vitesseRotationReelle;
        float rotX = (Mathf.PerlinNoise(grainesRotation.x, tempsRotation) * 2f - 1f) * amplitudeRotation.x;
        float rotY = (Mathf.PerlinNoise(grainesRotation.y, tempsRotation) * 2f - 1f) * amplitudeRotation.y;
        float rotZ = (Mathf.PerlinNoise(grainesRotation.z, tempsRotation) * 2f - 1f) * amplitudeRotation.z;

        transform.rotation = rotationInitiale * Quaternion.Euler(rotX, rotY, rotZ);
    }
}
