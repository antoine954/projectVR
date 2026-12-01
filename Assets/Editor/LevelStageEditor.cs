using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Inspector for LevelStage with a preview, so the Arena can be seen without pressing Play.
//   Show Room + Level   opens the room scene next to the Arena and shows the chosen level in place,
//                       with its pins, the iris floor closed around it (the room's own floor hidden)
//                       and the ball at its start
//   Hide Preview        removes the level and the iris blades, and closes the room scene again
// The preview level, pins and iris blades are never saved into the Arena, and the preview is closed
// automatically when you press Play (the game loads the room by itself).
// Not shown here: the trapdoor floor, the Rift's generated track and the overview screen framing.
[CustomEditor(typeof(LevelStage))]
public class LevelStageEditor : Editor
{
    static GameObject preview;
    static int previewIndex;

    [InitializeOnLoadMethod]
    static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) HidePreview();
        };
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var stage = (LevelStage)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Preview (outside Play mode)", EditorStyles.boldLabel);
        if (stage.levels.Count == 0)
        {
            EditorGUILayout.HelpBox("No levels yet. Use Bowling > Build Arena Scene.", MessageType.Info);
            return;
        }

        var names = stage.levels.Select((l, i) => (i + 1) + ". " + (l != null ? l.levelName : "(missing)")).ToArray();
        previewIndex = Mathf.Clamp(previewIndex, 0, names.Length - 1);
        int picked = EditorGUILayout.Popup("Level", previewIndex, names);

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            // Changing the level while a preview is showing updates it straight away
            if (picked != previewIndex) { previewIndex = picked; if (preview != null) ShowPreview(stage, previewIndex); }
            if (GUILayout.Button("Show Room + Level", GUILayout.Height(26))) ShowPreview(stage, previewIndex);
            if (GUILayout.Button("Hide Preview")) HidePreview();
        }
    }

    static void ShowPreview(LevelStage stage, int index)
    {
        var info = stage.levels[index];
        if (info == null) return;

        // Room scene, opened next to the Arena
        Scene room = SceneManager.GetSceneByPath(stage.roomScenePath);
        if (!room.isLoaded) room = EditorSceneManager.OpenScene(stage.roomScenePath, OpenSceneMode.Additive);

        // Floor height under the stage, and hide (in the Scene view only) what the game switches off
        float floorY = stage.transform.position.y;
        Renderer floor = null;
        foreach (var root in room.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                if (stage.hideInRoom.Contains(go.name)) SceneVisibilityManager.instance.Hide(go, true);
                if (go.name != stage.roomFloorName) continue;
                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                Bounds b = r.bounds;
                Vector3 p = stage.transform.position;
                if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) { floorY = b.max.y; floor = r; }
            }

        // The level, placed exactly where the game will put it (pin deck level with the floor)
        RemovePreviews(stage.gameObject.scene);
        float startHeight = floorY - info.deckHeight;
        preview = (GameObject)PrefabUtility.InstantiatePrefab(info.gameObject, stage.gameObject.scene);
        preview.name = "PREVIEW " + info.levelName;
        preview.transform.SetPositionAndRotation(
            new Vector3(stage.transform.position.x, startHeight, stage.transform.position.z), stage.transform.rotation);

        // Pins on their spots (the game spawns them when the rack starts)
        foreach (var rack in preview.GetComponentsInChildren<PinRack>(true))
            if (rack.pinPrefab != null) rack.SpawnPins();

        // The iris floor, closed around the track, in place of the room's own floor
        if (stage.iris != null && floor != null)
        {
            Bounds fb = floor.bounds;
            Undo.RecordObject(stage.iris, "Preview level");
            Undo.RecordObject(stage.iris.transform, "Preview level");
            stage.iris.open = 0f;
            stage.iris.Build(new Rect(fb.min.x, fb.min.z, fb.size.x, fb.size.z), floorY, floor.sharedMaterial,
                stage.PreviewTrench(preview, floorY));
            SceneVisibilityManager.instance.Hide(floor.gameObject, true);
        }

        foreach (var t in preview.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.DontSave;   // never saved into the Arena
        if (stage.iris != null)
            foreach (Transform blade in stage.iris.transform) blade.gameObject.hideFlags = HideFlags.DontSave;

        // Piston at the level's start height, so the booth and screens are where they will be
        if (stage.piston != null)
        {
            Undo.RecordObject(stage.piston, "Preview level");
            var pp = stage.piston.position;
            stage.piston.position = new Vector3(pp.x, startHeight, pp.z);
        }

        // Ball at the level's start
        if (stage.ball != null)
        {
            Undo.RecordObject(stage.ball.transform, "Preview level");
            // On the booth's pedestal when it has one (the piston has just been moved to the level's height)
            stage.ball.transform.position = stage.booth != null && stage.booth.ballPedestal
                ? stage.booth.BallSpot
                : preview.transform.TransformPoint(info.ballStart);
        }

        // The pictures on the room's walls (removed with the rest of the preview)
        var pictures = new GameObject("PREVIEW Wall Paintings");
        SceneManager.MoveGameObjectToScene(pictures, stage.gameObject.scene);
        pictures.AddComponent<WallPaintings>().Build();
        foreach (var t in pictures.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
        SceneView.RepaintAll();
    }

    // Removes the preview level, including one left over from before the scripts reloaded.
    static void RemovePreviews(Scene scene)
    {
        if (preview != null) DestroyImmediate(preview);
        preview = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name.StartsWith("PREVIEW ")) DestroyImmediate(root);
    }

    static void HidePreview()
    {
        var stage = Object.FindAnyObjectByType<LevelStage>();
        if (stage == null) { RemovePreviews(SceneManager.GetActiveScene()); return; }
        RemovePreviews(stage.gameObject.scene);
        if (stage.iris != null)
            for (int i = stage.iris.transform.childCount - 1; i >= 0; i--)
                if (stage.iris.transform.GetChild(i).name.StartsWith("Blade"))
                    DestroyImmediate(stage.iris.transform.GetChild(i).gameObject);

        Scene room = SceneManager.GetSceneByPath(stage.roomScenePath);
        if (!room.isLoaded || SceneManager.sceneCount < 2) return;
        // Ask before closing if something in the room was changed by hand
        if (room.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { room })) return;
        EditorSceneManager.CloseScene(room, true);
    }
}
