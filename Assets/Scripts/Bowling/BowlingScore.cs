using System.Collections.Generic;
using UnityEngine;

// Pure ten-pin bowling scoring on a short card: 5 frames, strikes, spares, bonus rolls in the last frame.
// The Arena gives every level its own card.
public class BowlingScore
{
    public const int Frames = 5;

    readonly List<int>[] frames = new List<int>[Frames];

    public BowlingScore()
    {
        for (int f = 0; f < Frames; f++) frames[f] = new List<int>();
    }

    public void Reset()
    {
        foreach (var f in frames) f.Clear();
    }

    public int RollsIn(int frame) => frames[frame].Count;

    // A roll in the first unfinished frame (a normal game played on one track).
    public void AddRoll(int pins)
    {
        int f = FirstUnfinished();
        if (f >= 0) AddRoll(f, pins);
    }

    public void AddRoll(int frame, int pins)
    {
        if (!IsFrameComplete(frame)) frames[frame].Add(Mathf.Clamp(pins, 0, 10));
    }

    // Every frame but the last: a strike, or two rolls. The last: two rolls, or three after a strike or a spare.
    public bool IsFrameComplete(int frame)
    {
        var r = frames[frame];
        if (frame < Frames - 1) return r.Count >= 2 || (r.Count == 1 && r[0] == 10);
        if (r.Count < 2) return false;
        return r.Count >= (r[0] == 10 || r[0] + r[1] == 10 ? 3 : 2);
    }

    int FirstUnfinished()
    {
        for (int f = 0; f < Frames; f++)
            if (!IsFrameComplete(f)) return f;
        return -1;
    }

    public bool IsGameOver => FirstUnfinished() < 0;

    // Where the NEXT roll goes: frame index (0 to Frames-1) and roll index inside that frame.
    public void GetPosition(out int frame, out int rollInFrame, out bool gameOver)
    {
        int f = FirstUnfinished();
        gameOver = f < 0;
        frame = gameOver ? Frames - 1 : f;
        rollInFrame = frames[frame].Count;
    }

    // Marks to show in the small boxes of a frame ("X", "/", "-", digits).
    // Every frame has 2 boxes, the last one has 3.
    public string[] Marks(int frame)
    {
        var marks = new string[frame == Frames - 1 ? 3 : 2];
        for (int k = 0; k < marks.Length; k++) marks[k] = "";

        var r = frames[frame];
        if (r.Count == 0) return marks;
        bool Has(int k) => k < r.Count;

        if (frame < Frames - 1)
        {
            if (r[0] == 10) { marks[1] = "X"; return marks; }
            marks[0] = M(r[0]);
            if (Has(1)) marks[1] = r[0] + r[1] == 10 ? "/" : M(r[1]);
            return marks;
        }

        // Last frame
        marks[0] = r[0] == 10 ? "X" : M(r[0]);
        if (Has(1))
        {
            if (r[0] == 10) marks[1] = r[1] == 10 ? "X" : M(r[1]);
            else marks[1] = r[0] + r[1] == 10 ? "/" : M(r[1]);
        }
        if (Has(2))
        {
            if (r[0] == 10 && r[1] != 10) marks[2] = r[1] + r[2] == 10 ? "/" : M(r[2]);
            else marks[2] = r[2] == 10 ? "X" : M(r[2]);
        }
        return marks;
    }

    static string M(int pins) => pins == 0 ? "-" : pins.ToString();

    // The next 'count' rolls after a frame, taken from the frames that follow it in order.
    // It stops at a frame that is not finished, so a gap in the card never lends rolls.
    List<int> Following(int frame, int count)
    {
        var next = new List<int>();
        for (int g = frame + 1; g < Frames && next.Count < count; g++)
        {
            foreach (int pins in frames[g])
                if (next.Count < count) next.Add(pins);
            if (!IsFrameComplete(g)) break;
        }
        return next;
    }

    // Running total at the end of each frame; null while the frame, or a bonus it needs, is missing.
    public int?[] CumulativeScores()
    {
        var cum = new int?[Frames];
        int total = 0;
        for (int f = 0; f < Frames; f++)
        {
            if (!IsFrameComplete(f)) break;
            var r = frames[f];
            if (f == Frames - 1)
            {
                foreach (int pins in r) total += pins;
            }
            else if (r[0] == 10)
            {
                var bonus = Following(f, 2);
                if (bonus.Count < 2) break;
                total += 10 + bonus[0] + bonus[1];
            }
            else if (r[0] + r[1] == 10)
            {
                var bonus = Following(f, 1);
                if (bonus.Count < 1) break;
                total += 10 + bonus[0];
            }
            else total += r[0] + r[1];
            cum[f] = total;
        }
        return cum;
    }

    public int Total
    {
        get
        {
            int total = 0;
            foreach (var c in CumulativeScores()) if (c.HasValue) total = c.Value;
            return total;
        }
    }
}
