using UnityEngine;

// Sits on the root of every track piece prefab.
// The next piece snaps so that its Start lands exactly on this piece's End.
public class TrackPiece : MonoBehaviour
{
    public Transform startPoint;
    public Transform endPoint;

    void OnDrawGizmos()
    {
        if (startPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(startPoint.position, 0.1f);
        }
        if (endPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(endPoint.position, 0.1f);
            Gizmos.DrawLine(endPoint.position, endPoint.position + endPoint.forward * 0.4f);
        }
    }
}
