using System.Collections.Generic;
using UnityEngine;

// Six framed pictures on the walls of the Arena's room: three on the left wall, three on the right.
// The pictures are the textures in Resources/Paintings, taken in name order: the first three go on the
// left wall, the next three on the right wall. Each frame follows the proportions of its picture
// (the real pixel sizes are in Resources/Paintings/Sizes.txt: "name,width,height" per line).
// They are unlit, so they show in the dark Arena. LevelStage starts this; nothing to add to the scenes.
public class WallPaintings : MonoBehaviour
{
    [Header("Walls (world positions in the Arena's room)")]
    [Tooltip("Inner face of the left wall: x.")]
    public float leftWallX = -5.84f;
    [Tooltip("Inner face of the right wall: x.")]
    public float rightWallX = 5.83f;
    [Tooltip("Where along the room (z) the paintings of each wall hang. Three positions = three paintings per wall.")]
    public float[] zPositions = { 1f, 7f, 13f };

    [Header("Look")]
    [Tooltip("Height of the middle of the pictures above the floor, in metres.")]
    public float centerHeight = 2.8f;
    [Tooltip("Height of every picture in metres. The width follows the picture's proportions.")]
    public float pictureHeight = 2.2f;
    public float maxWidth = 2.6f;
    public float frameWidth = 0.1f;
    public Color frameColor = new Color(0.18f, 0.11f, 0.06f);
    [Tooltip("The pictures are unlit; below 1 they are a little dimmer, so they do not glow.")]
    [Range(0.3f, 1f)] public float brightness = 0.85f;

    const float FrameDepth = 0.05f;
    readonly List<Object> made = new List<Object>();   // everything built here, so it can be removed again

    void Start() => Build();
    void OnDestroy() => Clear();

    public void Build()
    {
        Clear();
        var textures = Resources.LoadAll<Texture2D>("Paintings");
        var template = Resources.Load<Material>("Paintings/Painting Unlit");
        if (template == null || textures.Length == 0)
        {
            Debug.LogWarning("WallPaintings: no pictures or no material in Resources/Paintings");
            return;
        }
        System.Array.Sort(textures, (a, b) => string.CompareOrdinal(a.name, b.name));
        var sizes = ReadSizes();

        int perWall = zPositions.Length;
        for (int i = 0; i < textures.Length && i < 2 * perWall; i++)
        {
            bool left = i < perWall;
            Vector3 facing = left ? Vector3.right : Vector3.left;   // out of the wall, into the room
            float wallX = left ? leftWallX : rightWallX;
            Hang(textures[i], template, sizes, new Vector3(wallX + facing.x * FrameDepth, centerHeight, zPositions[i % perWall]), facing);
        }
    }

    void Hang(Texture2D texture, Material template, Dictionary<string, Vector2> sizes, Vector3 position, Vector3 facing)
    {
        // The real pixel size, if listed: Unity may round the imported texture to a power of two
        float aspect = sizes.TryGetValue(texture.name, out var size) ? size.x / size.y : (float)texture.width / texture.height;
        float h = pictureHeight, w = h * aspect;
        if (w > maxWidth) { w = maxWidth; h = w / aspect; }

        var painting = new GameObject("Painting " + texture.name).transform;
        painting.SetParent(transform, false);
        // A Quad shows its face toward -Z, so the painting's forward points into the wall
        painting.SetPositionAndRotation(position, Quaternion.LookRotation(-facing, Vector3.up));
        made.Add(painting.gameObject);

        // A flat box, its back against the wall; the picture sits a hair in front of it
        var frame = Part(PrimitiveType.Cube, "Frame", painting);
        frame.localPosition = new Vector3(0f, 0f, FrameDepth / 2f);
        frame.localScale = new Vector3(w + 2f * frameWidth, h + 2f * frameWidth, FrameDepth);
        frame.GetComponent<MeshRenderer>().sharedMaterial = Tinted(template, null, frameColor);

        var picture = Part(PrimitiveType.Quad, "Picture", painting);
        picture.localPosition = new Vector3(0f, 0f, -0.003f);
        picture.localScale = new Vector3(w, h, 1f);
        picture.GetComponent<MeshRenderer>().sharedMaterial = Tinted(template, texture, Color.white * brightness);
    }

    Transform Part(PrimitiveType type, string name, Transform parent)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Dispose(collider);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    Material Tinted(Material template, Texture2D texture, Color color)
    {
        var material = new Material(template);
        if (texture != null) material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 1f));
        made.Add(material);
        return material;
    }

    static Dictionary<string, Vector2> ReadSizes()
    {
        var sizes = new Dictionary<string, Vector2>();
        var file = Resources.Load<TextAsset>("Paintings/Sizes");
        if (file == null) return sizes;
        foreach (var line in file.text.Split('\n'))
        {
            var part = line.Trim().Split(',');
            if (part.Length == 3 && float.TryParse(part[1], out float w) && float.TryParse(part[2], out float h) && h > 0f)
                sizes[part[0].Trim()] = new Vector2(w, h);
        }
        return sizes;
    }

    void Clear()
    {
        foreach (var o in made) if (o != null) Dispose(o);
        made.Clear();
    }

    static void Dispose(Object o)
    {
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }
}
