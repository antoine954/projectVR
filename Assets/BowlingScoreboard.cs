using System.Text;
using TMPro;
using UnityEngine;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Tableau des scores en texte (TextMeshPro, 3D ou UI world-space).
    /// Affiche pour chaque joueur : les marques (X / - chiffres) et les scores cumulés.
    /// </summary>
    public class BowlingScoreboard : MonoBehaviour
    {
        [SerializeField] private BowlingGameManager manager;
        [SerializeField] private TMP_Text text;
        [SerializeField] private Color currentPlayerColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private int nameWidth = 9;
        [SerializeField] private int cellWidth = 6;

        private void OnEnable()
        {
            if (manager != null) manager.ScoreChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (manager != null) manager.ScoreChanged -= Refresh;
        }

        public void Refresh()
        {
            if (manager == null || text == null || manager.Scores.Count == 0) return;

            var sb = new StringBuilder("<mspace=0.6em>");
            int frames = manager.Scores[0].MaxFrames;

            // En-tête
            sb.Append(Pad("", nameWidth));
            for (int f = 0; f < frames; f++) sb.Append(Pad((f + 1).ToString(), cellWidth));
            sb.Append(Pad("TOT", cellWidth)).Append('\n');

            for (int p = 0; p < manager.Scores.Count; p++)
            {
                var s = manager.Scores[p];
                bool current = p == manager.CurrentPlayer && manager.CurrentState != BowlingGameManager.State.GameOver;
                if (current) sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(currentPlayerColor)).Append('>');

                // Ligne 1 : nom + marques
                sb.Append(Pad(Trim(manager.PlayerNames[p], nameWidth - 1), nameWidth));
                for (int f = 0; f < frames; f++) sb.Append(Pad(string.Join(" ", s.FrameMarks(f)), cellWidth));
                sb.Append('\n');

                // Ligne 2 : scores cumulés
                sb.Append(Pad("", nameWidth));
                for (int f = 0; f < frames; f++)
                {
                    var c = s.CumulativeScore(f);
                    sb.Append(Pad(c.HasValue ? c.Value.ToString() : "", cellWidth));
                }
                sb.Append(Pad(s.TotalScore.ToString(), cellWidth));

                if (current) sb.Append("</color>");
                sb.Append("\n\n");
            }

            if (manager.CurrentState == BowlingGameManager.State.GameOver && manager.FinalScores != null)
            {
                int best = 0;
                for (int i = 1; i < manager.FinalScores.Length; i++)
                    if (manager.FinalScores[i] > manager.FinalScores[best]) best = i;
                sb.Append("Winner: ").Append(manager.PlayerNames[best]).Append(" (").Append(manager.FinalScores[best]).Append(')');
            }

            sb.Append("</mspace>");
            text.text = sb.ToString();
        }

        private static string Pad(string s, int w) => s.Length >= w ? s : s.PadRight(w);
        private static string Trim(string s, int w) => s.Length <= w ? s : s.Substring(0, w);
    }
}
