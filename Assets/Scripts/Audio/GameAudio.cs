using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

// All the game's sound: grab, ball rolling, ball into pins, pins clacking and falling,
// and the background music.
//
// Like VRBallThrow it sets itself up; nothing to add to the scenes. Every sound is
// generated in code (SfxSynth, MusicSynth), so there are no audio files to import.
// To use your own sound instead, put a file in Assets/Resources/Audio/ with one of these
// names (any format Unity imports): Grab, Roll, PinHit, PinFall, BallHit, Music.
//
// M on the keyboard turns the music on / off.
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("GameAudio (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<GameAudio>();
    }

    [Header("Volume")]
    [Range(0f, 1f)] public float musicVolume = 0.3f;
    [Range(0f, 1f)] public float effectsVolume = 0.9f;
    [Range(0f, 1f)] public float rollVolume = 0.55f;
    public bool playMusic = true;
    [Tooltip("Seconds for the music to fade in or out.")]
    public float musicFade = 4f;

    [Header("Sound in the room")]
    [Tooltip("Up to this distance (m) a sound plays at full volume; further away it fades.")]
    public float fullVolumeDistance = 5f;
    public float maxDistance = 60f;

    AudioClip grab, roll, music;
    AudioClip[] pinHits, pinFalls, ballHits;
    AudioSource[] pool;
    int nextSource;
    AudioSource musicSource;
    Task<float[]> musicTask;
    const int MusicRate = 32000;
    float lastBallHit = -10f;
    TestBall ball;

    public AudioClip RollClip => roll;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        grab = Load("Grab") ?? Make("Grab", SfxSynth.Grab());
        roll = Load("Roll") ?? Make("Roll", SfxSynth.Roll());
        var pinHit = Load("PinHit"); var pinFall = Load("PinFall"); var ballHit = Load("BallHit");
        pinHits = pinHit != null ? new[] { pinHit } : new[] { Make("PinHit 1", SfxSynth.PinHit(0)), Make("PinHit 2", SfxSynth.PinHit(1)), Make("PinHit 3", SfxSynth.PinHit(2)), Make("PinHit 4", SfxSynth.PinHit(3)) };
        pinFalls = pinFall != null ? new[] { pinFall } : new[] { Make("PinFall 1", SfxSynth.PinFall(0)), Make("PinFall 2", SfxSynth.PinFall(1)), Make("PinFall 3", SfxSynth.PinFall(2)) };
        ballHits = ballHit != null ? new[] { ballHit } : new[] { Make("BallHit 1", SfxSynth.BallHit(0)), Make("BallHit 2", SfxSynth.BallHit(1)) };

        pool = new AudioSource[16];
        for (int i = 0; i < pool.Length; i++)
        {
            var go = new GameObject("Sfx " + i);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            Make3D(s);
            pool[i] = s;
        }

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0f;
        musicSource.priority = 0;

        var custom = Load("Music");
        if (custom != null) StartMusic(custom);
        else musicTask = Task.Run(() => MusicSynth.Render(MusicRate));   // ~1 s on a laptop, a few on the Quest

        GameEvents.OnBallGrabbed += PlayGrab;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        GameEvents.OnBallGrabbed -= PlayGrab;
        Instance = null;
    }

    public void Make3D(AudioSource s)
    {
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = fullVolumeDistance;
        s.maxDistance = maxDistance;
        s.dopplerLevel = 0f;
    }

    static AudioClip Load(string name)
    {
        var c = Resources.Load<AudioClip>("Audio/" + name);
        return c != null ? c : null;   // a real null, so ?? works
    }

    static AudioClip Make(string name, float[] samples)
    {
        var c = AudioClip.Create(name, samples.Length, 1, SfxSynth.Rate, false);
        c.SetData(samples, 0);
        return c;
    }

    void StartMusic(AudioClip clip)
    {
        music = clip;
        musicSource.clip = clip;
        musicSource.volume = 0f;
        musicSource.Play();
    }

    void Update()
    {
        if (musicTask != null && musicTask.IsCompleted)
        {
            if (musicTask.Status == TaskStatus.RanToCompletion)
            {
                float[] d = musicTask.Result;
                var clip = AudioClip.Create("Music (generated)", d.Length / 2, 2, MusicRate, false);
                clip.SetData(d, 0);
                StartMusic(clip);
            }
            else Debug.LogWarning("GameAudio: generating the music failed: " + musicTask.Exception);
            musicTask = null;
        }

        var kb = Keyboard.current;
        if (kb != null && kb.mKey.wasPressedThisFrame) playMusic = !playMusic;

        float target = playMusic && music != null ? musicVolume : 0f;
        float rate = musicFade > 0f ? Mathf.Max(musicVolume, 0.01f) / musicFade : 100f;
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, rate * Time.unscaledDeltaTime);

        // Give the ball its rolling / impact sounds (the ball can be swapped when a scene loads).
        if (ball == null)
        {
            ball = FindAnyObjectByType<TestBall>();
            if (ball != null && ball.GetComponent<BallAudio>() == null) ball.gameObject.AddComponent<BallAudio>();
        }
    }

    // ------------------------------------------------------------------ playing

    void Play(AudioClip clip, Vector3 position, float volume, float pitch, float spatial = 1f)
    {
        if (clip == null || volume <= 0.001f) return;
        AudioSource s = null;
        for (int i = 0; i < pool.Length; i++)
        {
            var c = pool[(nextSource + i) % pool.Length];
            if (!c.isPlaying) { s = c; nextSource = (nextSource + i + 1) % pool.Length; break; }
        }
        if (s == null) { s = pool[nextSource]; nextSource = (nextSource + 1) % pool.Length; }   // all busy: reuse the oldest
        s.transform.position = position;
        s.clip = clip;
        s.volume = Mathf.Clamp01(volume * effectsVolume);
        s.pitch = pitch * Random.Range(0.95f, 1.05f);
        s.spatialBlend = spatial;
        s.Play();
    }

    static AudioClip Pick(AudioClip[] clips) => clips[Random.Range(0, clips.Length)];

    // The ball is in your hand, so this one plays mostly "in your head".
    void PlayGrab(Vector3 position) => Play(grab, position, 0.8f, 1f, 0.3f);

    // Called by BallAudio. The first hit of a strike is the big crash, the rest are clacks.
    public void BallHitPin(Vector3 position, float speed)
    {
        float loud = Mathf.Clamp01(speed / 6f);
        if (Time.time - lastBallHit > 0.5f)
        {
            lastBallHit = Time.time;
            Play(Pick(ballHits), position, 0.5f + 0.5f * loud, 1f);
        }
        else Play(Pick(pinHits), position, 0.3f + 0.5f * loud, 1f);
    }

    // A heavy ball landing on the lane or a track (after a jump).
    public void BallLanded(Vector3 position, float speed) =>
        Play(grab, position, Mathf.Clamp01(speed / 5f) * 0.8f, 0.6f);

    // Called by Pin.
    public void PinHitPin(Vector3 position, float speed) =>
        Play(Pick(pinHits), position, Mathf.Clamp01(speed / 4f), 1f);

    public void PinHitGround(Vector3 position, float speed) =>
        Play(Pick(pinFalls), position, Mathf.Clamp01(speed / 3f) * 0.8f, 1f);
}
