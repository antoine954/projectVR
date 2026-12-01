using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// World-space bowling score sheet (visible in the VR headset, unlike OnGUI).
// On a strike or a spare it plays a video over the whole board, then shows the sheet again:
// Resources/Videos/Strike.mp4 ("Bowling Strike Animation 2") and Spare.mp4 ("Bowling Spare Animation 3"),
// both by Andy Hosking.
public class ScoreBoard : MonoBehaviour
{
    const float FrameW = 100f, TenthW = 150f, TotalW = 150f;
    const float HeaderH = 44f, MarksH = 56f, CumH = 70f, StatusH = 80f, Pad = 10f;

    static readonly Color BgColor = new Color(0.07f, 0.09f, 0.15f, 0.95f);
    static readonly Color CellColor = new Color(0.96f, 0.96f, 0.94f, 1f);
    static readonly Color CurrentColor = new Color(1f, 0.92f, 0.55f, 1f);
    static readonly Color InkColor = new Color(0.1f, 0.1f, 0.12f, 1f);
    static readonly Color RedInk = new Color(0.8f, 0.05f, 0.05f, 1f);

    Font font;
    Image[] frameBgs = new Image[BowlingScore.Frames];
    Text[][] markTexts = new Text[BowlingScore.Frames][];
    Text[] cumTexts = new Text[BowlingScore.Frames];
    Text totalText, statusText;

    // The strike and spare videos
    const float VideoVolume = 0.8f;
    class BoardVideo
    {
        public GameObject panel;
        public VideoPlayer player;
        public RenderTexture texture;
    }
    BoardVideo strikeVideo, spareVideo;
    public bool IsVideoPlaying => IsShowing(strikeVideo) || IsShowing(spareVideo);
    static bool IsShowing(BoardVideo v) => v != null && v.panel.activeSelf;

    // rotation: forward = direction the player looks at the board.
    public static ScoreBoard Create(Vector3 position, Quaternion rotation, float scale)
    {
        var go = new GameObject("ScoreBoard", typeof(RectTransform));
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = Vector3.one * scale;

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 4f;

        var board = go.AddComponent<ScoreBoard>();
        board.Build();
        return board;
    }

    void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        float width = Pad * 2 + FrameW * (BowlingScore.Frames - 1) + TenthW + TotalW;
        float height = Pad * 2 + HeaderH + MarksH + CumH + StatusH;
        var root = (RectTransform)transform;
        root.sizeDelta = new Vector2(width, height);
        Img(root, 0, 0, width, height, BgColor);

        float x = Pad, y = Pad;
        for (int f = 0; f < BowlingScore.Frames; f++)
        {
            bool tenth = f == BowlingScore.Frames - 1;
            float w = tenth ? TenthW : FrameW;
            int boxes = tenth ? 3 : 2;

            Txt(root, x, y, w, HeaderH, (f + 1).ToString(), 28, Color.white);
            frameBgs[f] = Img(root, x + 2, y + HeaderH, w - 4, MarksH + CumH, CellColor);

            markTexts[f] = new Text[boxes];
            float bw = w / boxes;
            for (int b = 0; b < boxes; b++)
            {
                if (tenth || b == 1) Img(root, x + b * bw + 2, y + HeaderH, 2, MarksH, InkColor);
                Img(root, x + b * bw + 2, y + HeaderH + MarksH - 2, bw - 2, 2, InkColor);
                markTexts[f][b] = Txt(root, x + b * bw, y + HeaderH, bw, MarksH, "", 34, InkColor);
            }
            cumTexts[f] = Txt(root, x, y + HeaderH + MarksH, w, CumH, "", 40, InkColor);
            x += w;
        }

        Txt(root, x, y, TotalW, HeaderH, "TOTAL", 28, Color.white);
        Img(root, x + 2, y + HeaderH, TotalW - 4, MarksH + CumH, CellColor);
        totalText = Txt(root, x, y + HeaderH, TotalW, MarksH + CumH, "0", 56, InkColor);

        statusText = Txt(root, Pad, y + HeaderH + MarksH + CumH, width - Pad * 2, StatusH, "", 44, Color.white);

        // Last, so they are drawn on top of everything
        strikeVideo = BuildVideo(root, width, height, "Videos/Strike");
        spareVideo = BuildVideo(root, width, height, "Videos/Spare");
    }

    // A panel over the whole board with the video in the middle (fitted to the board's height, keeping the
    // video's proportions), switched off until it is needed. The picture is prepared ahead so it starts at once.
    // Returns null if the project has no such video.
    BoardVideo BuildVideo(RectTransform root, float width, float height, string resource)
    {
        var clip = Resources.Load<VideoClip>(resource);
        if (clip == null) return null;

        var video = new BoardVideo();
        var panel = Rect(root, 0f, 0f, width, height, resource);
        panel.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 1f);
        video.panel = panel.gameObject;

        float videoWidth = height * clip.width / clip.height;
        var picture = Rect(panel, (width - videoWidth) / 2f, 0f, videoWidth, height, "Picture").gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        video.texture = new RenderTexture((int)clip.width, (int)clip.height, 0) { name = resource + "_Picture" };
        picture.texture = video.texture;

        // The sound comes from the board, so it is heard from where the board is
        var sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 1f;
        sound.minDistance = 1f;
        sound.maxDistance = 20f;
        sound.volume = VideoVolume;

        video.player = gameObject.AddComponent<VideoPlayer>();
        video.player.playOnAwake = false;
        video.player.isLooping = false;
        video.player.clip = clip;
        video.player.renderMode = VideoRenderMode.RenderTexture;
        video.player.targetTexture = video.texture;
        video.player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        video.player.SetTargetAudioSource(0, sound);
        video.player.started += _ => video.panel.SetActive(true);   // show the panel once the first picture is there
        video.player.loopPointReached += _ => Stop(video);
        video.player.errorReceived += (_, message) => Debug.LogWarning("ScoreBoard video " + resource + ": " + message);
        video.player.Prepare();
        video.panel.SetActive(false);
        return video;
    }

    // A strike: its video covers the board until it ends (or until StopVideo).
    public void PlayStrikeVideo() => Play(strikeVideo, spareVideo);

    // A spare: same with the spare video.
    public void PlaySpareVideo() => Play(spareVideo, strikeVideo);

    void Play(BoardVideo video, BoardVideo other)
    {
        if (video == null) return;
        Stop(other);
        if (video.player.isPlaying) video.player.Stop();
        video.player.Play();
    }

    // Stops whichever video is playing and shows the sheet again.
    public void StopVideo()
    {
        Stop(strikeVideo);
        Stop(spareVideo);
    }

    static void Stop(BoardVideo video)
    {
        if (video == null) return;
        video.player.Stop();
        video.panel.SetActive(false);
        video.player.Prepare();   // ready for the next time
    }

    void OnDestroy()
    {
        if (strikeVideo != null && strikeVideo.texture != null) strikeVideo.texture.Release();
        if (spareVideo != null && spareVideo.texture != null) spareVideo.texture.Release();
    }

    public void Refresh(BowlingScore score, string status)
    {
        score.GetPosition(out int current, out _, out bool over);
        var cum = score.CumulativeScores();
        for (int f = 0; f < BowlingScore.Frames; f++)
        {
            var marks = score.Marks(f);
            for (int b = 0; b < marks.Length; b++)
            {
                markTexts[f][b].text = marks[b];
                markTexts[f][b].color = marks[b] == "X" || marks[b] == "/" ? RedInk : InkColor;
            }
            cumTexts[f].text = cum[f].HasValue ? cum[f].Value.ToString() : "";
            frameBgs[f].color = !over && f == current ? CurrentColor : CellColor;
        }
        totalText.text = score.Total.ToString();
        statusText.text = status;
    }

    static RectTransform Rect(Transform parent, float x, float y, float w, float h, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static Image Img(Transform parent, float x, float y, float w, float h, Color c)
    {
        var img = Rect(parent, x, y, w, h, "Box").gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Text Txt(Transform parent, float x, float y, float w, float h, string s, int size, Color c)
    {
        var t = Rect(parent, x, y, w, h, "Text").gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.color = c;
        t.text = s;
        t.raycastTarget = false;
        return t;
    }
}
