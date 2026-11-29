using UnityEngine;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Zone trigger sur la piste. Deux usages :
    ///  - FoulLine : au début de la piste, détecte le lancer.
    ///  - Pit : derrière les quilles (fosse) / fond des gouttières, détecte la fin du lancer.
    /// Mettre sur un GameObject avec un BoxCollider "Is Trigger".
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class BowlingLaneZone : MonoBehaviour
    {
        public enum ZoneType { FoulLine, Pit }

        [SerializeField] private ZoneType type;
        [SerializeField] private BowlingGameManager manager;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (manager == null) return;

            var ball = other.attachedRigidbody ? other.attachedRigidbody.GetComponent<BowlingBall>() : null;
            if (ball != null)
            {
                if (type == ZoneType.FoulLine) manager.NotifyBallCrossedFoulLine(ball);
                else manager.NotifyBallInPit(ball);
            }
        }
    }
}
