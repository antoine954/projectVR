using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Inspector for LevelStage with a preview, so the Arena can be seen without pressing Play.
//   Show Room + Level   opens the room scene next to the Arena and shows the chosen level in place
//   Hide Preview        removes the level and closes the room scene again
// The preview level is never saved into the Arena, and the preview is closed automatically
// when you press Play (the game loads the room by itself).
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
                if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) floorY = b.max.y;
            }

        // The level, placed exactly where the game will put it (pin deck level with the floor)
        if (preview != null) DestroyImmediate(preview);
        float startHeight = floorY - info.deckHeight;
        preview = (GameObject)PrefabUtility.InstantiatePrefab(info.gameObject, stage.gameObject.scene);
        preview.name = "PREVIEW " + info.levelName;
        preview.transform.SetPositionAndRotation(
            new Vector3(stage.transform.position.x, startHeight, stage.transform.position.z), stage.transform.rotation);
        foreach (var t in preview.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.DontSave;   // never saved into the Arena

        // Piston at the level's start height, so the booth and screens are where they will be
        if (stage.piston != null)
        {
            Undo.RecordObject(stage.piston, "Preview level");
            var pp = stage.piston.position;
            stage.piston.position = new Vector3(pp.x, startHeight, pp.z);
        }
        SceneView.RepaintAll();
    }

    static void HidePreview()
    {
        if (preview != null) DestroyImmediate(preview);
        preview = null;

        var stage = Object.FindAnyObjectByType<LevelStage>();
        if (stage == null) return;
        Scene room = SceneManager.GetSceneByPath(stage.roomScenePath);
        if (!room.isLoaded || SceneManager.sceneCount < 2) return;
        // Ask before closing if something in the room was changed by hand
        if (room.isDirty && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[] { room })) return;
        EditorSceneManager.CloseScene(room, true);
    }
}
