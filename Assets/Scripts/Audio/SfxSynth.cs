using System;

// Generates the sound effects (mono, 44.1 kHz). Pure math, no Unity calls:
// GameAudio turns the samples into AudioClips.
//   Grab       soft thump of the ball landing in your hand, with a tiny glint
//   Roll       seamless rumble loop; GameAudio sets its volume and pitch from the ball speed
//   PinHit     hollow wooden clack (pin against pin)
//   PinFall    duller knock (pin landing on the lane / deck)
//   BallHit    the big crash when the ball goes into the pins
public static class SfxSynth
{
    public const int Rate = 44100;
    const double TwoPi = Math.PI * 2.0;

    public static float[] Grab()
    {
        var rng = new Random(11);
        var d = new float[(int)(0.22 * Rate)];
        double ph = 0, lp = 0;
        for (int i = 0; i < d.Length; i++)
        {
            double t = i / (double)Rate;
            ph += TwoPi * (60 + 70 * Math.Exp(-t * 25)) / Rate;
            double body = Math.Sin(ph) * Math.Exp(-t * 26);
            lp += (rng.NextDouble() * 2 - 1 - lp) * 0.2;
            double slap = lp * Math.Exp(-t * 90) * 0.9;
            double glint = (Math.Sin(TwoPi * 1568 * t) * 0.06 + Math.Sin(TwoPi * 2349 * t) * 0.04) * Math.Exp(-t * 28);
            d[i] = (float)(body + slap + glint);
        }
        return Normalize(d, 0.9f);
    }

    public static float[] Roll()
    {
        var rng = new Random(12);
        int n = (int)(2.5 * Rate), x = (int)(0.4 * Rate);
        var noise = new float[n + x];
        var rumble = new float[n + x];
        double brown = 0, l1 = 0, l2 = 0;
        for (int i = 0; i < noise.Length; i++)
        {
            double t = i / (double)Rate;
            double w = rng.NextDouble() * 2 - 1;
            brown = (brown + 0.02 * w) * 0.997;
            l1 += (brown - l1) * 0.06; l2 += (l1 - l2) * 0.06;
            noise[i] = (float)(l2 + w * 0.0015);   // mostly rumble, a little grit
            double wobble = 0.75 + 0.25 * Math.Sin(TwoPi * 2.3 * t) * Math.Sin(TwoPi * 0.7 * t);
            rumble[i] = (float)((Math.Sin(TwoPi * 55 * t) * 0.5 + Math.Sin(TwoPi * 83 * t) * 0.3 + Math.Sin(TwoPi * 131 * t) * 0.15) * wobble);
        }
        Normalize(noise, 1f); Normalize(rumble, 1f);
        var mix = new float[noise.Length];
        for (int i = 0; i < mix.Length; i++) mix[i] = noise[i] * 0.7f + rumble[i] * 0.3f;

        // Seamless loop: the extra bit after the end is cross-faded into the start.
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (i < x)
            {
                float a = i / (float)x;
                d[i] = mix[i] * a + mix[n + i] * (1 - a);
            }
            else d[i] = mix[i];
        }
        return Normalize(d, 0.9f);
    }

    public static float[] PinHit(int variant)
    {
        var rng = new Random(100 + variant);
        var d = new float[(int)(0.4 * Rate)];
        AddClack(d, 0, 420 + 220 * rng.NextDouble(), 1.0, 1.0, 1f, rng);
        return Normalize(d, 0.9f);
    }

    public static float[] PinFall(int variant)
    {
        var rng = new Random(200 + variant);
        var d = new float[(int)(0.35 * Rate)];
        AddClack(d, 0, 170 + 70 * rng.NextDouble(), 1.5, 0.4, 1f, rng);
        AddThump(d, 0, 95, 0.6f);
        return Normalize(d, 0.9f);
    }

    public static float[] BallHit(int variant)
    {
        var rng = new Random(300 + variant);
        var d = new float[(int)(1.0 * Rate)];
        AddThump(d, 0, 85, 1f);
        // a burst of pins clacking into each other just after the impact
        int clacks = 6 + rng.Next(3);
        for (int k = 0; k < clacks; k++)
        {
            int at = (int)((k == 0 ? 0 : 0.01 + 0.16 * rng.NextDouble() * rng.NextDouble()) * Rate);
            AddClack(d, at, 380 + 300 * rng.NextDouble(), 1.0, 1.0, (float)(k == 0 ? 1.0 : 0.4 + 0.5 * rng.NextDouble()), rng);
        }
        // the woody "crash" wash
        double lp = 0, hp = 0;
        for (int i = 0; i < d.Length; i++)
        {
            double t = i / (double)Rate;
            double w = rng.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.3; hp += (lp - hp) * 0.05;
            d[i] += (float)((lp - hp) * Math.Exp(-t * 9) * 0.5);
        }
        return Normalize(d, 0.9f);
    }

    // Hollow wooden knock: a few inharmonic modes that ring out quickly, plus a click.
    static void AddClack(float[] d, int start, double f0, double decayScale, double bright, float vel, Random rng)
    {
        double[] ratio = { 1.0, 1.59, 2.42, 3.31, 4.68 };
        double[] amp = { 1.0, 0.7, 0.5 * bright, 0.35 * bright, 0.25 * bright };
        double[] decay = { 22, 30, 40, 55, 75 };
        var phase = new double[ratio.Length];
        for (int m = 0; m < phase.Length; m++) phase[m] = rng.NextDouble() * TwoPi;
        int len = (int)(0.35 * Rate);
        for (int j = 0; j < len && start + j < d.Length; j++)
        {
            double t = j / (double)Rate, s = 0;
            for (int m = 0; m < ratio.Length; m++)
                s += Math.Sin(TwoPi * f0 * ratio[m] * t + phase[m]) * amp[m] * Math.Exp(-t * decay[m] * decayScale);
            s += (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 400) * 0.6 * bright;
            d[start + j] += (float)(s * 0.35 * vel);
        }
    }

    static void AddThump(float[] d, int start, double f, float vel)
    {
        double ph = 0;
        int len = (int)(0.3 * Rate);
        for (int j = 0; j < len && start + j < d.Length; j++)
        {
            double t = j / (double)Rate;
            ph += TwoPi * (f * 0.65 + f * 0.6 * Math.Exp(-t * 30)) / Rate;
            d[start + j] += (float)(Math.Sin(ph) * Math.Exp(-t * 16) * vel);
        }
    }

    static float[] Normalize(float[] d, float target)
    {
        float peak = 1e-6f;
        foreach (float v in d) peak = Math.Max(peak, Math.Abs(v));
        float g = target / peak;
        for (int i = 0; i < d.Length; i++) d[i] *= g;
        return d;
    }
}
