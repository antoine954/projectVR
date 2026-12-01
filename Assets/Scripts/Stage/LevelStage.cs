using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The Arena: one room, the tracks come and go through the floor.
//
// On Play it loads the room scene (Pastek's SampleScene) around this scene, hides the room's own floor,
// lane, pins, ball and camera, and turns the room's floor into an iris that opens.
// N = next track, P = previous track:
//   the iris opens, the old track sinks into the dark, the player's piston moves to the new start height,
//   the new track rises out of the floor, its pins appear, and the ball is placed at its start.
// Tracks are placed so their PIN DECK is level with the room floor. If a track starts higher than its
// pins, the piston lifts the player up to the start.
//
// This object's position is where the track start goes (sideways and along the room). Its height is
// replaced by the room's floor height once the room is loaded.
public class LevelStage : MonoBehaviour
{
    [Header("Levels (prefabs made by Bowling > Export Level Prefabs)")]
    public List<LevelInfo> levels = new List<LevelInfo>();
    public int startLevel = 0;

    [Header("Room")]
    [Tooltip("The room scene loaded around the Arena when you press Play.")]
    public string roomScenePath = "Assets/Scenes/SampleScene.unity";
    [Tooltip("Objects in the room scene that are switched off while playing (searched by name).")]
    public string[] hideInRoom = { "Piste", "PinRack", "Ball", "Main Camera" };
    [Tooltip("Name of the room's floor object. The one under this stage becomes the iris.")]
    public string roomFloorName = "Ground";

    [Header("Parts")]
    public IrisFloor iris;
    [Tooltip("The column the player stands on. Its top is at its position.")]
    public Transform piston;
    public TestBall ball;
    [Tooltip("The booth on the piston (barrier and screens).")]
    public PlayerBooth booth;

    [Header("Motion")]
    [Tooltip("How far below the floor tracks go when they sink, and where they come up from.")]
    public float sinkDepth = 14f;
    public float trackMoveTime = 2.5f;
    public float irisOpenTime = 1.8f;
    public float pistonMoveTime = 2f;

    [Header("Scoring")]
    [Tooltip("Levels from the start of the list that are scored (one card of 5 frames each). Later ones are practice.")]
    public int scoredLevels = 10;
    [Tooltip("Move on to the next level by itself when the 5th frame of a level is done.")]
    public bool autoAdvance = true;
    [Tooltip("How long the finished card stays up before the next level starts, in seconds.")]
    public float advanceDelay = 3f;

    [Header("Keys")]
    public Key nextKey = Key.N;
    public Key previousKey = Key.P;
    public Key restartKey = Key.Y;

    public int CurrentIndex { get; private set; } = -1;
    public bool Busy { get; private set; } = true;

    [Header("Trench")]
    [Tooltip("Space left open around the track (and the player's piston) when the floor closes again, in metres.")]
    public float trenchMargin = 0.3f;

    [Header("Second room (the Rift)")]
    [Tooltip("The Rift level is played in the second hall. The whole stage, with the player, is carried there when it comes up, and back for any other level.")]
    public bool riftInSecondRoom = true;
    [Tooltip("Where the stage stands in the second hall (world position of the track start). The player's booth stands just behind it.")]
    public Vector3 secondRoomStagePosition = new Vector3(23.36f, 0f, -2.5f);

    float floorY;
    GameObject currentTrack;
    BowlingGame game;
    Rect floorArea;
    Material floorMaterial;
    bool hasFloor;

    struct RoomFloor { public Renderer renderer; public Bounds bounds; public Material material; }
    readonly List<RoomFloor> floors = new List<RoomFloor>();   // each hall's floor with its size (a switched-off floor cannot be measured)
    Renderer hiddenFloor;                                      // the floor that the iris has replaced
    Vector3 homePosition;                                      // where the stage stands in the first hall
    ScreenBlink blink;

    void Awake()
    {
        floorY = transform.position.y;
        homePosition = transform.position;

        // Our own BowlingGame, switched off until the first track is up (it needs a pin rack to start).
        // Creating it now also stops BowlingGame from adding itself to the room's pin rack.
        game = gameObject.AddComponent<BowlingGame>();
        game.enabled = false;
        game.LevelCompleted += OnLevelCompleted;
        if (ball != null) game.playerAnchor = ball.transform;

        gameObject.AddComponent<WallPaintings>();   // six pictures on the room's walls
    }

    IEnumerator Start()
    {
        yield return LoadRoom();
        yield return ChangeLevel(Mathf.Clamp(startLevel, 0, Mathf.Max(0, levels.Count - 1)));
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || Busy) return;
        if (kb[nextKey].wasPressedThisFrame) NextLevel();
        if (kb[previousKey].wasPressedThisFrame) PreviousLevel();
        if (kb[restartKey].wasPressedThisFrame) RestartLevel();
    }

    public void NextLevel()
    {
        if (CanChange) StartCoroutine(ChangeLevel((CurrentIndex + 1) % levels.Count));
    }

    public void PreviousLevel()
    {
        if (CanChange) StartCoroutine(ChangeLevel((CurrentIndex - 1 + levels.Count) % levels.Count));
    }

    // Play this level again: its card is emptied and all 10 pins come back.
    public void RestartLevel()
    {
        if (!Busy && game.enabled) game.RestartLevel();
    }

    // The 5th frame of a level has been scored: after a short pause, on to the next level.
    // The last scored level stays, so its result and the total remain on the board.
    void OnLevelCompleted(int index)
    {
        if (autoAdvance && index < scoredLevels - 1) StartCoroutine(AdvanceAfterPause(index));
    }

    IEnumerator AdvanceAfterPause(int index)
    {
        yield return new WaitForSeconds(advanceDelay);
        while (game.VideoPlaying && CurrentIndex == index) yield return null;   // let a strike or spare video finish
        if (CurrentIndex == index && !Busy) NextLevel();   // not if the player has already moved on
    }

    // ------------------------------------------------------------------ room

    IEnumerator LoadRoom()
    {
        // Aim lines that exist before the room loads are ours; the room's ball makes another one on load.
        var ourLines = new HashSet<LineRenderer>(FindObjectsByType<LineRenderer>(FindObjectsSortMode.None));

        AsyncOperation op = null;
#if UNITY_EDITOR
        op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            roomScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#else
        op = SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(roomScenePath), LoadSceneMode.Additive);
#endif
        if (op == null) { Debug.LogWarning("LevelStage: could not load the room scene " + roomScenePath); yield break; }
        while (!op.isDone) yield return null;

        Scene room = SceneManager.GetSceneByPath(roomScenePath);
        var all = new List<GameObject>();
        foreach (var root in room.GetRootGameObjects()) Collect(root.transform, all);

        // Remember every hall's floor with its size, then let the floor under the stage become the iris
        foreach (var go in all)
        {
            if (go.name != roomFloorName) continue;
            var r = go.GetComponent<Renderer>();
            if (r != null) floors.Add(new RoomFloor { renderer = r, bounds = r.bounds, material = r.sharedMaterial });
        }
        if (!UseFloorUnder(transform.position))
            Debug.LogWarning("LevelStage: no '" + roomFloorName + "' found under the stage, keeping the iris as it is.");

        foreach (var go in all)
            foreach (var n in hideInRoom)
                if (go.name == n) go.SetActive(false);

        // The room's ball made its own aim line in the active scene: remove it
        foreach (var lr in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))
            if (lr.name == "AimLine" && !ourLines.Contains(lr)) Destroy(lr.gameObject);

        // Start with the piston at floor level
        if (piston != null) piston.position = new Vector3(transform.position.x, floorY, transform.position.z);
        Busy = false;
    }

    static void Collect(Transform t, List<GameObject> list)
    {
        list.Add(t.gameObject);
        foreach (Transform c in t) Collect(c, list);
    }

    // The room floor under this position becomes the iris. The floor of the hall that the iris was in
    // before gets switched back on. Returns false if no floor is under the position.
    bool UseFloorUnder(Vector3 position)
    {
        foreach (var f in floors)
        {
            Bounds b = f.bounds;
            if (position.x < b.min.x || position.x > b.max.x || position.z < b.min.z || position.z > b.max.z) continue;

            if (hiddenFloor != null) hiddenFloor.gameObject.SetActive(true);
            floorY = b.max.y;
            floorArea = new Rect(b.min.x, b.min.z, b.size.x, b.size.z);
            floorMaterial = f.material;
            hasFloor = true;
            if (iris != null) iris.Build(floorArea, floorY, floorMaterial);
            f.renderer.gameObject.SetActive(false);
            hiddenFloor = f.renderer;
            return true;
        }
        return false;
    }

    // Carries the player to the other hall: the old track sinks away, the screen goes black, the stage
    // (with the piston, booth, ball pedestal and the player) is moved there, the floor of that hall is opened
    // for the new track, and the screen comes back.
    IEnumerator CarryTo(Vector3 site)
    {
        GameObject leaving = currentTrack;
        if (leaving != null)
        {
            PrepareToMove(leaving, true);
            Vector3 sinkStart = leaving.transform.position;
            yield return Animate(trackMoveTime, t => leaving.transform.position = sinkStart + Vector3.down * sinkDepth * Mathf.SmoothStep(0f, 1f, t));
            Destroy(leaving);
            currentTrack = null;
        }

        if (blink == null) blink = ScreenBlink.Create();
        blink.Show(true);
        yield return new WaitForSeconds(0.3f);

        transform.position = new Vector3(site.x, transform.position.y, site.z);
        if (UseFloorUnder(transform.position))
        {
            if (iris != null) iris.open = 1f;   // open, ready for the new track to rise
            if (piston != null) piston.position = new Vector3(transform.position.x, floorY, transform.position.z);
            if (ball != null)
            {
                ball.SetStartPosition(UsesPedestal ? booth.BallSpot : BallWaitPoint(floorY));
                ball.ResetBall();
            }
        }
        yield return new WaitForSeconds(0.3f);
        blink.Show(false);
    }

    // ------------------------------------------------------------------ level change

    IEnumerator ChangeLevel(int index)
    {
        if (index < 0 || index >= levels.Count || levels[index] == null) yield break;
        Busy = true;
        var info = levels[index];

        // Leaving the track: stop a roll that is still rolling or being scored
        game.AbortRoll();

        // Where this level is played: the Rift in the second hall, every other level in the first
        bool isRift = info.GetComponentInChildren<RiftController>(true) != null;
        Vector3 site = riftInSecondRoom && isRift ? secondRoomStagePosition : homePosition;
        bool otherRoom = hasFloor && new Vector2(site.x - transform.position.x, site.z - transform.position.z).sqrMagnitude > 0.01f;

        // Ball back to the player and parked
        if (ball != null) ball.ResetBall();

        // 1. Open the floor
        if (iris != null && iris.open < 1f) yield return Animate(irisOpenTime, t => iris.open = t, iris.open);

        // 1b. In the other hall: carry the player there first (the old track sinks away on the way)
        if (otherRoom) yield return CarryTo(site);

        // Where the new track goes: its pin deck level with the floor (of the hall the stage is in now)
        float startHeight = floorY - info.deckHeight;
        Vector3 startPos = new Vector3(transform.position.x, startHeight, transform.position.z);

        // 2. Old track sinks while the new one rises, and the piston moves to the new start height
        GameObject oldTrack = currentTrack;
        if (oldTrack != null) PrepareToMove(oldTrack, true);

        var newTrack = Instantiate(info.gameObject, startPos + Vector3.down * sinkDepth, transform.rotation);
        newTrack.name = info.levelName;
        PrepareToMove(newTrack, false);

        Vector3 oldFrom = oldTrack != null ? oldTrack.transform.position : Vector3.zero;
        float pistonFrom = piston != null ? piston.position.y : startHeight;
        float time = Mathf.Max(trackMoveTime, pistonMoveTime);
        yield return Animate(time, t =>
        {
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * time / trackMoveTime));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t * time - (time - trackMoveTime)) / trackMoveTime));
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * time / pistonMoveTime));
            if (oldTrack != null) oldTrack.transform.position = oldFrom + Vector3.down * sinkDepth * sink;
            newTrack.transform.position = startPos + Vector3.down * sinkDepth * (1f - rise);
            float pistonY = Mathf.Lerp(pistonFrom, startHeight, lift);
            if (piston != null)
            {
                var p = piston.position;
                piston.position = new Vector3(p.x, pistonY, p.z);
            }
            // The ball rides on the piston while the tracks move
            if (ball != null) ball.SetStartPosition(UsesPedestal ? booth.BallSpot : BallWaitPoint(pistonY));
        });

        if (oldTrack != null) Destroy(oldTrack);
        currentTrack = newTrack;
        CurrentIndex = index;

        // 3. The new track is in place: switch on its pins and hand everything over
        newTrack.transform.position = startPos;
        Arrive(newTrack, info);
        if (booth != null)
        {
            var rack = newTrack.GetComponentInChildren<PinRack>();
            booth.OnLevelArrived(TrackBounds(newTrack), info.levelName, rack != null ? rack.transform : null, info.gameObject);
        }

        // 4. The floor closes again around the track, leaving a trench the track sits in
        if (iris != null && hasFloor)
        {
            iris.Build(floorArea, floorY, floorMaterial, TrenchAround(newTrack));
            iris.open = 1f;
            yield return Animate(irisOpenTime, t => iris.open = 1f - t);
        }
        Busy = false;
    }

    // Rectangle (world X/Z) around the track and the player's piston, plus a margin.
    // Deep parts (pit catchers, the pillar under the turntable) are ignored.
    Rect TrenchAround(GameObject track)
    {
        Bounds b = TrackBounds(track);
        float xMin = Mathf.Min(b.min.x, transform.position.x - 1.2f), xMax = Mathf.Max(b.max.x, transform.position.x + 1.2f); // + the piston
        float zMin = Mathf.Min(b.min.z, transform.position.z - 2.4f), zMax = Mathf.Max(b.max.z, transform.position.z);
        return Rect.MinMaxRect(xMin - trenchMargin, zMin - trenchMargin, xMax + trenchMargin, zMax + trenchMargin);
    }

    // For the editor preview: the same trench, with the floor height given because LoadRoom has not run.
    public Rect PreviewTrench(GameObject track, float groundY)
    {
        floorY = groundY;
        return TrenchAround(track);
    }

    // The visible track (without pit catchers, the turntable pillar and other deep parts).
    Bounds TrackBounds(GameObject track)
    {
        bool any = false;
        var result = new Bounds(transform.position, Vector3.zero);
        foreach (var r in track.GetComponentsInChildren<Renderer>())
        {
            if (r is LineRenderer || r is ParticleSystemRenderer) continue;
            if (r.name == "Pit" || r.name == "Pillar") continue;
            Bounds b = r.bounds;
            if (b.max.y < floorY - 1f) continue;
            if (!any) { result = b; any = true; } else result.Encapsulate(b);
        }
        return result;
    }

    bool UsesPedestal => booth != null && booth.ballPedestal;

    // Where the ball waits on top of the piston while the tracks are moving (when there is no pedestal)
    Vector3 BallWaitPoint(float pistonTop)
    {
        return new Vector3(transform.position.x, pistonTop + 0.11f, transform.position.z - 0.6f);
    }

    // Any time the stage is not already moving. A roll still being scored is stopped by ChangeLevel.
    bool CanChange => !Busy && levels.Count > 0;

    // Before a track moves: its pins are switched off (they are physics objects and would be left behind),
    // and the Rift and moving obstacles are paused.
    static void PrepareToMove(GameObject track, bool leaving)
    {
        foreach (var rack in track.GetComponentsInChildren<PinRack>(true))
        {
            if (leaving) rack.ClearPins();
            rack.gameObject.SetActive(false);
        }
        foreach (var rift in track.GetComponentsInChildren<RiftController>(true)) rift.enabled = false;
    }

    void Arrive(GameObject track, LevelInfo info)
    {
        // Pins: switching the rack on runs its Start, which spawns the pins and sets up the trapdoor
        PinRack rack = null;
        foreach (var r in track.GetComponentsInChildren<PinRack>(true))
        {
            r.gameObject.SetActive(true);
            var settle = r.GetComponent<PinSettleDetector>();
            if (settle != null) settle.deckY = r.transform.position.y;   // the deck moved, update the height used to count pins
            rack = r;
        }

        foreach (var rift in track.GetComponentsInChildren<RiftController>(true))
        {
            if (ball != null) rift.ball = ball.GetComponent<Rigidbody>();
            rift.enabled = true;
        }

        if (ball != null)
        {
            ball.rack = rack;
            ball.offset = info.ballOffset;
            ball.aimAngle = info.ballAngle;
            ball.speed = info.ballSpeed;
            // The ball waits on the booth's pedestal, at hand height. A keyboard throw still starts at the track.
            Vector3 trackStart = track.transform.TransformPoint(info.ballStart);
            ball.SetStartPosition(UsesPedestal ? booth.BallSpot : trackStart);
            ball.SetKeyboardLaunchPosition(trackStart);
            ball.ResetBall();
        }

        game.UseRack(rack, CurrentIndex, CurrentIndex < scoredLevels);   // each scored level has its own card
        if (!game.enabled) game.enabled = true;   // first track: the game starts now
    }

    static IEnumerator Animate(float duration, System.Action<float> step, float from = 0f)
    {
        float t = from * duration;
        while (t < duration)
        {
            t += Time.deltaTime;
            step(Mathf.Clamp01(t / duration));
            yield return null;
        }
        step(1f);
    }

    void OnGUI()
    {
        string name = CurrentIndex >= 0 && CurrentIndex < levels.Count && levels[CurrentIndex] != null
            ? levels[CurrentIndex].levelName : "...";
        GUI.Label(new Rect(10, Screen.height - 30, 900, 25),
            $"Track {CurrentIndex + 1}/{levels.Count}  {name}    N next track    P previous track" + (Busy ? "    (changing...)" : ""));
    }
}
