using UnityEngine;

// Keeps a flat sprite (a Quad) turned towards the camera. Used for candle flames and glows.
public class Billboard : MonoBehaviour
{
    [Tooltip("Only turn around the vertical axis, so flames stay upright when you look down at them.")]
    public bool keepUpright = true;

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 toCam = cam.transform.position - transform.position;
        if (keepUpright) toCam.y = 0f;
        if (toCam.sqrMagnitude < 1e-6f) return;
        // A Quad shows its front along -Z, so point -Z at the camera
        transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
    }
}
