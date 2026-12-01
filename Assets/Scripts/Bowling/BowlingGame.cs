using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs a bowling card of 5 frames:
//  - records the pins knocked down after each roll (from PinSettleDetector),
//  - between the 1st and 2nd roll of a frame, removes the fallen pins and re-spots the standing ones,
//  - re-racks all 10 pins after a strike, a spare, or the end of a frame,
//  - sends the ball back and updates the scoreboard.
//
// Two ways to play:
//  - one track, one card (any scene with a PinRack);
//  - the Arena (LevelStage calls UseRack): every level has its own card. When its 5th frame is done the
//    level is finished (LevelCompleted), and the result stays on the board until the level is restarted.
//    The bonus track after the last scored level is practice and is not scored.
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
    [Tooltip("1 pixel = this many metres. 0.0035 gives a board about 2.5 m wide.")]
    public float boardScale = 0.0035f;

    // The card of the level being played.
    public BowlingScore Score { get; private set; } = new BowlingScore();
    public bool CanThrow => !busy && (practice || !Score.IsGameOver);

    // Arena: raised with the level index when a level's last frame has been scored.
    public System.Action<int> LevelCompleted;

    // Sum of the levels that are finished.
    public int GrandTotal
    {
        get
        {
            int total = 0;
            foreach (var card in cards.Values) if (card.IsGameOver) total += card.Total;
            return total;
        }
    }

    ScoreBoard board;
    bool busy;
    int pinsStanding = 10;

    // Arena only. levelIndex: -1 = a plain one-track game. cards: one per scored level.
    int levelIndex = -1;
    bool practice;
    readonly Dictionary<int, BowlingScore> cards = new Dictionary<int, BowlingScore>();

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
        board.Refresh(Score, StartMessage());
    }

    // Added for the Arena (LevelStage): a new track with its own pins has replaced the old one.
    // 'level' is the track's position in the level list; 'scored' is false for the practice track.
    // A level that is finished keeps its card until it is restarted. A level that was left half played
    // starts again with an empty card and a full rack of 10 pins.
    public void UseRack(PinRack newRack, int level, bool scored)
    {
        Instance = this;   // the room scene may have created a second BowlingGame; this one is in charge
        rack = newRack;
        detector = newRack != null ? newRack.GetComponent<PinSettleDetector>() : null;
        pinsStanding = 10;
        busy = false;

        levelIndex = level;
        practice = !scored;
        if (practice)
        {
            Score = new BowlingScore();
        }
        else
        {
            if (!cards.TryGetValue(level, out var card)) { card = new BowlingScore(); cards[level] = card; }
            if (!card.IsGameOver) card.Reset();
            Score = card;
        }
        if (board != null) board.Refresh(Score, StartMessage());
    }

    // Arena: the player is leaving this track. Stops a roll that is still being watched or scored.
    public void AbortRoll()
    {
        StopAllCoroutines();
        if (detector != null) detector.StopWatching();
        if (board != null) board.StopVideo();
        busy = false;
    }

    // True while a strike or spare video covers the scoreboard.
    public bool VideoPlaying => board != null && board.IsVideoPlaying;

    // Arena: play this level again. Its card is emptied and all 10 pins come back.
    public void RestartLevel()
    {
        StopAllCoroutines();
        if (detector != null) detector.StopWatching();
        StartCoroutine(ResetRoutine("On rejoue...", false));
    }

    // Everything from the start: in the Arena that also forgets the other levels.
    public void NewGame()
    {
        StopAllCoroutines();
        if (detector != null) detector.StopWatching();
        StartCoroutine(ResetRoutine("Nouvelle partie...", true));
    }

    IEnumerator ResetRoutine(string message, bool allLevels)
    {
        busy = true;
        if (board != null) board.StopVideo();
        if (allLevels && levelIndex >= 0 && !practice)
        {
            cards.Clear();
            Score = new BowlingScore();
            cards[levelIndex] = Score;
        }
        else Score.Reset();

        GameEvents.OnBallReturn?.Invoke();
        board.Refresh(Score, message);
        yield return rack.MagicReset(true, DeckY);
        pinsStanding = 10;
        busy = false;
        board.Refresh(Score, StartMessage());
    }

    float DeckY => detector != null ? detector.deckY : rack.transform.position.y;

    static string FrameText(int frame, int roll) =>
        "Frame " + (frame + 1) + "/" + BowlingScore.Frames + " - Lancer " + (roll + 1);

    string StartMessage()
    {
        if (practice) return "Niveau bonus - entrainement (pas de score)";
        if (Score.IsGameOver) return DoneMessage();
        Score.GetPosition(out int frame, out int roll, out _);
        return FrameText(frame, roll);
    }

    string DoneMessage()
    {
        if (levelIndex < 0) return "Partie terminee ! Score : " + Score.Total + "  (R pour rejouer)";
        return "Niveau termine ! Score : " + Score.Total + "   Total : " + GrandTotal + "   (A : suivant, Y : rejouer)";
    }

    void HandlePinsSettled(int down)
    {
        if (busy) return;
        if (!practice && Score.IsGameOver) return;
        busy = true;

        int standingBefore = pinsStanding;
        down = Mathf.Clamp(down, 0, standingBefore);
        pinsStanding = standingBefore - down;

        // over: the card is full. Practice never ends: all 10 pins come back after every roll.
        bool over, fullRack;
        int frameAfter, rollAfter;
        if (practice)
        {
            over = false;
            fullRack = true;
            frameAfter = rollAfter = 0;
        }
        else
        {
            Score.GetPosition(out int frameBefore, out _, out _);
            Score.AddRoll(down);
            Score.GetPosition(out frameAfter, out rollAfter, out over);
            fullRack = over || pinsStanding == 0 || frameAfter != frameBefore;
        }

        string msg;
        if (down == 10 && standingBefore == 10)
        {
            msg = "STRIKE !";
            if (board != null) board.PlayStrikeVideo();
        }
        else if (pinsStanding == 0)
        {
            msg = "SPARE !";
            if (board != null) board.PlaySpareVideo();
        }
        else if (down == 0) msg = "Rate...";
        else msg = down + (down > 1 ? " quilles" : " quille");
        board.Refresh(Score, msg);

        StartCoroutine(NextRoll(fullRack, over, frameAfter, rollAfter));
    }

    IEnumerator NextRoll(bool fullRack, bool over, int frame, int roll)
    {
        yield return new WaitForSeconds(sweepDelay);

        if (over)
        {
            if (levelIndex >= 0) GameEvents.OnBallReturn?.Invoke();
            board.Refresh(Score, DoneMessage());
            busy = false;
            if (levelIndex >= 0) LevelCompleted?.Invoke(levelIndex);
            yield break;
        }

        GameEvents.OnBallReturn?.Invoke();
        board.Refresh(Score, fullRack ? "Nouvelles quilles..." : "Les quilles tombees disparaissent...");

        yield return rack.MagicReset(fullRack, DeckY);
        if (fullRack) pinsStanding = 10;

        board.Refresh(Score, practice ? StartMessage() : FrameText(frame, roll));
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
