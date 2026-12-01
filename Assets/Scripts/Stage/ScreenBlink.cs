using UnityEngine;

// A quick blackout for the player, used while the stage carries them to another hall.
// A small black sphere around the head, seen from the inside, that is switched on and off.
// It follows the main camera, so it works in the headset and on the screen.
public class ScreenBlink : MonoBehaviour
{
    const float Radius = 0.5f;   // everything nearer than this still shows, so keep it small
    GameObject sphere;

    public static ScreenBlink Create() => new GameObject("ScreenBlink").AddComponent<ScreenBlink>();

    public void Show(bool on)
    {
        if (on) Build();
        if (sphere != null) sphere.SetActive(on);
    }

    void Build()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (sphere == null)
        {
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Blackout";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.localScale = Vector3.one * Radius * 2f;

            // The wall paintings' unlit material (certain to be in a build), turned black and drawn from the inside
            var template = Resources.Load<Material>("Paintings/Painting Unlit");
            var material = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", Color.black);
            material.SetFloat("_Cull", 1f);   // cull the front faces: the player is inside the sphere

            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        sphere.transform.SetParent(cam.transform, false);
        sphere.transform.localPosition = Vector3.zero;
    }
}
