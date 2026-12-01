using System;

// Generates the background music: an original, seamless 32-bar loop of atmospheric /
// liquid drum & bass (168 BPM). Dreamy jazz chords on a soft pad, a warm bass line,
// a two-step breakbeat, wind, and reverb.
//
//   bars  0-7    intro: pads and wind (hats and bass come in at bar 4)
//   bars  8-23   full beat
//   bars 24-27   breakdown: no kick, no bass
//   bars 28-31   full beat, snare fill at the end, then it loops
//
// Pure math, no Unity calls, so GameAudio runs it on a background thread.
// Returns interleaved stereo samples (L, R, L, R ...) of exactly one loop.
public static class MusicSynth
{
    public const float Bpm = 168f;
    const int Bars = 32;
    const double TailSeconds = 4.0;   // echo/reverb tail, wrapped back onto the start so the loop is seamless

    // Two bars per chord, MIDI notes:  Am9 - Fmaj7(#11) - Dm9 - Em7(11)
    static readonly int[][] Chords =
    {
        new[] { 57, 60, 64, 67, 71 },
        new[] { 53, 57, 60, 64, 71 },
        new[] { 50, 57, 60, 64, 65 },
        new[] { 52, 59, 62, 67, 69 },
    };
    static readonly int[] Roots = { 45, 41, 38, 40 };   // A2 F2 D2 E2

    const double TwoPi = Math.PI * 2.0;

    public static float[] Render(int sr)
    {
        var rng = new Random(20261201);
        double beat = 60.0 / Bpm, bar = beat * 4.0, step = beat / 4.0;
        int loopLen = (int)Math.Round(Bars * bar * sr);
        int total = loopLen + (int)(TailSeconds * sr);

        var padL = new float[total]; var padR = new float[total];
        var drums = new float[total]; var snareSend = new float[total];
        var bass = new float[total];

        RenderPads(padL, padR, sr, bar);

        // ---- drums and bass, step by step (16 steps per bar)
        for (int b = 0; b < Bars; b++)
        {
            bool breakdown = b >= 24 && b < 28;
            bool beatOn = b >= 8 && !breakdown;
            bool hatsOn = b >= 4;
            int chord = (b / 2) % 4;
            double barStart = b * bar;

            for (int s = 0; s < 16; s++)
            {
                double swing = (s % 2 == 1) ? step * 0.12 : 0.0;
                int i = (int)((barStart + s * step + swing) * sr);

                if (beatOn)
                {
                    if (s == 0 || s == 10) Kick(drums, i, sr, 1f);
                    if (s == 4 || s == 12) Snare(drums, snareSend, i, sr, 0.9f, rng);
                    if ((s == 7 || s == 15) && rng.NextDouble() < 0.5) Snare(drums, snareSend, i, sr, 0.2f, rng);
                    if (s == 9 && rng.NextDouble() < 0.3) Snare(drums, snareSend, i, sr, 0.16f, rng);
                    if (b == 31 && s >= 12) Snare(drums, snareSend, i, sr, 0.3f + 0.12f * (s - 12), rng);
                    if (s == 14 && b % 2 == 1) Hat(drums, i, sr, 0.18f, true, rng);
                }
                if (hatsOn)
                {
                    float v = s % 2 == 0
                        ? (s % 4 == 2 ? 0.32f : 0.16f) * (0.8f + 0.4f * (float)rng.NextDouble())
                        : 0.06f * (0.6f + 0.8f * (float)rng.NextDouble());
                    Hat(drums, i, sr, v, false, rng);
                }
            }

            if (b >= 4 && !breakdown)
            {
                int root = Roots[chord];
                int stepLen = (int)(step * sr);
                Bass(bass, (int)(barStart * sr), stepLen * 6, sr, root, 0.9f);
                Bass(bass, (int)((barStart + 10 * step) * sr), stepLen * 3, sr, root, 0.8f);
                Bass(bass, (int)((barStart + 14 * step) * sr), stepLen * 2, sr, b % 4 == 3 ? root + 7 : root + 12, 0.6f);
            }
        }

        // ---- effects and mix
        var reverb = new Reverb(sr);
        var wind = new Wind(sr, rng);

        var outL = new float[total]; var outR = new float[total];
        for (int n = 0; n < total; n++)
        {
            wind.Next(n / (double)sr, out float wL, out float wR);

            float send = (padL[n] + padR[n]) * 0.4f + snareSend[n] * 0.25f + (wL + wR) * 0.3f;
            reverb.Process(send, out float rvL, out float rvR);

            outL[n] = padL[n] * 1.6f + drums[n] * 0.5f + bass[n] * 0.42f + wL * 0.9f + rvL * 0.4f;
            outR[n] = padR[n] * 1.6f + drums[n] * 0.5f + bass[n] * 0.42f + wR * 0.9f + rvR * 0.4f;
        }

        // wrap the tail onto the start, then soft-clip and normalise
        for (int n = loopLen; n < total; n++)
        {
            outL[n - loopLen] += outL[n];
            outR[n - loopLen] += outR[n];
        }
        float peak = 1e-6f;
        for (int n = 0; n < loopLen; n++)
        {
            outL[n] = (float)Math.Tanh(outL[n] * 1.2);
            outR[n] = (float)Math.Tanh(outR[n] * 1.2);
            peak = Math.Max(peak, Math.Max(Math.Abs(outL[n]), Math.Abs(outR[n])));
        }
        float gain = 0.9f / peak;
        var interleaved = new float[loopLen * 2];
        for (int n = 0; n < loopLen; n++)
        {
            interleaved[2 * n] = outL[n] * gain;
            interleaved[2 * n + 1] = outR[n] * gain;
        }
        return interleaved;
    }

    static double Mtof(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

    // ------------------------------------------------------------------ pads

    static void RenderPads(float[] L, float[] R, int sr, double bar)
    {
        const int N = 4096;
        var saw = new float[N];   // band-limited saw (24 harmonics) as a lookup table
        float max = 0f;
        for (int i = 0; i < N; i++)
        {
            double v = 0;
            for (int h = 1; h <= 24; h++) v += Math.Sin(TwoPi * h * i / N) / h;
            saw[i] = (float)v;
            max = Math.Max(max, Math.Abs(saw[i]));
        }
        for (int i = 0; i < N; i++) saw[i] /= max;

        double segLen = 2 * bar;
        int segs = Bars / 2;
        const double attack = 0.9, release = 1.3;
        double[] detune = { Math.Pow(2, -9 / 1200.0), 1.0, Math.Pow(2, 9 / 1200.0) };
        float[] gL = { 0.95f, 0.7f, 0.3f }, gR = { 0.3f, 0.7f, 0.95f };
        var phase = new double[segs, 5, 3];
        var rng = new Random(5);
        for (int s = 0; s < segs; s++)
            for (int k = 0; k < 5; k++)
                for (int v = 0; v < 3; v++) phase[s, k, v] = rng.NextDouble();

        double l1 = 0, l2 = 0, r1 = 0, r2 = 0;
        for (int n = 0; n < L.Length; n++)
        {
            double t = n / (double)sr;
            int seg = (int)(t / segLen);
            double sumL = 0, sumR = 0;
            for (int s = seg - 1; s <= seg; s++)
            {
                if (s < 0 || s >= segs) continue;
                double st = s * segLen, et = st + segLen;
                double env = Math.Min(1.0, (t - st) / attack);
                if (t > et) env *= 1.0 - (t - et) / release;
                if (env <= 0) continue;
                env = env * env * (3 - 2 * env);   // smooth
                int[] chord = Chords[s % 4];
                for (int k = 0; k < 5; k++)
                {
                    double f = Mtof(chord[k]);
                    for (int v = 0; v < 3; v++)
                    {
                        double p = phase[s, k, v] + f * detune[v] / sr;
                        if (p >= 1) p -= 1;
                        phase[s, k, v] = p;
                        float x = saw[(int)(p * N) & (N - 1)];
                        sumL += x * env * gL[v];
                        sumR += x * env * gR[v];
                    }
                }
            }
            // slowly breathing low-pass (12 dB)
            double fc = 650 + 1000 * (0.5 + 0.5 * Math.Sin(TwoPi * t * 0.035));
            double a = 1 - Math.Exp(-TwoPi * fc / sr);
            l1 += (sumL - l1) * a; l2 += (l1 - l2) * a;
            r1 += (sumR - r1) * a; r2 += (r1 - r2) * a;
            L[n] = (float)(l2 * 0.06);
            R[n] = (float)(r2 * 0.06);
        }
    }

    // ------------------------------------------------------------------ drums and bass

    static void Kick(float[] buf, int start, int sr, float vel)
    {
        int len = (int)(0.35 * sr);
        double ph = 0;
        for (int j = 0; j < len && start + j < buf.Length; j++)
        {
            double t = j / (double)sr;
            ph += TwoPi * (48 + 120 * Math.Exp(-t * 28)) / sr;
            double a = Math.Exp(-t * 8) * Math.Min(1.0, t * 400);
            buf[start + j] += (float)(Math.Sin(ph) * a * vel);
        }
    }

    static void Snare(float[] buf, float[] send, int start, int sr, float vel, Random rng)
    {
        int len = (int)(0.28 * sr);
        double ph = 0, lp = 0;
        for (int j = 0; j < len && start + j < buf.Length; j++)
        {
            double t = j / (double)sr;
            double w = rng.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.35;
            double noise = (w - lp) * Math.Exp(-t * 16);
            double tone = Math.Sin(ph) * Math.Exp(-t * 30) * 0.6;
            ph += TwoPi * 190 / sr;
            float x = (float)((tone + noise) * vel * 0.7);
            buf[start + j] += x;
            send[start + j] += x;
        }
    }

    static void Hat(float[] buf, int start, int sr, float vel, bool open, Random rng)
    {
        int len = (int)((open ? 0.3 : 0.07) * sr);
        double lp = 0, decay = open ? 11 : 70;
        for (int j = 0; j < len && start + j < buf.Length; j++)
        {
            double t = j / (double)sr;
            double w = rng.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.7;
            buf[start + j] += (float)((w - lp) * Math.Exp(-t * decay) * vel * 0.5);
        }
    }

    static void Bass(float[] buf, int start, int len, int sr, int midi, float vel)
    {
        double f = Mtof(midi), ph = 0;
        int rel = (int)(0.05 * sr), atk = (int)(0.008 * sr);
        for (int j = 0; j < len + rel && start + j < buf.Length; j++)
        {
            double env = Math.Min(1.0, j / (double)atk);
            if (j > len) env *= 1.0 - (j - len) / (double)rel;
            ph += TwoPi * f / sr;
            // fundamental + 2nd and 3rd harmonics, gently driven: warm and audible on small speakers
            double s = Math.Sin(ph) + 0.35 * Math.Sin(2 * ph) + 0.15 * Math.Sin(3 * ph);
            buf[start + j] += (float)(Math.Tanh(1.8 * s) * env * vel * 0.8);
        }
    }

    // ------------------------------------------------------------------ wind and reverb

    // Two channels of noise through a slowly sweeping band-pass filter.
    class Wind
    {
        readonly int sr; readonly Random rng;
        double lowL, bandL, lowR, bandR;
        public Wind(int sr, Random rng) { this.sr = sr; this.rng = rng; }

        public void Next(double t, out float l, out float r)
        {
            double sweep = 0.5 + 0.5 * Math.Sin(TwoPi * t * 0.05);
            double swell = 0.4 + 0.6 * (0.5 + 0.5 * Math.Sin(TwoPi * t * 0.021 + 1.3));
            l = Band(ref lowL, ref bandL, 350 + 1500 * sweep) * (float)swell;
            r = Band(ref lowR, ref bandR, 400 + 1400 * (1 - sweep)) * (float)swell;
        }

        float Band(ref double low, ref double band, double fc)
        {
            double f = 2 * Math.Sin(Math.PI * Math.Min(fc, sr / 6.0) / sr);
            double input = rng.NextDouble() * 2 - 1;
            low += f * band;
            double high = input - low - 0.25 * band;
            band += f * high;
            return (float)(band * 0.12);
        }
    }

    // Small Schroeder/Freeverb-style reverb: 4 damped combs + 2 all-passes per channel.
    class Reverb
    {
        readonly float[][] combL, combR, apL, apR;
        readonly int[] ciL, ciR, aiL, aiR;
        readonly float[] dampL = new float[4], dampR = new float[4];
        const float Feedback = 0.85f, Damp = 0.25f, ApFeedback = 0.5f;

        public Reverb(int sr)
        {
            double k = sr / 44100.0;
            int[] combs = { 1116, 1188, 1277, 1356 };
            int[] aps = { 556, 441 };
            combL = new float[4][]; combR = new float[4][];
            apL = new float[2][]; apR = new float[2][];
            ciL = new int[4]; ciR = new int[4]; aiL = new int[2]; aiR = new int[2];
            for (int i = 0; i < 4; i++)
            {
                combL[i] = new float[(int)(combs[i] * k * 1.6)];
                combR[i] = new float[(int)((combs[i] + 23) * k * 1.6)];
            }
            for (int i = 0; i < 2; i++)
            {
                apL[i] = new float[(int)(aps[i] * k)];
                apR[i] = new float[(int)((aps[i] + 23) * k)];
            }
        }

        public void Process(float input, out float l, out float r)
        {
            l = Channel(input, combL, ciL, dampL, apL, aiL);
            r = Channel(input, combR, ciR, dampR, apR, aiR);
        }

        static float Channel(float input, float[][] combs, int[] ci, float[] damp, float[][] aps, int[] ai)
        {
            float sum = 0f;
            for (int i = 0; i < combs.Length; i++)
            {
                float[] c = combs[i];
                float y = c[ci[i]];
                damp[i] = y * (1 - Damp) + damp[i] * Damp;
                c[ci[i]] = input + damp[i] * Feedback;
                if (++ci[i] >= c.Length) ci[i] = 0;
                sum += y;
            }
            float x = sum * 0.25f;
            for (int i = 0; i < aps.Length; i++)
            {
                float[] a = aps[i];
                float b = a[ai[i]];
                a[ai[i]] = x + b * ApFeedback;
                x = b - x * ApFeedback;
                if (++ai[i] >= a.Length) ai[i] = 0;
            }
            return x;
        }
    }
}
