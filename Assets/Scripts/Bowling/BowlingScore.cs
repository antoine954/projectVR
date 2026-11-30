using System.Collections.Generic;
using UnityEngine;

// Pure ten-pin bowling scoring: 10 frames, strikes, spares, bonus rolls in the 10th frame.
public class BowlingScore
{
    public const int Frames = 10;

    readonly List<int> rolls = new List<int>();

    public IReadOnlyList<int> Rolls => rolls;

    public void Reset() => rolls.Clear();

    public void AddRoll(int pins)
    {
        if (!IsGameOver) rolls.Add(Mathf.Clamp(pins, 0, 10));
    }

    public bool IsGameOver
    {
        get { GetPosition(out _, out _, out bool over); return over; }
    }

    // Where the NEXT roll goes: frame index (0-9) and roll index inside that frame.
    public void GetPosition(out int frame, out int rollInFrame, out bool gameOver)
    {
        int i = 0;
        frame = 0;
        while (frame < Frames - 1)
        {
            if (i >= rolls.Count) { rollInFrame = 0; gameOver = false; return; }
            if (rolls[i] == 10) { i++; frame++; continue; }
            if (i + 1 >= rolls.Count) { rollInFrame = 1; gameOver = false; return; }
            i += 2;
            frame++;
        }

        int n = rolls.Count - i;
        gameOver = n >= RollsAllowedInTenth(i);
        rollInFrame = n;
    }

    int RollsAllowedInTenth(int start)
    {
        int n = rolls.Count - start;
        if (n >= 1 && rolls[start] == 10) return 3;
        if (n >= 2 && rolls[start] + rolls[start + 1] == 10) return 3;
        return 2;
    }

    List<int> FrameStarts()
    {
        var starts = new List<int>();
        int i = 0;
        for (int f = 0; f < Frames && i < rolls.Count; f++)
        {
            starts.Add(i);
            if (f < Frames - 1) i += rolls[i] == 10 ? 1 : 2;
        }
        return starts;
    }

    // Marks to show in the small boxes of a frame ("X", "/", "-", digits).
    // Frames 1-9 have 2 boxes, the 10th has 3.
    public string[] Marks(int frame)
    {
        var marks = new string[frame == Frames - 1 ? 3 : 2];
        for (int k = 0; k < marks.Length; k++) marks[k] = "";

        var starts = FrameStarts();
        if (frame >= starts.Count) return marks;
        int s = starts[frame];
        int Count(int k) => s + k < rolls.Count ? 1 : 0;
        int R(int k) => rolls[s + k];

        if (frame < Frames - 1)
        {
            if (R(0) == 10) { marks[1] = "X"; return marks; }
            marks[0] = M(R(0));
            if (Count(1) == 1) marks[1] = R(0) + R(1) == 10 ? "/" : M(R(1));
            return marks;
        }

        // 10th frame
        marks[0] = R(0) == 10 ? "X" : M(R(0));
        if (Count(1) == 1)
        {
            if (R(0) == 10) marks[1] = R(1) == 10 ? "X" : M(R(1));
            else marks[1] = R(0) + R(1) == 10 ? "/" : M(R(1));
        }
        if (Count(2) == 1)
        {
            if (R(0) == 10 && R(1) != 10) marks[2] = R(1) + R(2) == 10 ? "/" : M(R(2));
            else marks[2] = R(2) == 10 ? "X" : M(R(2));
        }
        return marks;
    }

    static string M(int pins) => pins == 0 ? "-" : pins.ToString();

    // Running total at the end of each frame; null while a bonus is still pending.
    public int?[] CumulativeScores()
    {
        var cum = new int?[Frames];
        var starts = FrameStarts();
        int total = 0;
        for (int f = 0; f < starts.Count; f++)
        {
            int i = starts[f];
            if (f < Frames - 1)
            {
                if (rolls[i] == 10)
                {
                    if (i + 2 >= rolls.Count) break;
                    total += 10 + rolls[i + 1] + rolls[i + 2];
                }
                else
                {
                    if (i + 1 >= rolls.Count) break;
                    int sum = rolls[i] + rolls[i + 1];
                    if (sum == 10)
                    {
                        if (i + 2 >= rolls.Count) break;
                        total += 10 + rolls[i + 2];
                    }
                    else total += sum;
                }
            }
            else
            {
                if (!IsGameOver) break;
                for (int k = i; k < rolls.Count; k++) total += rolls[k];
            }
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
