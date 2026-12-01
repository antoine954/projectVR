using UnityEngine;
using UnityEngine.UI;

// The controls screen on the right of the player's booth: what each VR button does, and the
// throw speed multiplier, which can be changed from here with the right thumbstick.
// PlayerBooth creates it on its "Screen_Controls" screen.
public class ControlsPanel : MonoBehaviour
{
    const float Width = 1000f;
    static readonly Color BgColor = new Color(0.07f, 0.09f, 0.15f, 1f);
    static readonly Color TitleColor = new Color(0.85f, 0.75f, 1f);
    static readonly Color KeyColor = new Color(1f, 0.92f, 0.55f);
    static readonly Color SpeedColor = new Color(0.55f, 1f, 0.75f);
    static readonly Color BoostColor = new Color(1f, 0.55f, 0.15f);

    static readonly string[][] Rows =
    {
        new[] { "Grip / Trigger", "grab the ball" },
        new[] { "Swing + release", "throw" },
        new[] { "A", "next level" },
        new[] { "X", "previous level" },
        new[] { "Y", "restart level" },
        new[] { "B", "ball weight" },
        new[] { "Right stick up/down", "throw speed" },
        new[] { "Right stick click", "BOOST on / off" },
    };

    Font font;
    Text speedText;
    TestBall ball;

    // screen = the booth screen to put it on; its width and height are in metres.
    public static ControlsPanel Create(Transform screen, float screenWidth, float screenHeight)
    {
        var go = new GameObject("Controls", typeof(RectTransform));
        go.transform.SetParent(screen, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.012f);
        float scale = screenWidth / Width;
        go.transform.localScale = Vector3.one * scale;

        float height = screenHeight / scale;
        ((RectTransform)go.transform).sizeDelta = new Vector2(Width, height);
        go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

        var panel = go.AddComponent<ControlsPanel>();
        panel.Build((RectTransform)go.transform, height);
        return panel;
    }

    void Build(RectTransform root, float height)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var bg = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
        bg.SetParent(root, false);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = bg.offsetMax = Vector2.zero;
        bg.gameObject.AddComponent<Image>().color = BgColor;

        float top = height / 2f;
        Label(root, "CONTROLS", 0f, top - 45f, 900f, 70f, 56, TextAnchor.MiddleCenter, TitleColor);

        float y = top - 105f;
        foreach (var row in Rows)
        {
            Label(root, row[0], -470f + 200f, y, 400f, 44f, 31, TextAnchor.MiddleLeft, KeyColor);
            Label(root, row[1], -50f + 255f, y, 510f, 44f, 31, TextAnchor.MiddleLeft, Color.white);
            y -= 44f;
        }

        speedText = Label(root, "", 0f, y - 14f, 940f, 56f, 44, TextAnchor.MiddleCenter, SpeedColor);
        Label(root, "stick up = faster, down = slower", 0f, y - 58f, 940f, 36f, 26, TextAnchor.MiddleCenter,
              new Color(0.7f, 0.72f, 0.8f));
    }

    // x, y = the centre of the box, in canvas units from the middle of the screen.
    Text Label(RectTransform parent, string text, float x, float y, float w, float h, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, y);

        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = text;
        return t;
    }

    void Update()
    {
        if (speedText == null) return;
        if (ball == null) ball = FindAnyObjectByType<TestBall>();
        if (ball == null) return;
        bool boost = ball.BoostActive;
        speedText.text = (boost ? "BOOST  x" : "Ball speed  x") + ball.EffectiveSpeedMultiplier.ToString("0.00");
        speedText.color = boost ? BoostColor : SpeedColor;
    }
}
