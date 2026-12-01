using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds track piece prefabs and level scenes from code.
// Menu  Bowling > Build Track Pieces
// Menu  Bowling > Build Level 2 Scene
// Menu  Bowling > Build Level 3 Scene
// Menu  Bowling > Build Level 4 Scene
// Menu  Bowling > Build Level 5 Scene
// Menu  Bowling > Build Level 6 Scene
// Menu  Bowling > Build Level 7 Scene
// Menu  Bowling > Build Level 8 Scene
// Menu  Bowling > Build Level 9 Scene
// Menu  Bowling > Build Level 10 Scene
// Menu  Bowling > Build Bonus Level (The Rift)
// Menu  Bowling > Build Level 1 Scene
// Menu  Bowling > Export Level Prefabs
// Menu  Bowling > Build Arena Scene
public static class TrackBuilder
{
    const string TrackFolder = "Assets/Prefabs/Track";
    const string MeshFolder = "Assets/Prefabs/Track/Meshes";
    const string PinPrefabPath = "Assets/Prefabs/Pin.prefab";
    const string Straight6Path = "Assets/Prefabs/Track/Straight_6m.prefab";

    // Shared sizes (metres), matching Straight_6m
    const float HalfWidth = 0.525f;      // lane is 1.05 m wide
    const float FloorThickness = 0.1f;
    const float WallThickness = 0.05f;
    const float WallHeight = 0.3f;

    // Ramps are 4 m long. The first and last 0.8 m are rounded so the ball
    // does not bump or launch where a ramp meets a flat piece.
    const float RampLength = 4f;
    const float RampBlend = 0.8f;
    const int RampSegments = 40;

    // ------------------------------------------------------------------ pieces

    [MenuItem("Bowling/Build Track Pieces")]
    public static void BuildAllPieces()
    {
        EnsureFolder(TrackFolder);
        EnsureFolder(MeshFolder);

        BuildStraight(2f);
        BuildStraight(3f);
        BuildStraight(4f);
        BuildRamp(1f, true);
        BuildRamp(1f, false);
        BuildRamp(1.5f, true);
        BuildRamp(1.5f, false);
        BuildLoopPrefab("Loop_Rising", LoopShape.Part.Rising);
        BuildLoopPrefab("Loop_Falling", LoopShape.Part.Falling);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Track pieces built in " + TrackFolder);
    }

    static string Num(float v) => v.ToString(CultureInfo.InvariantCulture);

    static void BuildStraight(float length)
    {
        BuildPiece("Straight_" + Num(length) + "m", length, z => 0f, z => 0f, 1);
    }

    static void BuildRamp(float rise, bool up)
    {
        float h = up ? rise : -rise;
        string name = "Ramp_" + (up ? "Up" : "Down") + "_" + Num(rise) + "m";
        BuildPiece(name, RampLength,
            z => RampHeight(z, RampLength, h, RampBlend),
            z => RampSlope(z, RampLength, h, RampBlend),
            RampSegments);
    }

    // Height profile. Straight slope in the middle, curved blend at both ends,
    // so the piece starts and ends perfectly flat.
    static float RampHeight(float z, float L, float H, float b)
    {
        float k = H / (L - b);
        if (z < b) return k * z * z / (2f * b);
        if (z > L - b) { float r = L - z; return H - k * r * r / (2f * b); }
        return k * b / 2f + k * (z - b);
    }

    static float RampSlope(float z, float L, float H, float b)
    {
        float k = H / (L - b);
        if (z < b) return k * z / b;
        if (z > L - b) return k * (L - z) / b;
        return k;
    }

    static void BuildPiece(string name, float length, Func<float, float> height, Func<float, float> slope, int segments)
    {
        var frames = new List<TrackMesh.Frame>();
        for (int i = 0; i <= segments; i++)
        {
            float z = length * i / segments;
            var f = new TrackMesh.Frame();
            f.pos = new Vector3(0f, height(z), z);
            f.fwd = new Vector3(0f, slope(z), 1f).normalized;
            f.right = Vector3.right;
            f.up = Vector3.Cross(f.fwd, f.right);
            frames.Add(f);
        }

        Material mat = LoadTrackMaterial();
        var root = new GameObject(name);

        MakePart(root.transform, "Floor", SaveMesh(name + "_Floor",
            SweepMesh(frames, -HalfWidth, HalfWidth, -FloorThickness, 0f)), mat);
        MakePart(root.transform, "WallLeft", SaveMesh(name + "_WallLeft",
            SweepMesh(frames, -HalfWidth - WallThickness, -HalfWidth, 0f, WallHeight)), mat);
        MakePart(root.transform, "WallRight", SaveMesh(name + "_WallRight",
            SweepMesh(frames, HalfWidth, HalfWidth + WallThickness, 0f, WallHeight)), mat);

        var start = new GameObject("Start").transform;
        start.SetParent(root.transform, false);
        var end = new GameObject("End").transform;
        end.SetParent(root.transform, false);
        end.localPosition = new Vector3(0f, height(length), length);

        var piece = root.AddComponent<TrackPiece>();
        piece.startPoint = start;
        piece.endPoint = end;

        PrefabUtility.SaveAsPrefabAsset(root, TrackFolder + "/" + name + ".prefab");
        UnityEngine.Object.DestroyImmediate(root);
    }

    // Loop halves are live shapes. The prefab only stores the settings, the mesh is rebuilt
    // whenever an instance is loaded. An existing prefab is left alone so your edits to it are kept.
    static void BuildLoopPrefab(string name, LoopShape.Part part)
    {
        string path = TrackFolder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>().sharedMaterial = LoadTrackMaterial();
        go.AddComponent<MeshCollider>();
        var loop = go.AddComponent<LoopShape>();
        loop.part = part;

        // The generated mesh is temporary, so do not store it in the prefab
        go.GetComponent<MeshFilter>().sharedMesh = null;
        go.GetComponent<MeshCollider>().sharedMesh = null;

        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
    }

    static Mesh SweepMesh(List<TrackMesh.Frame> frames, float x0, float x1, float y0, float y1)
    {
        var tm = new TrackMesh();
        tm.AddSweep(frames, x0, x1, y0, y1);
        return tm.ToMesh("temp");
    }

    static void MakePart(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static Material LoadTrackMaterial()
    {
        var straight = AssetDatabase.LoadAssetAtPath<GameObject>(Straight6Path);
        var floor = straight != null ? straight.transform.Find("Floor") : null;
        var rend = floor != null ? floor.GetComponent<MeshRenderer>() : null;
        if (rend != null && rend.sharedMaterial != null) return rend.sharedMaterial;
        return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
    }

    // Saves the mesh as an asset. Rebuilding reuses the same asset so prefabs keep working.
    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = MeshFolder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        existing.Clear();
        existing.vertices = mesh.vertices;
        existing.uv = mesh.uv;
        existing.triangles = mesh.triangles;
        existing.RecalculateNormals();
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }

    // ------------------------------------------------------------------ levels

    [MenuItem("Bowling/Build Level 2 Scene")]
    public static void BuildLevel2()
    {
        string path = "Assets/Scenes/Level2.unity";
        if (!PrepareNewScene(path)) return;

        // The whole track up to the pins is ONE continuous surface (no joints for the ball to hit).
        // Flat 2, ramp up 1.5 m over 4, flat 2, ramp down 1.5 m over 4, flat 2, then the pin deck.
        // The last flat runs DeckOverlap onto the deck, which sits 1 mm lower (see AddDeckBallAndCamera).
        var track = new GameObject("Track").transform;
        var path2 = AddShape<TrackPath>("TrackPath", track, Vector3.zero, LoadTrackMaterial());
        path2.sections = new List<TrackPath.Section>
        {
            new TrackPath.Section(2f, 0f),
            new TrackPath.Section(4f, 1.5f),
            new TrackPath.Section(2f, 0f),
            new TrackPath.Section(4f, -1.5f),
            new TrackPath.Section(2f + DeckOverlap, 0f),
        };
        path2.Rebuild();

        Vector3 deckStart = path2.transform.TransformPoint(path2.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 7f);
        Finish(path);
    }

    // Level 3. Kicker jump, right banked wall, left banked wall, landing ramp, pins.
    // Falling between pieces is a lost ball. First version, values to tune in the Inspector.
    [MenuItem("Bowling/Build Level 3 Scene")]
    public static void BuildLevel3()
    {
        string path = "Assets/Scenes/Level3.unity";
        if (!PrepareNewScene(path)) return;

        Material mat = LoadTrackMaterial();
        var track = new GameObject("Track").transform;
        var landing = BuildBankedJump(track, mat);

        // Pit floor far below, so lost balls stop somewhere
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(0f, -3f, 9f);
        pit.transform.localScale = new Vector3(8f, 0.2f, 14f);

        Vector3 deckStart = landing.transform.position + new Vector3(0f, landing.Rise, landing.length);
        AddDeckBallAndCamera(track, deckStart, -0.35f, 10f, 8f);
        Finish(path);
    }

    // Shared by Level 3 and Level 10: approach, kicker, right and left banked walls, landing ramp.
    // Returns the landing ramp. Its end is at lane width, in the middle of the lane.
    static RampShape BuildBankedJump(Transform track, Material mat)
    {
        // 1. Approach, 2 m flat
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        PlacePiece(TrackFolder + "/Straight_2m.prefab", track, ref pos, ref rot);

        // 2. Kicker, 2.5 m long, curves up to a 20 degree launch lip
        var kicker = AddShape<RampShape>("Kicker", track, new Vector3(0f, 0f, 2f), mat);
        kicker.length = 2.5f;
        kicker.startAngle = 0f;
        kicker.endAngle = 20f;
        kicker.Rebuild();

        // 3. Right banked wall, bulges right, turns the ball to the left
        var right = AddShape<BankedWall>("WallRight_Banked", track, new Vector3(0.45f, 0.35f, 5.2f), mat);
        right.entryHeading = 30f;
        right.exitHeading = -35f;
        right.radius = 2.5f;
        right.drop = 0.1f;
        right.Rebuild();

        // 4. Left banked wall, lower because the ball falls during the jump, turns it back to the right
        var left = AddShape<BankedWall>("WallLeft_Banked", track, new Vector3(-0.35f, -0.37f, 9.3f), mat);
        left.entryHeading = -30f;
        left.exitHeading = 10f;
        left.radius = 2.5f;
        left.drop = 0.1f;
        left.Rebuild();

        // 5. Landing ramp, wide at the top to catch the ball, narrows to lane width at the pins
        var landing = AddShape<RampShape>("LandingRamp", track, new Vector3(0f, -0.25f, 11.5f), mat);
        landing.length = 3f;
        landing.startAngle = -20f;
        landing.endAngle = 0f;
        landing.startWidth = 2.4f;
        landing.endWidth = 1.05f;
        landing.Rebuild();
        return landing;
    }

    // Level 10, Grand Finale. Everything in one run:
    //   kicker jump straight over a gap onto a landing ramp  -> too slow falls in the gap
    //   straight                                            -> keeps the speed for the loop
    //   open-top loop (Level 5)                             -> full commitment
    //   gate lane (Level 6)                                 -> timing and aim
    // Each piece overlaps the previous one and sits 1 mm lower, so the ball rolls off edges.
    [MenuItem("Bowling/Build Level 10 Scene")]
    public static void BuildLevel10()
    {
        string path = "Assets/Scenes/Level10.unity";
        if (!PrepareNewScene(path)) return;

        Material mat = LoadTrackMaterial();
        var track = new GameObject("Track").transform;

        // 1. Approach 2 m, then the same kicker as Level 3 (2.5 m, curves up to a 20 degree lip)
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        PlacePiece(TrackFolder + "/Straight_2m.prefab", track, ref pos, ref rot);

        var kicker = AddShape<RampShape>("Kicker", track, new Vector3(0f, 0f, 2f), mat);
        kicker.length = 2.5f;
        kicker.startAngle = 0f;
        kicker.endAngle = 20f;
        kicker.Rebuild();
        float lipZ = kicker.transform.position.z + kicker.length;

        // 2. The gap, then the landing ramp exactly where Level 3 has it (7 m after the lip),
        //    wide at the top, narrows to lane width.
        var landing = AddShape<RampShape>("LandingRamp", track, new Vector3(0f, -0.25f, lipZ + 7f), mat);
        landing.length = 3f;
        landing.startAngle = -20f;
        landing.endAngle = 0f;
        landing.startWidth = 2.4f;
        landing.endWidth = 1.05f;
        landing.Rebuild();
        Vector3 p = landing.transform.position + new Vector3(0f, landing.Rise, landing.length);

        // 3. Straight path to the loop (5 m flat)
        var straight = AddShape<TrackPath>("Straight", track, p + new Vector3(0f, -0.001f, -DeckOverlap), mat);
        straight.sections = new List<TrackPath.Section> { new TrackPath.Section(5f + DeckOverlap, 0f) };
        straight.Rebuild();
        p = straight.transform.TransformPoint(straight.EndLocal);

        // 4. The open-top loop, two halves
        var rising = PlaceLoopHalf("Loop_Rising", track, p + new Vector3(0f, -0.001f, -DeckOverlap));
        rising.leadIn = 1f + DeckOverlap;
        rising.Rebuild();
        PrefabUtility.RecordPrefabInstancePropertyModifications(rising);

        var falling = PlaceLoopHalf("Loop_Falling", track, rising.transform.position + new Vector3(rising.sideOffset, 0f, rising.leadIn));
        falling.leadIn = rising.leadIn;
        falling.leadOut = 2f;
        falling.fallingWidth = 1.5f;
        falling.topFlatness = 0.31f;
        falling.Rebuild();
        PrefabUtility.RecordPrefabInstancePropertyModifications(falling);
        p = falling.transform.TransformPoint(falling.ExitLocal);

        // 5. Gate lane, 6 m, with the sliding gate in the middle
        var gateLane = AddShape<TrackPath>("GateLane", track, p + new Vector3(0f, -0.001f, -DeckOverlap), mat);
        gateLane.sections = new List<TrackPath.Section> { new TrackPath.Section(DeckOverlap + 6f + DeckOverlap, 0f) };
        gateLane.Rebuild();

        var gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gate.name = "Gate";
        gate.transform.SetParent(track, false);
        gate.transform.position = gateLane.transform.position + new Vector3(0f, 0.2f, DeckOverlap + 3.5f);
        gate.transform.localScale = new Vector3(0.5f, 0.4f, 0.25f);
        gate.GetComponent<MeshRenderer>().sharedMaterial = LoadColorMaterial("ObstacleRed", new Color(0.85f, 0.15f, 0.12f));
        var rb = gate.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var mover = gate.AddComponent<MovingObstacle>();
        mover.mode = MovingObstacle.Mode.Slide;
        mover.distance = 0.275f;
        mover.period = 2.5f;

        // 6. Pit floor far below everything
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(0.5f, -8f, 15f);
        pit.transform.localScale = new Vector3(12f, 0.2f, 40f);

        Vector3 deckStart = gateLane.transform.TransformPoint(gateLane.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 9f);
        Finish(path);
    }

    // Level 4, The Swirl. Straight 4 m, spiral down 2.5 m in 2 turns, straight 3 m, pins at the bottom.
    // A ball that enters too fast flies off in the overflow zone of the first turn.
    [MenuItem("Bowling/Build Level 4 Scene")]
    public static void BuildLevel4()
    {
        string path = "Assets/Scenes/Level4.unity";
        if (!PrepareNewScene(path)) return;

        var track = new GameObject("Track").transform;
        var spiral = AddShape<SpiralShape>("Spiral", track, Vector3.zero, LoadTrackMaterial());
        spiral.descent = 4f;                  // bigger drop = more speed at the bottom
        spiral.leadOut = 3f + DeckOverlap;   // runs onto the deck, see DeckOverlap
        spiral.deckOverlap = DeckOverlap;
        spiral.Rebuild();

        // Pit far below, so lost balls stop somewhere
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(1.5f, -12f, 5f);
        pit.transform.localScale = new Vector3(14f, 0.2f, 20f);

        Vector3 deckStart = spiral.transform.TransformPoint(spiral.ExitLocal - spiral.ExitForward * DeckOverlap);
        var deck = AddDeckBallAndCamera(track, deckStart, 0f, 0f, 5f);

        // Lane guide over the exit straight. It belongs to the PinDeck so it moves with it.
        // It covers the straight after the spiral and stops 0.3 m before the head pin.
        AddLaneGuide(deck, spiral.leadOut - DeckOverlap, 0.2f);

        // From now on the spiral moves the deck to its exit whenever you change it
        spiral.pinDeck = deck;
        spiral.Rebuild();

        // Look down a bit more, the pins are 2.5 m below the player
        var cam = GameObject.Find("Main Camera");
        if (cam != null) cam.transform.rotation = Quaternion.Euler(25f, 0f, 0f);
        Finish(path);
    }

    // Level 5, The Big Loop. Straight, full-width vertical loop, straight, pins.
    // The loop exit is shifted to the right of the entry (Side Offset), so the second half and the pins are shifted too.
    [MenuItem("Bowling/Build Level 5 Scene")]
    public static void BuildLevel5()
    {
        string path = "Assets/Scenes/Level5.unity";
        if (!PrepareNewScene(path)) return;

        Material mat = LoadTrackMaterial();
        var track = new GameObject("Track").transform;

        // Two separate prefabs. Rising = 3 m approach and the climb. Falling = landing side and 4 m after it.
        // Each half is one continuous surface, so there are no joints for the ball to bump on.
        var rising = PlaceLoopHalf("Loop_Rising", track, Vector3.zero);
        rising.leadIn = 3f;
        rising.Rebuild();
        PrefabUtility.RecordPrefabInstancePropertyModifications(rising);

        var falling = PlaceLoopHalf("Loop_Falling", track, new Vector3(rising.sideOffset, 0f, rising.leadIn));
        falling.leadIn = rising.leadIn;
        falling.leadOut = 4f + DeckOverlap;   // runs onto the deck, see DeckOverlap
        falling.fallingWidth = 1.5f;   // values tuned in the editor on 2026-11-30
        falling.topFlatness = 0.31f;
        falling.Rebuild();
        PrefabUtility.RecordPrefabInstancePropertyModifications(falling);

        // Then the pins
        Vector3 pos = falling.transform.TransformPoint(falling.ExitLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, pos, 0f, 0f, 8f);
        Finish(path);
    }

    // Level 6, The Gatekeeper. Plain 12 m lane with a red gate sliding side to side halfway down.
    // There is always a gap on one side. Throw at the right moment, aim for the open side, or both.
    [MenuItem("Bowling/Build Level 6 Scene")]
    public static void BuildLevel6()
    {
        string path = "Assets/Scenes/Level6.unity";
        if (!PrepareNewScene(path)) return;

        var track = new GameObject("Track").transform;
        var lane = AddShape<TrackPath>("TrackPath", track, Vector3.zero, LoadTrackMaterial());
        lane.sections = new List<TrackPath.Section> { new TrackPath.Section(12f + DeckOverlap, 0f) };
        lane.Rebuild();

        // The gate. 0.5 m wide in a 1.05 m lane, sliding 0.275 m each way, so it never enters the walls.
        var gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gate.name = "Gate";
        gate.transform.SetParent(track, false);
        gate.transform.position = new Vector3(0f, 0.2f, 7f);
        gate.transform.localScale = new Vector3(0.5f, 0.4f, 0.25f);
        gate.GetComponent<MeshRenderer>().sharedMaterial = LoadColorMaterial("ObstacleRed", new Color(0.85f, 0.15f, 0.12f));
        var rb = gate.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var mover = gate.AddComponent<MovingObstacle>();
        mover.mode = MovingObstacle.Mode.Slide;
        mover.distance = 0.275f;
        mover.period = 2.5f;

        Vector3 deckStart = lane.transform.TransformPoint(lane.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 5f);
        Finish(path);
    }

    // Level 7, The S-Bend. Straight, gentle left bend, short straight, gentle right bend, straight, pins.
    // Smooth U-shaped channel, the ball banks up the outside of each turn by itself.
    [MenuItem("Bowling/Build Level 7 Scene")]
    public static void BuildLevel7()
    {
        string path = "Assets/Scenes/Level7.unity";
        if (!PrepareNewScene(path)) return;

        // Gentle bends, 30 degrees each on a 6 m radius
        const float turnAngle = 30f;
        const float turnRadius = 6f;
        float turnLength = turnAngle * Mathf.Deg2Rad * turnRadius;

        var track = new GameObject("Track").transform;
        var channel = AddShape<ChannelPath>("ChannelPath", track, Vector3.zero, LoadTrackMaterial());
        channel.segments = new List<ChannelPath.Segment>
        {
            new ChannelPath.Segment(3f, 0f),
            new ChannelPath.Segment(turnLength, -turnAngle),   // left
            new ChannelPath.Segment(1f, 0f),
            new ChannelPath.Segment(turnLength, turnAngle),    // right
            new ChannelPath.Segment(3f + DeckOverlap, 0f),
        };
        channel.deckOverlap = DeckOverlap;
        channel.Rebuild();

        Vector3 deckStart = channel.transform.TransformPoint(channel.ExitLocal - channel.ExitForward * DeckOverlap);
        var deck = AddDeckBallAndCamera(track, deckStart, 0f, 0f, 6f);

        // Straighten the ball on the last straight before the pins
        AddLaneGuide(deck, 3f, 0.2f);

        // From now on the track moves the deck to its end whenever you change it
        channel.pinDeck = deck;
        channel.Rebuild();
        Finish(path);
    }

    // Level 8, The Turntable. Full-width lane ending at a round pit. A full-width bridge across the pit
    // spins slowly around its middle. Only when it lines up with the lane can the ball cross; otherwise it falls.
    // The bridge ends are arcs of the circle it turns in, and the lane ends are matching hollow arcs just
    // outside it, so the bridge turns freely and leaves an even 5 cm gap when lined up.
    // Each piece sits 1 mm lower than the one before, so the ball rolls off edges instead of hitting them.
    [MenuItem("Bowling/Build Level 8 Scene")]
    public static void BuildLevel8()
    {
        string path = "Assets/Scenes/Level8.unity";
        if (!PrepareNewScene(path)) return;

        Material mat = LoadTrackMaterial();
        const float bridgeRadius = 1.2f;    // the bridge is 2.4 m long, its ends are arcs of this radius
        const float pitRadius = 1.25f;      // lane ends hug a circle 5 cm bigger
        const float approachLength = 5f;

        var track = new GameObject("Track").transform;

        // 1. Approach, full width, hollowed end around the turntable
        var approach = AddShape<ArcLane>("Approach", track, Vector3.zero, mat);
        approach.length = approachLength;
        approach.endShape = ArcLane.EndShape.Concave;
        approach.endRadius = pitRadius;
        approach.Rebuild();
        float centreZ = approachLength + pitRadius;

        // 2. The turntable. The root spins (kinematic Rigidbody + MovingObstacle), the bridge is its child.
        var table = new GameObject("Turntable");
        table.transform.SetParent(track, false);
        table.transform.position = new Vector3(0f, -0.001f, centreZ);
        var rb = table.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var spin = table.AddComponent<MovingObstacle>();
        spin.mode = MovingObstacle.Mode.Spin;
        spin.spinSpeed = 30f;        // degrees per second, lines up every 6 s
        spin.phase = 0.25f;          // starts sideways, so the first throw needs timing

        // Full-width bridge with rounded ends (arcs of its turning circle)
        var bridge = AddShape<ArcLane>("Bridge", table.transform, Vector3.zero, mat);
        bridge.transform.localPosition = new Vector3(0f, 0f, -bridgeRadius);
        bridge.length = bridgeRadius * 2f;
        bridge.startShape = ArcLane.EndShape.Convex;
        bridge.startRadius = bridgeRadius;
        bridge.endShape = ArcLane.EndShape.Convex;
        bridge.endRadius = bridgeRadius;
        bridge.Rebuild();

        // Pillar under the middle, for looks only (no collider)
        var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pillar.name = "Pillar";
        pillar.transform.SetParent(table.transform, false);
        pillar.transform.localPosition = new Vector3(0f, -1.6f, 0f);
        pillar.transform.localScale = new Vector3(0.3f, 1.5f, 0.3f);
        UnityEngine.Object.DestroyImmediate(pillar.GetComponent<Collider>());

        // 3. Exit lane after the pit, full width, hollowed start around the turntable, then the pins
        var exit = AddShape<ArcLane>("Exit", track, new Vector3(0f, -0.002f, centreZ + pitRadius), mat);
        exit.length = 2f + DeckOverlap;
        exit.startShape = ArcLane.EndShape.Concave;
        exit.startRadius = pitRadius;
        exit.Rebuild();

        // 4. Pit floor far below
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(0f, -4f, centreZ);
        pit.transform.localScale = new Vector3(8f, 0.2f, 8f);

        Vector3 deckStart = exit.transform.TransformPoint(exit.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 5f);
        Finish(path);
    }

    // Level 9, Split Path. The lane widens into a fork and a wedge splits it into two full-width lanes:
    //   Left  "The Ledge"  flat, no wall on its outer side. Fast, but drift left and the ball is lost.
    //   Right "The Hump"   walled, with a 0.8 m hill. Safe, but a weak throw rolls back.
    // Both merge back into one lane before the pins. Players pick a route by moving the ball left or right.
    // Each piece sits 1 mm lower than the one before and overlaps it, so the ball rolls off edges.
    [MenuItem("Bowling/Build Level 9 Scene")]
    public static void BuildLevel9()
    {
        string path = "Assets/Scenes/Level9.unity";
        if (!PrepareNewScene(path)) return;

        Material mat = LoadTrackMaterial();
        const float lane = 1.05f;
        const float gap = 0.15f;                       // space between the two branches (their walls sit in it)
        float split = 2f * lane + gap;                 // floor width where the branches start
        float branchX = (lane + gap) / 2f;             // branch centres at -0.6 and +0.6
        const float branchLength = 6f;

        var track = new GameObject("Track").transform;

        // 1. Approach, then the fork widening to two lanes
        var approach = AddShape<TrackPath>("Approach", track, Vector3.zero, mat);
        approach.sections = new List<TrackPath.Section>
        {
            new TrackPath.Section(3f, 0f),
            new TrackPath.Section(1.5f, 0f, 0.8f, split),
        };
        approach.Rebuild();
        float forkEnd = approach.EndLocal.z;

        // 2. Wedge that splits the ball's path, from a point in the fork to the start of the branches
        AddWedge(track, mat, new Vector3(0f, 0f, forkEnd - 1f), 1f, gap, 0.3f);

        // 3. Left branch, The Ledge. No wall on its left (outer) side.
        var ledge = AddShape<TrackPath>("Left_TheLedge", track, new Vector3(-branchX, -0.001f, forkEnd - DeckOverlap), mat);
        ledge.leftWall = false;
        ledge.sections = new List<TrackPath.Section> { new TrackPath.Section(branchLength + DeckOverlap, 0f) };
        ledge.Rebuild();

        // 4. Right branch, The Hump. Up 0.8 m, flat 1 m, down 0.8 m.
        var hump = AddShape<TrackPath>("Right_TheHump", track, new Vector3(branchX, -0.001f, forkEnd - DeckOverlap), mat);
        hump.sections = new List<TrackPath.Section>
        {
            new TrackPath.Section(1f + DeckOverlap, 0f),
            new TrackPath.Section(2f, 0.8f, 0.6f),
            new TrackPath.Section(1f, 0f),
            new TrackPath.Section(2f, -0.8f, 0.6f),
        };
        hump.Rebuild();

        // 5. Merge back to one lane, then a short straight onto the deck
        float mergeStart = forkEnd + branchLength;
        var merge = AddShape<TrackPath>("Merge", track, new Vector3(0f, -0.002f, mergeStart - DeckOverlap), mat);
        merge.width = split;
        merge.sections = new List<TrackPath.Section>
        {
            new TrackPath.Section(1.5f + DeckOverlap, 0f, 0.8f, lane),
            new TrackPath.Section(1.5f + DeckOverlap, 0f),
        };
        merge.Rebuild();

        // 6. Pit floor far below
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(0f, -4f, mergeStart - 2f);
        pit.transform.localScale = new Vector3(10f, 0.2f, 14f);

        Vector3 deckStart = merge.transform.TransformPoint(merge.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        var deck = AddDeckBallAndCamera(track, deckStart, 0f, 0f, 5f);

        // Bring the ball back to the middle after the merge
        AddLaneGuide(deck, 2.5f, 0.2f);
        Finish(path);
    }

    // Triangular divider standing on the floor: a point at 'tip', 'length' long, 'width' wide at its back end.
    static void AddWedge(Transform parent, Material mat, Vector3 tip, float length, float width, float height)
    {
        var frames = new List<TrackMesh.Frame>();
        foreach (float z in new[] { 0f, length })
        {
            var f = new TrackMesh.Frame();
            f.pos = new Vector3(0f, 0f, z);
            f.fwd = Vector3.forward;
            f.right = Vector3.right;
            f.up = Vector3.up;
            frames.Add(f);
        }
        var tm = new TrackMesh();
        tm.AddSweep(frames, i => { float w = i == 0 ? 0.005f : width / 2f; return new Vector4(-w, w, 0f, height); });
        var mesh = tm.ToMesh("Wedge");

        var go = new GameObject("Divider");
        go.transform.SetParent(parent, false);
        go.transform.position = tip;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // Bonus level, The Rift. Looks like a plain 14 m lane. Portals and the magic ride are run by RiftController.
    [MenuItem("Bowling/Build Bonus Level (The Rift)")]
    public static void BuildRift()
    {
        string path = "Assets/Scenes/LevelBonus_Rift.unity";
        if (!PrepareNewScene(path)) return;

        var track = new GameObject("Track").transform;
        var lane = AddShape<TrackPath>("TrackPath", track, Vector3.zero, LoadTrackMaterial());
        lane.sections = new List<TrackPath.Section> { new TrackPath.Section(14f + DeckOverlap, 0f) };
        lane.Rebuild();

        Vector3 deckStart = lane.transform.TransformPoint(lane.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 6f);

        var riftGo = new GameObject("Rift");
        riftGo.transform.SetParent(track, false);
        var rift = riftGo.AddComponent<RiftController>();
        var ball = GameObject.Find("Ball");
        if (ball != null) rift.ball = ball.GetComponent<Rigidbody>();

        // Pull the camera back and up a little so the whole ride is visible
        var cam = GameObject.Find("Main Camera");
        if (cam != null) cam.transform.SetPositionAndRotation(new Vector3(0f, 2.2f, -4f), Quaternion.Euler(12f, 0f, 0f));
        Finish(path);
    }

    // Level 1, Warm-Up Lane. Plain 12 m lane with raised 0.5 m bumper walls, so bad aim bounces instead of missing.
    [MenuItem("Bowling/Build Level 1 Scene")]
    public static void BuildLevel1()
    {
        string path = "Assets/Scenes/Level1.unity";
        if (!PrepareNewScene(path)) return;

        var track = new GameObject("Track").transform;
        var lane = AddShape<TrackPath>("TrackPath", track, Vector3.zero, LoadTrackMaterial());
        lane.wallHeight = 0.5f;
        lane.sections = new List<TrackPath.Section> { new TrackPath.Section(12f + DeckOverlap, 0f) };
        lane.Rebuild();

        Vector3 deckStart = lane.transform.TransformPoint(lane.EndLocal) - new Vector3(0f, 0f, DeckOverlap);
        AddDeckBallAndCamera(track, deckStart, 0f, 0f, 6f);
        Finish(path);
    }

    // ------------------------------------------------------------------ arena

    const string LevelPrefabFolder = "Assets/Prefabs/Levels";

    // Level scenes in play order, and the name shown in the Arena
    static readonly string[,] LevelScenes =
    {
        { "Level1", "Level 1 - Warm-Up Lane" },
        { "Level2", "Level 2 - The Hill" },
        { "Level3", "Level 3 - Banked Walls" },
        { "Level4", "Level 4 - The Swirl" },
        { "Level5", "Level 5 - The Big Loop" },
        { "Level6", "Level 6 - The Gatekeeper" },
        { "Level7", "Level 7 - The S-Bend" },
        { "Level8", "Level 8 - The Turntable" },
        { "Level9", "Level 9 - Split Path" },
        { "Level10", "Level 10 - Grand Finale" },
        { "LevelBonus_Rift", "Bonus - The Rift" },
    };

    // Turns every level scene into a level prefab for the Arena, keeping any changes made in the scenes.
    // Takes the "Track" object of each scene (track, pin deck, pins, obstacles) without the ball and camera.
    [MenuItem("Bowling/Export Level Prefabs")]
    public static void ExportLevelPrefabs()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var missing = new List<string>();
        int done = ExportLevels(missing);

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        string msg = "Exported " + done + " level prefabs to " + LevelPrefabFolder + ".";
        if (missing.Count > 0) msg += "\nSkipped (build these scenes first): " + string.Join(", ", missing);
        Debug.Log(msg);
        EditorUtility.DisplayDialog("Export Level Prefabs", msg, "OK");
    }

    // Does the export. Returns how many levels were exported; scenes that could not be used go in 'missing'.
    static int ExportLevels(List<string> missing)
    {
        EnsureFolder(LevelPrefabFolder);
        EnsureFolder(LevelPrefabFolder + "/Meshes");

        int done = 0;
        for (int i = 0; i < LevelScenes.GetLength(0); i++)
        {
            string sceneName = LevelScenes[i, 0], levelName = LevelScenes[i, 1];
            string scenePath = "Assets/Scenes/" + sceneName + ".unity";
            if (!System.IO.File.Exists(scenePath)) { missing.Add(sceneName); continue; }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var track = GameObject.Find("Track");
            if (track == null) { missing.Add(sceneName + " (no Track object)"); continue; }

            // Everything in the scene belongs to the level except the ball, cameras, lights and
            // post-processing (older levels keep their PinRack next to the Track, not inside it).
            var levelParts = new List<GameObject>();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.GetComponentInChildren<Camera>(true) != null) continue;
                if (go.GetComponentInChildren<Light>(true) != null) continue;
                if (go.GetComponentInChildren<TestBall>(true) != null) continue;
                if (go.GetComponentInChildren<UnityEngine.Rendering.Volume>(true) != null) continue;
                levelParts.Add(go);
            }

            var root = new GameObject(sceneName);
            var info = root.AddComponent<LevelInfo>();
            info.levelName = levelName;

            var rack = UnityEngine.Object.FindAnyObjectByType<PinRack>();
            info.deckHeight = rack != null ? rack.transform.position.y : 0f;

            var testBall = UnityEngine.Object.FindAnyObjectByType<TestBall>();
            if (testBall != null)
            {
                info.ballStart = testBall.transform.position;
                info.ballOffset = testBall.offset;
                info.ballAngle = testBall.aimAngle;
                info.ballSpeed = testBall.speed;
            }

            foreach (var go in levelParts) go.transform.SetParent(root.transform, true);
            PrepareMeshesForPrefab(root, sceneName);
            PrefabUtility.SaveAsPrefabAsset(root, LevelPrefabFolder + "/" + sceneName + ".prefab");
            done++;
            // The scene is not saved, so it stays exactly as it was
        }
        return done;
    }

    // Generated meshes are rebuilt when a level loads, so they are not stored in the prefab.
    // Meshes that only exist inside a scene (for example the Level 9 divider) are saved as assets.
    static void PrepareMeshesForPrefab(GameObject root, string tag)
    {
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var m = mf.sharedMesh;
            if (m == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m))) continue;
            var col = mf.GetComponent<MeshCollider>();
            if ((m.hideFlags & HideFlags.DontSave) != 0)
            {
                mf.sharedMesh = null;
                if (col != null && col.sharedMesh == m) col.sharedMesh = null;
                continue;
            }
            string path = LevelPrefabFolder + "/Meshes/" + tag + "_" + mf.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var copy = UnityEngine.Object.Instantiate(m);
            AssetDatabase.CreateAsset(copy, path);
            mf.sharedMesh = copy;
            if (col != null && col.sharedMesh == m) col.sharedMesh = copy;
        }
        foreach (var col in root.GetComponentsInChildren<MeshCollider>(true))
            if (col.sharedMesh != null && (col.sharedMesh.hideFlags & HideFlags.DontSave) != 0) col.sharedMesh = null;
    }

    // The Arena: the stage system that loads Pastek's room (SampleScene) around it on Play.
    // Exports the level prefabs first, so it always has the latest version of every level.
    [MenuItem("Bowling/Build Arena Scene")]
    public static void BuildArena()
    {
        string path = "Assets/Scenes/Arena.unity";
        if (System.IO.File.Exists(path) &&
            !EditorUtility.DisplayDialog("Arena", "Arena already exists. Replace it?", "Replace", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var missingLevels = new List<string>();
        int exported = ExportLevels(missingLevels);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material mat = LoadTrackMaterial();

        // The stage. Its position is where the track start goes in the room (4 m from the back wall).
        var stageGo = new GameObject("LevelStage");
        stageGo.transform.position = new Vector3(0f, 0f, -4f);
        var stage = stageGo.AddComponent<LevelStage>();
        for (int i = 0; i < LevelScenes.GetLength(0); i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPrefabFolder + "/" + LevelScenes[i, 0] + ".prefab");
            if (prefab != null) stage.levels.Add(prefab.GetComponent<LevelInfo>());
        }

        // Iris floor (shaped from the room's floor when you press Play)
        var irisGo = new GameObject("IrisFloor");
        irisGo.transform.SetParent(stageGo.transform, false);
        stage.iris = irisGo.AddComponent<IrisFloor>();

        // The piston the player stands on. Its top is at its position; the column goes down 30 m.
        var piston = new GameObject("PlayerPiston").transform;
        piston.SetParent(stageGo.transform, false);
        var column = GameObject.CreatePrimitive(PrimitiveType.Cube);
        column.name = "Column";
        column.transform.SetParent(piston, false);
        column.transform.localPosition = new Vector3(0f, -15f, -1.2f);
        column.transform.localScale = new Vector3(2.4f, 30f, 2.4f);
        column.GetComponent<MeshRenderer>().sharedMaterial = mat;
        stage.piston = piston;

        // Camera stands on the piston, so it rides up and down with it (the VR rig will too)
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;   // so the room's bloom and colour settings show
        camGo.transform.SetParent(piston, false);
        camGo.transform.localPosition = new Vector3(0f, 1.8f, -1.5f);
        camGo.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        camGo.AddComponent<FlyCamera>();

        // The ball
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.position = stageGo.transform.position + new Vector3(0f, 0.11f, -0.6f);
        ball.transform.localScale = Vector3.one * 0.22f;
        var rb = ball.AddComponent<Rigidbody>();
        rb.mass = 5.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        stage.ball = ball.AddComponent<TestBall>();

        // The player's booth on the piston: barrier and the three screens
        var boothGo = new GameObject("PlayerBooth");
        boothGo.transform.SetParent(piston, false);
        var booth = boothGo.AddComponent<PlayerBooth>();
        MagicBuilder.BoothMaterials(out var metal, out var frame, out var display);
        booth.metal = metal;
        booth.frameMaterial = frame;
        booth.displayMaterial = display;
        booth.ball = ball.transform;
        booth.Rebuild();
        stage.booth = booth;

        // Floating magic candles above the tracks (select FloatingCandles and use Scatter Candles to rearrange)
        MagicBuilder.AddFloatingCandles(stageGo.transform, stageGo.transform.position + new Vector3(0f, 4.5f, 14f));

        // Far below: catches balls that fall through the open floor
        var catcher = GameObject.CreatePrimitive(PrimitiveType.Cube);
        catcher.name = "Catcher";
        catcher.transform.position = new Vector3(0f, -16f, 10f);
        catcher.transform.localScale = new Vector3(60f, 0.5f, 80f);

        EditorSceneManager.SaveScene(scene, path);
        AddScenesToBuild(path, stage.roomScenePath);

        string msg = "Arena built with " + stage.levels.Count + " levels (" + exported + " exported from their scenes just now).";
        if (missingLevels.Count > 0) msg += "\nMissing level scenes (build them, then build the Arena again): " + string.Join(", ", missingLevels);
        msg += "\nPress Play to start.";
        Debug.Log(msg);
        EditorUtility.DisplayDialog("Build Arena Scene", msg, "OK");
    }

    static void AddScenesToBuild(params string[] paths)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var p in paths)
            if (!list.Exists(s => s.path == p)) list.Add(new EditorBuildSettingsScene(p, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ------------------------------------------------------------------ helpers

    // Plain coloured material, created once in Assets/Prefabs/Track/Materials.
    static Material LoadColorMaterial(string name, Color color)
    {
        string folder = TrackFolder + "/Materials";
        string path = folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) return LoadTrackMaterial();
        EnsureFolder(folder);
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static bool PrepareNewScene(string scenePath)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(scenePath);
        if (System.IO.File.Exists(scenePath) &&
            !EditorUtility.DisplayDialog(name, name + " already exists. Replace it?", "Replace", "Cancel"))
            return false;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        BuildAllPieces();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        return true;
    }

    static void Finish(string scenePath)
    {
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log("Scene built and saved to " + scenePath);
    }

    static T AddShape<T>(string name, Transform parent, Vector3 position, Material mat) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>();
        return go.AddComponent<T>();
    }

    // Temporary pin deck (a plain 6 m straight) starting at deckStart, plus pins, test ball and camera.
    // How far a one-piece track runs onto the pin deck. The deck sits DeckDrop lower, so the ball
    // rolls off the end of the track onto the deck instead of hitting the deck's front edge.
    const float DeckOverlap = 0.3f;
    const float DeckDrop = 0.001f;

    // Pin deck (a plain 6 m straight with a box floor, which the PinDeckTrapdoor needs) starting at deckStart,
    // placed DeckDrop lower, plus pins, test ball and camera.
    // Returns the "PinDeck" object that holds the deck and the pin rack, so it can be moved as one.
    static Transform AddDeckBallAndCamera(Transform track, Vector3 deckStart, float ballOffset, float ballAngle, float ballSpeed)
    {
        deckStart.y -= DeckDrop;
        var deckRoot = new GameObject("PinDeck").transform;
        deckRoot.SetParent(track, false);
        deckRoot.position = deckStart;

        Vector3 pos = deckStart;
        Quaternion rot = Quaternion.identity;
        PlacePiece(Straight6Path, deckRoot, ref pos, ref rot);

        var rackGo = new GameObject("PinRack");
        rackGo.transform.SetParent(deckRoot, false);
        rackGo.transform.position = deckStart + new Vector3(0f, 0f, 0.5f);
        var rack = rackGo.AddComponent<PinRack>();
        rack.pinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PinPrefabPath);
        var settle = rackGo.AddComponent<PinSettleDetector>();
        settle.deckY = deckStart.y;

        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.position = new Vector3(0f, 0.11f, 0.5f);
        ball.transform.localScale = Vector3.one * 0.22f;
        var rb = ball.AddComponent<Rigidbody>();
        rb.mass = 5.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var testBall = ball.AddComponent<TestBall>();
        testBall.rack = rack;
        testBall.speed = ballSpeed;
        testBall.offset = ballOffset;
        testBall.aimAngle = ballAngle;

        var cam = GameObject.Find("Main Camera");
        if (cam != null)
        {
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.8f, -1.5f), Quaternion.Euler(12f, 0f, 0f));
            if (cam.GetComponent<FlyCamera>() == null) cam.AddComponent<FlyCamera>();
        }
        return deckRoot;
    }

    // Invisible lane guide under 'deck' (a PinDeck). It starts 'before' metres before the deck
    // and ends 'into' metres onto the deck. The head pin is 0.5 m onto the deck.
    static LaneGuide AddLaneGuide(Transform deck, float before, float into)
    {
        var go = new GameObject("LaneGuide");
        go.transform.SetParent(deck, false);
        float length = before + into;
        go.transform.localPosition = new Vector3(0f, 0.3f, (into - before) / 2f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.4f, 0.8f, length);
        return go.AddComponent<LaneGuide>();
    }

    static LoopShape PlaceLoopHalf(string prefabName, Transform parent, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrackFolder + "/" + prefabName + ".prefab");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.transform.position = position;
        return inst.GetComponent<LoopShape>();
    }

    static void PlacePiece(string prefabPath, Transform parent, ref Vector3 pos, ref Quaternion rot)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogError("Missing track piece " + prefabPath); return; }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.transform.SetPositionAndRotation(pos, rot);

        var end = inst.transform.Find("End");
        if (end == null) { Debug.LogError(prefabPath + " has no End marker"); return; }
        pos = end.position;
        rot = end.rotation;
    }
}
