using System.Collections.Generic;
using UnityEngine;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Gère les 10 quilles : placement en triangle, comptage, balayage, remise en place.
    /// Placer ce GameObject à l'emplacement de la quille de tête (n°1),
    /// avec son axe bleu (forward) pointant vers le fond de la piste.
    /// </summary>
    public class PinSetter : MonoBehaviour
    {
        [SerializeField] private BowlingPin pinPrefab;

        [Tooltip("Distance entre deux quilles voisines. Réel : 0.3048 m (12 pouces).")]
        [SerializeField] private float spacing = 0.3048f;

        [Tooltip("Quilles déjà placées dans la scène (rempli automatiquement si vide et qu'un prefab est donné).")]
        [SerializeField] private List<BowlingPin> pins = new List<BowlingPin>();

        public IReadOnlyList<BowlingPin> Pins => pins;

        private void Awake()
        {
            if (pins.Count == 0 && pinPrefab != null) SpawnPins();
        }

        /// <summary>Positions du triangle 1-2-3-4 (quille 1 devant, rangée de 4 au fond).</summary>
        public Vector3 PinLocalPosition(int row, int indexInRow)
        {
            float depth = row * spacing * Mathf.Sqrt(3f) / 2f; // triangle équilatéral
            float side = (indexInRow - row / 2f) * spacing;
            return new Vector3(side, 0f, depth);
        }

        [ContextMenu("Spawn Pins")]
        public void SpawnPins()
        {
            foreach (var p in pins) if (p != null) DestroyPin(p.gameObject);
            pins.Clear();

            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i <= row; i++)
                {
                    Vector3 world = transform.TransformPoint(PinLocalPosition(row, i));
                    var pin = Instantiate(pinPrefab, world, transform.rotation, transform);
                    pin.name = $"Pin_{pins.Count + 1}";
                    pins.Add(pin);
                }
            }
        }

        public int CountStanding()
        {
            int n = 0;
            foreach (var p in pins) if (p.IsStanding) n++;
            return n;
        }

        public bool AllSettled()
        {
            foreach (var p in pins) if (!p.IsSettled()) return false;
            return true;
        }

        /// <summary>Retire les quilles tombées (entre le 1er et le 2e lancer).</summary>
        public void SweepFallen()
        {
            foreach (var p in pins) if (p.InPlay && !p.IsStanding) p.Sweep();
            // Les quilles debout mais un peu décalées sont remises droites à leur place,
            // comme le ferait une vraie machine.
            foreach (var p in pins) if (p.InPlay) p.ResetPin();
        }

        /// <summary>Remet les 10 quilles (nouvelle frame, ou strike/spare en dernière frame).</summary>
        public void ResetAll()
        {
            foreach (var p in pins) p.ResetPin();
        }

        private static void DestroyPin(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            for (int row = 0; row < 4; row++)
                for (int i = 0; i <= row; i++)
                    Gizmos.DrawWireSphere(transform.TransformPoint(PinLocalPosition(row, i)), 0.06f);
        }
    }
}
