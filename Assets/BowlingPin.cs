using UnityEngine;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Une quille. Sait si elle est tombée et peut revenir à sa position de départ.
    /// À mettre sur le prefab de quille (avec Rigidbody + Collider).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BowlingPin : MonoBehaviour
    {
        [Tooltip("Inclinaison (degrés) au-delà de laquelle la quille compte comme tombée.")]
        [SerializeField] private float fallenAngle = 20f;

        [Tooltip("Déplacement horizontal (m) au-delà duquel la quille compte comme tombée (poussée hors de sa place).")]
        [SerializeField] private float fallenDistance = 0.15f;

        [Tooltip("Si la quille descend de plus de X m (tombée dans la fosse).")]
        [SerializeField] private float fallenDrop = 0.1f;

        private Rigidbody rb;
        private Vector3 startPos;
        private Quaternion startRot;

        /// <summary>La quille est encore en jeu sur la piste (pas balayée).</summary>
        public bool InPlay { get; private set; } = true;

        public Rigidbody Body => rb;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            SaveStartPose();
        }

        public void SaveStartPose()
        {
            startPos = transform.position;
            startRot = transform.rotation;
        }

        public bool IsStanding
        {
            get
            {
                if (!InPlay) return false;
                if (Vector3.Angle(transform.up, Vector3.up) > fallenAngle) return false;
                Vector3 d = transform.position - startPos;
                if (new Vector2(d.x, d.z).magnitude > fallenDistance) return false;
                if (d.y < -fallenDrop) return false;
                return true;
            }
        }

        public bool IsSettled(float maxSpeed = 0.05f)
        {
            if (!InPlay || rb.isKinematic) return true;
            return rb.IsSleeping() || (GetVelocity().magnitude < maxSpeed && rb.angularVelocity.magnitude < maxSpeed * 4f);
        }

        /// <summary>Retire la quille de la piste (balayage après le 1er lancer).</summary>
        public void Sweep()
        {
            InPlay = false;
            StopBody();
            gameObject.SetActive(false);
        }

        /// <summary>Remet la quille debout à sa place.</summary>
        public void ResetPin()
        {
            gameObject.SetActive(true);
            StopBody();
            rb.isKinematic = true;
            transform.SetPositionAndRotation(startPos, startRot);
            rb.position = startPos;
            rb.rotation = startRot;
            rb.isKinematic = false;
            rb.Sleep(); // évite qu'elle tremble au respawn
            InPlay = true;
        }

        private void StopBody()
        {
            if (rb.isKinematic) return;
            SetVelocity(Vector3.zero);
            rb.angularVelocity = Vector3.zero;
        }

        private Vector3 GetVelocity()
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        private void SetVelocity(Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
    }
}
