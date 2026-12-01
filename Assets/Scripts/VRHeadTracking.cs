using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

// Makes the main camera follow the VR headset: turning your head turns the view,
// and stepping to the side (or forward, or crouching) in the real world moves the
// view the same amount in the game.
//
// Nothing to set up in the scenes: it attaches itself to the main camera whenever a
// headset is running. Without a headset (normal Play mode on the Mac) it does nothing
// and FlyCamera works as before.
//
// The camera's position in the scene is where your head starts. Real-world movement
// is added on top of that.
public class VRHeadTracking : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("VRHeadTracking (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<VRHeadTracking>();
    }

    const string RigName = "VR Rig";
    Camera trackedCamera;
    Transform rig;

    // The rig created for the headset (null when no headset is active). Controller
    // positions are relative to it, just like the head.
    public static Transform Rig { get; private set; }
    // Where the scene camera was placed, in the space of its parent. In the Arena the parent is the
    // player's piston, which moves while the room loads, so a world position would go stale.
    Vector3 sceneCameraLocal;
    InputAction positionAction, rotationAction, trackingStateAction;

    void Awake()
    {
        positionAction      = new InputAction("HeadPosition", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
        rotationAction      = new InputAction("HeadRotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
        trackingStateAction = new InputAction("HeadTrackingState", binding: "<XRHMD>/trackingState", expectedControlType: "Integer");
        positionAction.Enable();
        rotationAction.Enable();
        trackingStateAction.Enable();
    }

    void OnDestroy()
    {
        positionAction?.Dispose();
        rotationAction?.Dispose();
        trackingStateAction?.Dispose();
    }

    void Update()
    {
        // A real headset, or a simulated one (XR Device Simulator from the XR Interaction Toolkit).
        if (!XRSettings.isDeviceActive && InputSystem.GetDevice<XRHMD>() == null) return;

        // Keep the camera we already follow. The Arena loads the room scene, which has a Main Camera
        // of its own for a few frames before it is switched off, and Camera.main could pick that one.
        if (trackedCamera != null && trackedCamera.isActiveAndEnabled) return;

        var cam = Camera.main;
        if (cam == null) return;
        if (cam.transform.parent != null && cam.transform.parent.name == RigName) { trackedCamera = cam; return; }

        trackedCamera = cam;
        Transform camParent = cam.transform.parent;
        sceneCameraLocal = camParent != null ? camParent.InverseTransformPoint(cam.transform.position) : cam.transform.position;
        SetUpRig(cam);
        StartCoroutine(UseStartPoseAsOrigin());
    }

    void SetUpRig(Camera cam)
    {
        Transform camT = cam.transform;

        // The rig sits where the camera was placed in the scene, facing the same way
        // (only the left/right direction; the headset decides up/down tilt).
        rig = new GameObject(RigName).transform;
        Rig = rig;
        rig.SetParent(camT.parent, false);
        rig.position = camT.position;
        rig.rotation = Quaternion.Euler(0f, camT.eulerAngles.y, 0f);

        camT.SetParent(rig, false);
        camT.localPosition = Vector3.zero;
        camT.localRotation = Quaternion.identity;

        // The keyboard fly camera would fight the headset for control of the camera.
        var fly = cam.GetComponent<FlyCamera>();
        if (fly != null) fly.enabled = false;

        // Keep the near clip small so things close to your face don't disappear.
        cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);

        var driver = cam.GetComponent<TrackedPoseDriver>();
        if (driver == null) driver = cam.gameObject.AddComponent<TrackedPoseDriver>();
        driver.enabled = false;
        driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        driver.positionInput = new InputActionProperty(positionAction);
        driver.rotationInput = new InputActionProperty(rotationAction);
        driver.trackingStateInput = new InputActionProperty(trackingStateAction);
        driver.enabled = true;
    }

    // Make the spot where the player stands when the game starts line up with the
    // camera position placed in the scene. Real headsets and the simulator each start
    // the head at a different height, so measure where the head actually is and shift
    // the rig to compensate.
    IEnumerator UseStartPoseAsOrigin()
    {
        var subsystems = new List<XRInputSubsystem>();
        for (int attempt = 0; attempt < 60; attempt++)
        {
            bool done = false;
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems)
            {
                if (s.running && s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device))
                {
                    s.TryRecenter();
                    done = true;
                    break;
                }
            }
            if (done) break;
            yield return null;
        }

        // Let the head pose update after recentering, then line it up.
        yield return null;
        yield return null;
        AlignHeadWithSceneCamera();
    }

    void AlignHeadWithSceneCamera()
    {
        if (rig == null || trackedCamera == null) return;
        Vector3 headOffset = trackedCamera.transform.position - rig.position;
        Vector3 sceneCamera = rig.parent != null ? rig.parent.TransformPoint(sceneCameraLocal) : sceneCameraLocal;
        rig.position = sceneCamera - headOffset;
    }
}
