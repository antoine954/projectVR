using UnityEngine;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// La boule. À mettre avec un Rigidbody + XR Grab Interactable (Throw On Detach coché).
    /// Ne dépend pas de l'XR Interaction Toolkit : le lancer est détecté par la ligne de faute.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BowlingBall : MonoBehaviour
    {
        [Tooltip("Où la boule réapparaît après chaque lancer (retour de boule).")]
        [SerializeField] private Transform returnPoint;

        [Header("Aide au lancer (VR : on lance souvent trop mou)")]
        [Tooltip("Multiplie la vitesse quand la boule passe la ligne de faute. 1 = désactivé.")]
        [SerializeField] private float speedMultiplier = 1.5f;
        [SerializeField] private float minLaunchSpeed = 3f;
        [SerializeField] private float maxLaunchSpeed = 10f;

        [Tooltip("Supprime la composante verticale/latérale parasite au lancer (0 = aucune correction, 1 = tout droit).")]
        [Range(0f, 1f)] [SerializeField] private float straighten = 0.3f;

        private Rigidbody rb;

        public Rigidbody Body => rb;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (returnPoint == null)
            {
                var go = new GameObject("BallReturnPoint");
                go.transform.SetPositionAndRotation(transform.position, transform.rotation);
                returnPoint = go.transform;
            }
        }

        public float Speed => Velocity.magnitude;

        /// <summary>Appelé par le GameManager quand la boule franchit la ligne de faute.</summary>
        public void ApplyLaunchAssist(Vector3 laneForward)
        {
            Vector3 v = Velocity;
            if (v.sqrMagnitude < 0.0001f) return;

            // Redresse un peu la trajectoire vers l'axe de la piste
            Vector3 flat = Vector3.ProjectOnPlane(v, Vector3.up);
            Vector3 dir = Vector3.Slerp(flat.normalized, laneForward.normalized, straighten);
            float speed = Mathf.Clamp(flat.magnitude * speedMultiplier, minLaunchSpeed, maxLaunchSpeed);
            Velocity = dir * speed + Vector3.up * Mathf.Min(v.y, 0f); // pas de saut vers le haut
        }

        public void ReturnToRack()
        {
            rb.isKinematic = true;
            transform.SetPositionAndRotation(returnPoint.position, returnPoint.rotation);
            rb.position = returnPoint.position;
            rb.isKinematic = false;
            Velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        private Vector3 Velocity
        {
#if UNITY_6000_0_OR_NEWER
            get => rb.linearVelocity;
            set => rb.linearVelocity = value;
#else
            get => rb.velocity;
            set => rb.velocity = value;
#endif
        }
    }
}
