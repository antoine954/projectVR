using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Bowling > VR Setup (Windows + Quest)
// Turns on what the headset needs, so it does not have to be clicked through Project Settings:
//   - the OpenXR loader for Windows (Quest Link / Air Link) and for Android (Quest build)
//   - the Touch controller profiles (Quest, Quest Pro, Quest 3), and Meta Quest Support for Android
//   - Arena as the first scene in the build (the app starts there; the Arena loads the room itself)
// Safe to run again. On Windows the Quest also has to be the active OpenXR runtime
// (Meta Quest Link app > Settings > General > "Set Meta Quest Link as active OpenXR runtime").
public static class VRSetup
{
    const string LoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";

    [MenuItem("Bowling/VR Setup (Windows + Quest)")]
    static void Run()
    {
        var log = new System.Text.StringBuilder();
        foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            EnableLoader(group, log);
            EnableFeatures(group, log);
        }
        ArenaFirst(log);

        AssetDatabase.SaveAssets();
        Debug.Log("VR Setup done:\n" + log);
    }

    static void EnableLoader(BuildTargetGroup group, System.Text.StringBuilder log)
    {
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
        {
            log.AppendLine("  " + group + ": XR Plug-in Management has no settings asset yet. Open Project Settings > XR Plug-in Management once, then run this again.");
            return;
        }
        if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
        if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

        perTarget.SettingsForBuildTarget(group).InitManagerOnStart = true;
        var manager = perTarget.ManagerSettingsForBuildTarget(group);
        bool ok = XRPackageMetadataStore.AssignLoader(manager, LoaderType, group);
        EditorUtility.SetDirty(perTarget);
        log.AppendLine("  " + group + ": OpenXR loader " + (ok ? "on" : "NOT assigned"));
    }

    static void EnableFeatures(BuildTargetGroup group, System.Text.StringBuilder log)
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (settings == null) { log.AppendLine("  " + group + ": no OpenXR settings found"); return; }

        Turn<OculusTouchControllerProfile>(settings, "Oculus Touch controller profile", group, log);
        Turn<MetaQuestTouchProControllerProfile>(settings, "Meta Quest Touch Pro profile", group, log);
        Turn<MetaQuestTouchPlusControllerProfile>(settings, "Meta Quest Touch Plus profile", group, log);
        if (group == BuildTargetGroup.Android) Turn<MetaQuestFeature>(settings, "Meta Quest Support", group, log);
        EditorUtility.SetDirty(settings);
    }

    static void Turn<T>(OpenXRSettings settings, string label, BuildTargetGroup group, System.Text.StringBuilder log)
        where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
    {
        var feature = settings.GetFeature<T>();
        if (feature == null) { log.AppendLine("  " + group + ": " + label + " not found"); return; }
        feature.enabled = true;
        EditorUtility.SetDirty(feature);
        log.AppendLine("  " + group + ": " + label + " on");
    }

    static void ArenaFirst(System.Text.StringBuilder log)
    {
        const string arena = "Assets/Scenes/Arena.unity", room = "Assets/Scenes/SampleScene.unity";
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(arena, true),
            new EditorBuildSettingsScene(room, true),
        };
        log.AppendLine("  Build scenes: Arena, then SampleScene");
    }
}
