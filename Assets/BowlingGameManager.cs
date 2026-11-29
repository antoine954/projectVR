using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Amanclefi.Bowling
{
    /// <summary>
    /// Cerveau du mini-jeu : déroulé des lancers, comptage des quilles, score, tours des joueurs.
    ///
    /// Cycle d'un lancer :
    ///   WaitingForThrow --(boule passe la ligne de faute)--> BallRolling
    ///   BallRolling --(boule dans la fosse / arrêtée / timeout)--> Settling
    ///   Settling --(quilles immobiles)--> comptage + score --> WaitingForThrow (ou GameOver)
    /// </summary>
    public class BowlingGameManager : MonoBehaviour
    {
        public enum State { Idle, WaitingForThrow, BallRolling, Settling, Scoring, GameOver }

        [Header("Références")]
        [SerializeField] private PinSetter pinSetter;
        [SerializeField] private BowlingBall ball;
        [Tooltip("Transform dont le forward = direction de la piste (ex : le PinSetter ou la piste).")]
        [SerializeField] private Transform laneDirection;

        [Header("Partie")]
        [Tooltip("10 = partie officielle. 3 à 5 conseillé pour un mini-jeu de party game.")]
        [SerializeField] private int framesPerGame = 5;
        [SerializeField] private List<string> playerNames = new List<string> { "Player 1" };
        [SerializeField] private bool startOnAwake = true;

        [Header("Timings (secondes)")]
        [Tooltip("Durée max d'un lancer avant de forcer la fin (boule coincée).")]
        [SerializeField] private float maxRollTime = 8f;
        [Tooltip("Si la boule roule plus lentement que ça pendant 'ballStoppedTime', le lancer est fini.")]
        [SerializeField] private float ballStoppedSpeed = 0.15f;
        [SerializeField] private float ballStoppedTime = 1f;
        [Tooltip("Temps minimum laissé aux quilles pour tomber après la fin du lancer.")]
        [SerializeField] private float minSettleTime = 1.5f;
        [SerializeField] private float maxSettleTime = 5f;
        [Tooltip("Pause pour voir le résultat avant de remettre les quilles.")]
        [SerializeField] private float resultDisplayTime = 1.5f;
        [Tooltip("Si la boule tombe sous cette hauteur (hors du monde), le lancer est fini.")]
        [SerializeField] private float killY = -5f;

        [Header("Events (sons, FX, UI)")]
        public UnityEvent onThrowStarted;
        public UnityEvent onStrike;
        public UnityEvent onSpare;
        public UnityEvent onMiss;        // 0 quille sur le lancer
        public UnityEvent<int> onPinsKnocked;   // nb de quilles tombées sur ce lancer
        public UnityEvent<string> onTurnChanged; // nom du joueur dont c'est le tour
        public UnityEvent<int> onGameOverWinner; // index du gagnant

        /// <summary>Appelé à chaque changement de score (pour le tableau).</summary>
        public event Action ScoreChanged;

        /// <summary>
        /// Event statique pour le hub du plateau : scores finaux de chaque joueur.
        /// Le hub peut s'y abonner sans référence à la scène du bowling.
        /// </summary>
        public static event Action<int[]> GameFinished;

        public State CurrentState { get; private set; } = State.Idle;
        public IReadOnlyList<BowlingScore> Scores => scores;
        public IReadOnlyList<string> PlayerNames => playerNames;
        public int CurrentPlayer { get; private set; }
        public int[] FinalScores { get; private set; }

        private readonly List<BowlingScore> scores = new List<BowlingScore>();
        private float rollTimer, stoppedTimer, settleTimer;
        private bool ballInPit;
        private int standingBeforeRoll;

        private void Start()
        {
            if (laneDirection == null && pinSetter != null) laneDirection = pinSetter.transform;
            if (startOnAwake) StartGame(playerNames);
        }

        /// <summary>Lance une nouvelle partie (peut être appelé par le hub avec les vrais joueurs).</summary>
        public void StartGame(IList<string> names)
        {
            StopAllCoroutines();
            if (names != null && names.Count > 0 && !ReferenceEquals(names, playerNames))
                playerNames = new List<string>(names);
            if (playerNames.Count == 0) playerNames.Add("Player 1");

            scores.Clear();
            foreach (var _ in playerNames) scores.Add(new BowlingScore(framesPerGame));

            CurrentPlayer = 0;
            FinalScores = null;
            pinSetter.ResetAll();
            ball.ReturnToRack();
            BeginWaiting();
            onTurnChanged?.Invoke(playerNames[CurrentPlayer]);
            ScoreChanged?.Invoke();
        }

        private void BeginWaiting()
        {
            standingBeforeRoll = scores[CurrentPlayer].PinsStanding;
            ballInPit = false;
            CurrentState = State.WaitingForThrow;
        }

        // ---------- Notifications des triggers ----------

        public void NotifyBallCrossedFoulLine(BowlingBall b)
        {
            if (b != ball || CurrentState != State.WaitingForThrow) return;
            if (ball.Body.isKinematic) return; // encore tenue en main

            ball.ApplyLaunchAssist(laneDirection ? laneDirection.forward : Vector3.forward);
            rollTimer = stoppedTimer = 0f;
            ballInPit = false;
            CurrentState = State.BallRolling;
            onThrowStarted?.Invoke();
        }

        public void NotifyBallInPit(BowlingBall b)
        {
            if (b == ball && CurrentState == State.BallRolling) ballInPit = true;
        }

        // ---------- Boucle ----------

        private void Update()
        {
            switch (CurrentState)
            {
                case State.BallRolling: UpdateRolling(); break;
                case State.Settling: UpdateSettling(); break;
            }
        }

        private void UpdateRolling()
        {
            rollTimer += Time.deltaTime;
            stoppedTimer = ball.Speed < ballStoppedSpeed ? stoppedTimer + Time.deltaTime : 0f;

            bool ended = ballInPit
                         || stoppedTimer >= ballStoppedTime
                         || rollTimer >= maxRollTime
                         || ball.transform.position.y < killY;

            if (ended)
            {
                settleTimer = 0f;
                CurrentState = State.Settling;
            }
        }

        private void UpdateSettling()
        {
            settleTimer += Time.deltaTime;
            bool settled = settleTimer >= minSettleTime && pinSetter.AllSettled();
            if (settled || settleTimer >= maxSettleTime) StartCoroutine(ScoreRoll());
        }

        // ---------- Score ----------

        private IEnumerator ScoreRoll()
        {
            CurrentState = State.Scoring;

            var score = scores[CurrentPlayer];
            int frameBefore = score.CurrentFrameIndex;

            int knocked = Mathf.Clamp(standingBeforeRoll - pinSetter.CountStanding(), 0, standingBeforeRoll);
            score.AddRoll(knocked);

            onPinsKnocked?.Invoke(knocked);
            FireFeedback(knocked, standingBeforeRoll);
            ScoreChanged?.Invoke();

            yield return new WaitForSeconds(resultDisplayTime);

            bool frameDone = score.IsGameOver || score.CurrentFrameIndex != frameBefore;

            if (frameDone)
            {
                if (!AdvanceToNextPlayer())
                {
                    EndGame();
                    yield break;
                }
                pinSetter.ResetAll();
                onTurnChanged?.Invoke(playerNames[CurrentPlayer]);
            }
            else if (score.PinsStanding == BowlingScore.PinCount)
            {
                pinSetter.ResetAll();   // strike ou spare dans la dernière frame
            }
            else
            {
                pinSetter.SweepFallen(); // 2e lancer : on retire les quilles tombées
            }

            ball.ReturnToRack();
            BeginWaiting();
        }

        private void FireFeedback(int knocked, int standingBefore)
        {
            if (knocked == 0) { onMiss?.Invoke(); return; }
            if (knocked != standingBefore) return;
            // 10 quilles debout avant le lancer = jeu complet -> strike (aussi en dernière frame)
            if (standingBefore == BowlingScore.PinCount) onStrike?.Invoke();
            else onSpare?.Invoke();
        }

        /// <summary>Passe au joueur suivant qui n'a pas fini. Renvoie false si tout le monde a fini.</summary>
        private bool AdvanceToNextPlayer()
        {
            for (int i = 1; i <= scores.Count; i++)
            {
                int p = (CurrentPlayer + i) % scores.Count;
                if (!scores[p].IsGameOver) { CurrentPlayer = p; return true; }
            }
            return false;
        }

        private void EndGame()
        {
            CurrentState = State.GameOver;
            FinalScores = new int[scores.Count];
            int winner = 0;
            for (int i = 0; i < scores.Count; i++)
            {
                FinalScores[i] = scores[i].TotalScore;
                if (FinalScores[i] > FinalScores[winner]) winner = i;
            }
            ScoreChanged?.Invoke();
            onGameOverWinner?.Invoke(winner);
            GameFinished?.Invoke(FinalScores);
        }
    }
}
