using UnityEngine;

// The two materials every track is made of: glossy wood for the surface the ball rolls on, white plastic
// for the walls and everything underneath and behind. They live in Resources/Track Materials so that
// they are also there in a build (the Quest app).
//
// A track mesh has two submeshes (see TrackMesh): 0 = the rolling surface, 1 = everything else.
public static class TrackMaterials
{
    const string Folder = "Track Materials/";
    static Material wood, plastic;

    public static Material Wood => wood != null ? wood : (wood = Resources.Load<Material>(Folder + "Glossy wood"));
    public static Material Plastic => plastic != null ? plastic : (plastic = Resources.Load<Material>(Folder + "White plastic"));

    // Puts the wood and plastic on a renderer, one per submesh. A mesh with a single submesh is all plastic.
    public static void Assign(MeshRenderer renderer, int subMeshCount)
    {
        if (renderer == null || Wood == null || Plastic == null) return;
        renderer.sharedMaterials = subMeshCount >= 2 ? new[] { Wood, Plastic } : new[] { Plastic };
    }
}
