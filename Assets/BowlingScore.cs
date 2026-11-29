using System.Collections.Generic;
using System.Text;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Logique de score du bowling (pure C#, aucune dépendance Unity -> testable).
    /// Règles officielles : strike = 10 + 2 lancers suivants, spare = 10 + 1 lancer suivant,
    /// dernière frame : 3e lancer si strike ou spare.
    /// Le nombre de frames est configurable (10 en vrai, 3-5 pour un mini-jeu court).
    /// </summary>
    public class BowlingScore
    {
        public const int PinCount = 10;

        public int MaxFrames { get; }
        private readonly List<List<int>> frames = new List<List<int>>();

        public BowlingScore(int maxFrames = 10)
        {
            MaxFrames = maxFrames < 1 ? 1 : maxFrames;
        }

        public IReadOnlyList<List<int>> Frames => frames;

        /// <summary>Index (0-based) de la frame en cours.</summary>
        public int CurrentFrameIndex
        {
            get
            {
                if (frames.Count == 0) return 0;
                int last = frames.Count - 1;
                return IsFrameComplete(last) && last < MaxFrames - 1 ? last + 1 : last;
            }
        }

        public bool IsGameOver => frames.Count == MaxFrames && IsFrameComplete(MaxFrames - 1);

        private bool IsLastFrame(int i) => i == MaxFrames - 1;

        public bool IsFrameComplete(int i)
        {
            if (i < 0 || i >= frames.Count) return false;
            var f = frames[i];
            if (!IsLastFrame(i)) return f.Count == 2 || (f.Count == 1 && f[0] == PinCount);
            if (f.Count == 3) return true;
            return f.Count == 2 && f[0] + f[1] < PinCount;
        }

        /// <summary>Nombre de quilles debout avant le prochain lancer.</summary>
        public int PinsStanding
        {
            get
            {
                if (IsGameOver) return 0;
                int i = CurrentFrameIndex;
                if (i >= frames.Count) return PinCount; // nouvelle frame
                var f = frames[i];
                if (!IsLastFrame(i)) return PinCount - Sum(f);

                switch (f.Count)
                {
                    case 0: return PinCount;
                    case 1: return f[0] == PinCount ? PinCount : PinCount - f[0];
                    case 2:
                        if (f[0] == PinCount) return f[1] == PinCount ? PinCount : PinCount - f[1];
                        return f[0] + f[1] == PinCount ? PinCount : 0;
                    default: return 0;
                }
            }
        }

        /// <summary>Lancer en cours dans la frame (0, 1 ou 2).</summary>
        public int CurrentRollInFrame
        {
            get
            {
                int i = CurrentFrameIndex;
                return i < frames.Count ? frames[i].Count : 0;
            }
        }

        /// <summary>Enregistre un lancer. Renvoie false si invalide ou partie finie.</summary>
        public bool AddRoll(int pins)
        {
            if (IsGameOver || pins < 0 || pins > PinsStanding) return false;
            int i = CurrentFrameIndex;
            if (i >= frames.Count) frames.Add(new List<int>());
            frames[i].Add(pins);
            return true;
        }

        /// <summary>
        /// Score cumulé à la fin de la frame i, ou null si pas encore calculable
        /// (bonus de strike/spare en attente).
        /// </summary>
        public int? CumulativeScore(int frameIndex)
        {
            var rolls = new List<int>();
            var starts = new List<int>();
            foreach (var f in frames) { starts.Add(rolls.Count); rolls.AddRange(f); }

            int total = 0;
            for (int i = 0; i <= frameIndex; i++)
            {
                if (i >= frames.Count || !IsFrameComplete(i)) return null;
                var f = frames[i];
                int s = starts[i];

                if (IsLastFrame(i)) { total += Sum(f); continue; }

                if (f[0] == PinCount) // strike
                {
                    if (rolls.Count < s + 3) return null;
                    total += PinCount + rolls[s + 1] + rolls[s + 2];
                }
                else if (f[0] + f[1] == PinCount) // spare
                {
                    if (rolls.Count < s + 3) return null;
                    total += PinCount + rolls[s + 2];
                }
                else total += f[0] + f[1];
            }
            return total;
        }

        /// <summary>Meilleur score connu jusqu'ici (dernière frame calculable).</summary>
        public int TotalScore
        {
            get
            {
                for (int i = frames.Count - 1; i >= 0; i--)
                {
                    var s = CumulativeScore(i);
                    if (s.HasValue) return s.Value;
                }
                return 0;
            }
        }

        /// <summary>Symboles d'affichage d'une frame : "X", "/", "-", chiffres.</summary>
        public string[] FrameMarks(int i)
        {
            if (i >= frames.Count) return new string[0];
            var f = frames[i];
            var m = new string[f.Count];

            if (!IsLastFrame(i))
            {
                if (f[0] == PinCount) return new[] { "X" };
                m[0] = Num(f[0]);
                if (f.Count > 1) m[1] = f[0] + f[1] == PinCount ? "/" : Num(f[1]);
                return m;
            }

            // Dernière frame
            m[0] = f[0] == PinCount ? "X" : Num(f[0]);
            if (f.Count > 1)
            {
                if (f[0] == PinCount) m[1] = f[1] == PinCount ? "X" : Num(f[1]);
                else m[1] = f[0] + f[1] == PinCount ? "/" : Num(f[1]);
            }
            if (f.Count > 2)
            {
                bool secondOpensRack = f[0] == PinCount && f[1] != PinCount;
                if (secondOpensRack) m[2] = f[1] + f[2] == PinCount ? "/" : Num(f[2]);
                else m[2] = f[2] == PinCount ? "X" : Num(f[2]);
            }
            return m;
        }

        /// <summary>Ligne texte pour debug / tableau simple.</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < MaxFrames; i++)
            {
                sb.Append('[').Append(string.Join(" ", FrameMarks(i))).Append(' ');
                var s = CumulativeScore(i);
                sb.Append(s.HasValue ? s.Value.ToString() : "").Append(']');
            }
            return sb.ToString();
        }

        private static int Sum(List<int> l) { int s = 0; foreach (var v in l) s += v; return s; }
        private static string Num(int v) => v == 0 ? "-" : v.ToString();
    }
}
