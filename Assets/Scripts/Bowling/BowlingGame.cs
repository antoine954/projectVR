using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs a 10-frame bowling game:
//  - records the pins knocked down after each roll (from PinSettleDetector),
//  - between the 1st and 2nd roll of a frame, removes the fallen pins and re-spots the standing ones,
//  - re-racks all 10 pins after a strike, a spare, or the end of a frame,
//  - sends the ball back and updates the scoreboard.
public class BowlingGame : MonoBehaviour
{
    public static BowlingGame Instance { get; private set; }

    public PinRack rack;
    public PinSettleDetector detector;
    [Tooltip("Time the player can watch the result before the pinsetter clears the deck.")]
    public float sweepDelay = 1.5f;

    [Header("Scoreboard")]
    [Tooltip("Where the player throws from. Defaults to the TestBall, then the main camera.")]
    public Transform playerAnchor;
    [Tooltip("Distance in front of the start position, towards the pins (m).")]
    public float boardDistance = 4f;
    [Tooltip("Height above the start position (m).")]
    public float boardHeight = 2f;
    [Tooltip("1 pixel = this many metres. 0.0025 gives a board about 3.5 m wide.")]
    public float boardScale = 0.0025f;

    public BowlingScore Score { get; } = new BowlingScore();
    public bool CanThrow => !busy && !Score.IsGameOver;

    ScoreBoard board;
    bool busy;
    int pinsStanding = 10;

    void Awake()
    {
        Instance = this;
        if (rack == null) rack = FindAnyObjectByType<PinRack>();
        if (detector == null && rack != null) detector = rack.GetComponent<PinSettleDetector>();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable() => GameEvents.OnPinsSettled += HandlePinsSettled;
    void OnDisable() => GameEvents.OnPinsSettled -= HandlePinsSettled;

    void Start()
    {
        if (playerAnchor == null)
        {
            var ball = FindAnyObjectByType<TestBall>();
            if (ball != null) playerAnchor = ball.transform;
            else if (Camera.main != null) playerAnchor = Camera.main.transform;
        }

        Vector3 start = playerAnchor != null ? playerAnchor.position : rack.transform.position;
        Vector3 dir = rack.transform.position - start;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

        Vector3 pos = start + dir * boardDistance + Vector3.up * boardHeight;
        board = ScoreBoard.Create(pos, Quaternion.LookRotation(dir), boardScale);
        board.Refresh(Score, "Frame 1 - Lancer 1");
    }

    // Added for the Arena (LevelStage): a new track with its own pins has replaced the old one.
    // The score is kept; the new track starts with a full rack of 10 pins.
    public void UseRack(PinRack newRack)
    {
        Instance = this;   // the room scene may have created a second BowlingGame; this one is in charge
        rack = newRack;
        detector = newRack != null ? newRack.GetComponent<PinSettleDetector>() : null;
        pinsStanding = 10;
    }

    public void NewGame()
    {
        StopAllCoroutines();
        if (detector != null) detector.StopWatching();
        StartCoroutine(NewGameRoutine());
    }

    IEnumerator NewGameRoutine()
    {
        busy = true;
        Score.Reset();
        GameEvents.OnBallReturn?.Invoke();
        board.Refresh(Score, "Nouvelle partie...");
        yield return rack.MagicReset(true, DeckY);
        pinsStanding = 10;
        busy = false;
        board.Refresh(Score, "Frame 1 - Lancer 1");
    }

    float DeckY => detector != null ? detector.deckY : rack.transform.position.y;

    void HandlePinsSettled(int down)
    {
        if (busy || Score.IsGameOver) return;
        busy = true;

        Score.GetPosition(out int frameBefore, out _, out _);
        int standingBefore = pinsStanding;
        down = Mathf.Clamp(down, 0, standingBefore);
        Score.AddRoll(down);
        pinsStanding = standingBefore - down;

        Score.GetPosition(out int frameAfter, out int rollAfter, out bool over);

        string msg;
        if (down == 10 && standingBefore == 10) msg = "STRIKE !";
        else if (pinsStanding == 0) msg = "SPARE !";
        else if (down == 0) msg = "Rate...";
        else msg = down + (down > 1 ? " quilles" : " quille");
        board.Refresh(Score, msg);

        bool fullRack = over || pinsStanding == 0 || frameAfter != frameBefore;
        StartCoroutine(NextRoll(fullRack, over, frameAfter, rollAfter));
    }

    IEnumerator NextRoll(bool fullRack, bool over, int frame, int roll)
    {
        yield return new WaitForSeconds(sweepDelay);

        if (over)
        {
            board.Refresh(Score, "Partie terminee ! Score : " + Score.Total + "  (R pour rejouer)");
            busy = false;
            yield break;
        }

        GameEvents.OnBallReturn?.Invoke();
        board.Refresh(Score, fullRack ? "Nouvelles quilles..." : "Les quilles tombees disparaissent...");

        yield return rack.MagicReset(fullRack, DeckY);
        if (fullRack) pinsStanding = 10;

        board.Refresh(Score, "Frame " + (frame + 1) + " - Lancer " + (roll + 1));
        busy = false;
    }

    // Adds the game automatically to any scene that has a PinRack, so nothing needs to be set up by hand.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        Ensure();
        SceneManager.sceneLoaded += (s, m) => Ensure();
    }

    static void Ensure()
    {
        if (FindAnyObjectByType<BowlingGame>() != null) return;
        var rack = FindAnyObjectByType<PinRack>();
        if (rack != null) rack.gameObject.AddComponent<BowlingGame>();
    }
}
