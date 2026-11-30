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
// Menu  Bowling > Build Level 5 Scene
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

        var track = new GameObject("Track").transform;
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        foreach (var p in new[] { "Straight_2m", "Ramp_Up_1.5m", "Straight_2m", "Ramp_Down_1.5m", "Straight_2m" })
            PlacePiece(TrackFolder + "/" + p + ".prefab", track, ref pos, ref rot);

        AddDeckBallAndCamera(track, pos, 0f, 0f, 7f);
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

        // 6. Pit floor far below, so lost balls stop somewhere
        var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pit.name = "Pit";
        pit.transform.SetParent(track, false);
        pit.transform.position = new Vector3(0f, -3f, 9f);
        pit.transform.localScale = new Vector3(8f, 0.2f, 14f);

        Vector3 deckStart = landing.transform.position + new Vector3(0f, landing.Rise, landing.length);
        AddDeckBallAndCamera(track, deckStart, -0.35f, 10f, 8f);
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
        falling.leadOut = 4f;
        falling.fallingWidth = 1.5f;   // values tuned in the editor on 2026-11-30
        falling.topFlatness = 0.31f;
        falling.Rebuild();
        PrefabUtility.RecordPrefabInstancePropertyModifications(falling);

        // Then the pins
        Vector3 pos = falling.transform.TransformPoint(falling.ExitLocal);
        AddDeckBallAndCamera(track, pos, 0f, 0f, 8f);
        Finish(path);
    }

    // ------------------------------------------------------------------ helpers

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
    static void AddDeckBallAndCamera(Transform track, Vector3 deckStart, float ballOffset, float ballAngle, float ballSpeed)
    {
        Vector3 pos = deckStart;
        Quaternion rot = Quaternion.identity;
        PlacePiece(Straight6Path, track, ref pos, ref rot);

        var rackGo = new GameObject("PinRack");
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
