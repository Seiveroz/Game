// -----------------------------------------------------------------------------
//  MatchEngine.cs — the referee, the clock and the whole match loop.
//
//  Every frame it:
//    * advances the match clock (configurable minutes per real second)
//    * ticks both team brains, the dribbling, the aerial duels, the tackles and
//      the goalkeepers — in that order, so decisions are made on fresh data
//    * watches the ball for goals, throw-ins, corners and goal kicks
//    * tracks the statistics (possession, passes, shots, xG, distance, cards)
//    * runs the restarts (kick off, throw in, corner, goal kick, free kick...)
//    * ends the half and the match at the right moment
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.AI;
using FootballLife.Util;

namespace FootballLife.Match
{
    public enum MatchState { PreMatch, KickOff, Playing, GoalCelebration, HalfTime, FullTime, Paused }

    public class MatchEngine : MonoBehaviour
    {
        public static MatchEngine I;
        public static MatchRules Rules { get { return I != null ? I.rules : null; } }

        [Header("تنظیمات مسابقه")]
        public MatchConfig config = new MatchConfig();
        public MatchRules rules;
        public Commentary commentary = new Commentary();

        [Header("وضعیت (خودکار)")]
        public MatchState state = MatchState.PreMatch;
        public int[] score = new int[2];
        public float clock;                 // match minutes played
        public int currentHalf = 1;
        public float celebrationTimer;
        public float LastShotDistance = 18f;
        public float timeSinceGoal;
        public Transform playersRoot;

        private TeamController[] teams;
        private float lastIntentTime;
        private PlayerEntity lastTouchSeen;
        private KickIntent lastIntentSeen = KickIntent.None;
        private PlayerEntity[] lastPasser = new PlayerEntity[2];
        private float[] lastPasserTime = new float[2];
        private GameTuning T { get { return GameTuning.I; } }

        public TeamController HomeTeam { get { return teams != null ? teams[0] : null; } }
        public TeamController AwayTeam { get { return teams != null ? teams[1] : null; } }
        public bool IsSetPiece { get { return rules != null && rules.IsRestart; } }
        public float MatchMinute { get { return clock; } }
        public float HalfLengthMinutes { get { return T != null ? T.match.minutesPerHalf : 45f; } }
        public bool BallInPlay { get { return state == MatchState.Playing && !IsSetPiece; } }

        private void Awake()
        {
            I = this;
            if (rules == null) rules = GetComponent<MatchRules>();
            if (rules == null) rules = gameObject.AddComponent<MatchRules>();
        }

        // ==================================================================
        //  SETUP
        // ==================================================================
        public void Setup(MatchConfig cfg, GameRoot root)
        {
            config = cfg;
            rules.Initialise(this);
            Pitch.Flip = 1f;
            clock = 0f;
            score[0] = 0; score[1] = 0;
            currentHalf = 1;
            commentary.lines.Clear();

            if (playersRoot == null)
            {
                GameObject pr = new GameObject("Players");
                pr.transform.SetParent(transform, false);
                playersRoot = pr.transform;
            }

            teams = new TeamController[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject("Team" + i + "_" + cfg.Team(i).clubName);
                go.transform.SetParent(transform, false);
                TeamController tc = go.AddComponent<TeamController>();
                tc.teamIndex = i;
                TeamSetup setup = cfg.Team(i);
                FormationType formation = i == 0 ? setup.formation : cfg.awayFormation;
                tc.Setup(setup, formation);
                teams[i] = tc;
            }

            SpawnTeams();
            root.teams = teams;
            root.match = this;
            root.stats = new MatchStats();
            rules.StartKickOff(0);
            state = MatchState.KickOff;
        }

        private void SpawnTeams()
        {
            for (int ti = 0; ti < 2; ti++)
            {
                TeamController tc = teams[ti];
                FormationData formation = tc.formation;
                bool humanTeam = config.Team(ti).humanControlled;

                for (int s = 0; s < formation.Count; s++)
                {
                    FormationSlot slot = formation.slots[s];
                    bool human = humanTeam && s == HumanSlotIndex(formation);
                    Goalkeeper gk;
                    PlayerEntity p = PlayerFactory.Spawn(tc, s, config.Team(ti), slot, human, playersRoot, out gk);
                    if (gk != null) tc.keeper = gk;
                    if (human) GameRoot.I.humanPlayer = p;
                }
            }
        }

        /// <summary>Which slot the human starts in: a central attacker if possible.</summary>
        private int HumanSlotIndex(FormationData formation)
        {
            int best = -1;
            for (int i = 0; i < formation.Count; i++)
            {
                Role r = formation.slots[i].role;
                if (r == Role.AM || r == Role.CM) return i;
                if (r == Role.ST && best < 0) best = i;
            }
            if (best >= 0) return best;
            return formation.Count - 1;
        }

        // ==================================================================
        //  MAIN LOOP
        // ==================================================================
        private void Update()
        {
            if (state == MatchState.PreMatch || state == MatchState.Paused) return;
            float dt = Time.deltaTime;

            if (globalSpeed() <= 0f) return;

            switch (state)
            {
                case MatchState.GoalCelebration:
                    celebrationTimer -= dt * globalSpeed();
                    if (celebrationTimer <= 0f)
                    {
                        EndCelebration();
                    }
                    return;

                case MatchState.HalfTime:
                    return;
            }

            // ---- clock -------------------------------------------------------
            float timeScale = T != null ? T.match.timeScaleMinutesPerSecond : 0.75f;
            if (state == MatchState.Playing && !IsSetPiece)
            {
                clock += dt * timeScale * globalSpeed();
                timeSinceGoal += dt;
                MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                if (st != null)
                {
                    BallController b = BallController.I;
                    int poss = b != null && b.possessionTeam >= 0 ? b.possessionTeam : -1;
                    st.TickDistance(dt, true);
                    if (poss >= 0) st.PossessionTick(dt, poss);
                }
            }

            // ---- restarts ------------------------------------------------------
            if (IsSetPiece)
            {
                rules.restartTimer -= dt * globalSpeed();
                rules.Tick(dt);
                TickGameplay(dt, true);
                if (rules.restartTimer <= 0f) rules.TakeRestart();
                return;
            }

            TickGameplay(dt, false);
            rules.Tick(dt);
            WatchBall();
            CheckHalfEnd();
        }

        private float globalSpeed()
        {
            return T != null ? Mathf.Max(0.05f, T.globalSpeed) : 1f;
        }

        /// <summary>Runs the simulation systems in a fixed, meaningful order.</summary>
        private void TickGameplay(float dt, bool setPiece)
        {
            for (int i = 0; i < teams.Length; i++) if (teams[i] != null) teams[i].ComputeMarking();

            // team brains decide who may chase the ball
            for (int i = 0; i < teams.Length; i++) if (teams[i] != null) teams[i].Tick(dt);

            // keepers
            for (int i = 0; i < teams.Length; i++)
                if (teams[i] != null && teams[i].keeper != null) teams[i].keeper.Tick(dt);

            if (!setPiece)
            {
                DribbleSystem.UpdateOwner(dt);
                HeaderSystem.Update(dt);
                TackleSystem.Update(dt);
            }

            EvaluateBallEvents();
        }

        // ==================================================================
        //  BALL EVENTS (goals, out of play, touches, pass completion)
        // ==================================================================
        private void WatchBall()
        {
            BallController ball = BallController.I;
            if (ball == null || ball.IsFrozen) return;
            Vector3 p = ball.transform.position;

            // ---- goal? -------------------------------------------------------
            for (int d = 0; d < 2; d++)
            {
                if (Pitch.IsGoal(p, d))
                {
                    RegisterGoal(1 - d, d, p);
                    return;
                }
            }

            // ---- touch line ---------------------------------------------------
            if (Mathf.Abs(p.z) > Pitch.HalfWidth + Pitch.BallRadius * 0.6f)
            {
                int lastTeam = ball.lastTouch != null ? ball.lastTouch.teamIndex : 0;
                rules.ThrowIn(1 - lastTeam, p);
                return;
            }

            // ---- goal line (outside the goal mouth) ----------------------------
            if (Mathf.Abs(p.x) > Pitch.HalfLength + Pitch.BallRadius * 0.6f)
            {
                int lastTeam = ball.lastTouch != null ? ball.lastTouch.teamIndex : 0;
                // which team defends the goal the ball went out of?
                int defending = Pitch.AttackDir(0) > 0f ? (p.x < 0f ? 0 : 1) : (p.x < 0f ? 1 : 0);
                if (lastTeam == defending) rules.Corner(1 - defending, p);   // corner for the attackers
                else rules.GoalKick(defending, p);
            }
        }

        private void RegisterGoal(int scoringTeam, int concedingTeam, Vector3 where)
        {
            score[scoringTeam]++;
            PlayerEntity scorer = ball_lastTouch();
            bool ownGoal = scorer != null && scorer.teamIndex != scoringTeam;
            PlayerEntity assist = null;

            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (scorer != null && !ownGoal)
            {
                scorer.GoalsThisMatch++;
                if (st != null) st.For(scorer).goals++;
                assist = lastPasser[scoringTeam];
                if (assist != null && assist == scorer) assist = null;
                if (assist != null && Time.time - lastPasserTime[scoringTeam] > 12f) assist = null;
                if (assist != null)
                {
                    assist.AssistsThisMatch++;
                    if (st != null) st.For(assist).assists++;
                }
            }
            if (st != null) st.Feed("⚽ " + ScoreLine());

            if (commentary != null) commentary.OnGoal(ownGoal ? null : scorer, assist, scoringTeam);

            timeSinceGoal = 0f;
            celebrationTimer = (T != null ? T.match.goalCelebrationTime : 3.2f);
            state = MatchState.GoalCelebration;

            // celebrate & reset
            TeamController sc = teams[scoringTeam];
            for (int i = 0; i < sc.players.Count; i++)
            {
                PlayerEntity pl = sc.players[i];
                if (pl == null) continue;
                if (pl.rig != null) pl.rig.SetCelebrating(scorer == null || pl != scorer ? Random.value < 0.85f : true);
                pl.StandStill();
            }

            BallController ball = BallController.I;
            if (ball != null) ball.FreezeAt(where);

            pendingKickOffTeam = concedingTeam;
        }

        private PlayerEntity ball_lastTouch()
        {
            BallController b = BallController.I;
            return b != null ? b.lastTouch : null;
        }

        private int pendingKickOffTeam;

        private void EndCelebration()
        {
            for (int ti = 0; ti < 2; ti++)
            {
                TeamController tc = teams[ti];
                for (int i = 0; i < tc.players.Count; i++)
                    if (tc.players[i] != null && tc.players[i].rig != null) tc.players[i].rig.SetCelebrating(false);
            }
            rules.StartKickOff(pendingKickOffTeam);
            state = MatchState.KickOff;
        }

        public string ScoreLine()
        {
            return config.home.shortName + " " + score[0] + " - " + score[1] + " " + config.away.shortName;
        }

        /// <summary>Tracks touches so passes can be credited and offsides punished.</summary>
        private void EvaluateBallEvents()
        {
            BallController ball = BallController.I;
            if (ball == null) return;

            if (ball.lastTouch != lastTouchSeen)
            {
                PlayerEntity toucher = ball.lastTouch;
                if (toucher != null)
                {
                    MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                    if (st != null) st.Touches(toucher);

                    // did a pass find a team mate?
                    PlayerEntity kicker = ball.lastKicker;
                    if (lastIntentSeen == KickIntent.Pass || lastIntentSeen == KickIntent.ThroughBall)
                    {
                        if (kicker != null && toucher.teamIndex == kicker.teamIndex)
                        {
                            float progress = Pitch.AttackProgress(toucher.transform.position, toucher.teamIndex)
                                           - Pitch.AttackProgress(kicker.transform.position, kicker.teamIndex);
                            if (st != null) st.PassComplete(kicker, progress > 0.08f);
                            lastPasser[toucher.teamIndex] = kicker;
                            lastPasserTime[toucher.teamIndex] = Time.time;
                        }
                    }
                    else if (lastIntentSeen == KickIntent.Cross)
                    {
                        if (kicker != null && toucher.teamIndex == kicker.teamIndex)
                        {
                            if (st != null) st.Cross(kicker, true);
                            lastPasser[toucher.teamIndex] = kicker;
                            lastPasserTime[toucher.teamIndex] = Time.time;
                        }
                    }
                    else if (lastIntentSeen == KickIntent.DribbleTouch)
                    {
                        MatchStats st2 = GameRoot.I != null ? GameRoot.I.stats : null;
                        if (st2 != null && Random.value < 0.06f) st2.Dribble(toucher, true);
                    }

                    // offside is only punished when the offside player touches it
                    rules.CheckOffsideOnTouch(toucher);
                }
                lastTouchSeen = ball.lastTouch;
            }

            lastIntentSeen = ball.intent;
            lastIntentTime = Time.time;
            if (ball.intent == KickIntent.Shot && ball.lastKicker != null)
                LastShotDistance = MathX.Dist2D(ball.lastKicker.transform.position, Pitch.AttackGoal(ball.lastKicker.teamIndex));
        }

        // ==================================================================
        //  RESTART SUPPORT
        // ==================================================================
        public void PositionTeamsForRestart(Vector3 ballPos, int attackingTeam, float minDistance)
        {
            for (int ti = 0; ti < 2; ti++)
            {
                TeamController tc = teams[ti];
                if (tc == null) continue;
                bool attacking = ti == attackingTeam;

                for (int i = 0; i < tc.players.Count; i++)
                {
                    PlayerEntity p = tc.players[i];
                    if (p == null || p.IsDown) continue;
                    FormationSlot slot = tc.SlotOf(p);
                    if (slot == null) continue;

                    Vector3 pos = tc.SlotWorldPosition(slot);

                    // keep everybody away from the ball
                    Vector3 away = pos - ballPos;
                    away.y = 0f;
                    float d = away.magnitude;
                    if (d < minDistance)
                    {
                        if (d < 0.1f) away = MathX.Flat(Pitch.OwnGoal(ti) - ballPos);
                        pos = ballPos + away.normalized * minDistance;
                    }

                    // corner / free kick near the box: attackers crowd the area
                    if (attacking && Pitch.InsidePenaltyArea(ballPos, 1 - ti) == false && (Mathf.Abs(ballPos.z) > Pitch.HalfWidth - 12f))
                    {
                        if (slot.boxRunner > 0.4f)
                        {
                            Vector3 goal = Pitch.AttackGoal(ti);
                            float inward = -Pitch.AttackDir(ti);
                            pos = new Vector3(goal.x + inward * Random.Range(5f, 11f), 0f, Random.Range(-6f, 6f));
                        }
                    }

                    pos = Pitch.Clamp(pos, 0.6f);
                    Vector3 look = MathX.Flat(ballPos - pos).normalized;
                    p.motor.ResetTo(new Vector3(pos.x, 0f, pos.z), look);
                }
            }
            // the keeper always stays in his goal area for restarts
            for (int ti = 0; ti < 2; ti++)
            {
                TeamController tc = teams[ti];
                if (tc == null || tc.goalkeeper == null) continue;
                Vector3 goal = Pitch.OwnGoal(ti);
                float inward = Pitch.AttackDir(ti);
                Vector3 gkPos = new Vector3(goal.x + inward * 1.2f, 0f, Mathf.Clamp(ballPos.z * 0.25f, -3f, 3f));
                tc.goalkeeper.motor.ResetTo(gkPos, new Vector3(-inward, 0f, 0f));
            }
        }

        public void OnRestartStarted(RestartType type)
        {
            BallController ball = BallController.I;
            if (ball == null) return;
            if (type == RestartType.KickOff) { state = MatchState.KickOff; }
            else if (state == MatchState.KickOff) { }
        }

        public void OnRestartTaken()
        {
            state = MatchState.Playing;
        }

        public Vector3 BestForwardTarget(int team, Vector3 from)
        {
            TeamController tc = teams[team];
            if (tc == null) return from + new Vector3(Pitch.AttackDir(team) * 20f, 0f, 0f);
            PlayerEntity best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < tc.players.Count; i++)
            {
                PlayerEntity p = tc.players[i];
                if (p == null || p == tc.goalkeeper || p == rules.taker) continue;
                float d = MathX.Dist2D(from, p.transform.position);
                if (d < 6f || d > 55f) continue;
                float space = CrossSystem.NearestOpponentDistance(p, 14f);
                float score = space * 0.4f + Pitch.AttackProgress(p.transform.position, team) * 8f - d * 0.05f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best != null) return best.transform.position;
            return from + new Vector3(Pitch.AttackDir(team) * 22f, 0f, Random.Range(-14f, 14f));
        }

        // ==================================================================
        //  SHOTS / CROSSES / HALF END
        // ==================================================================
        public void OnShotTaken(PlayerEntity shooter, Vector3 from)
        {
            LastShotDistance = MathX.Dist2D(from, Pitch.AttackGoal(shooter.teamIndex));
            // the keeper reacts to the shot
            TeamController def = teams[1 - shooter.teamIndex];
            if (def != null && def.keeper != null)
            {
                def.keeper.reactionDelay = Mathf.Lerp(0.28f, 0.04f, shooter.Attributes.ShotQuality) * (1.25f - def.keeper.entity.Attributes.gkReflexes / 99f);
                def.keeper.dove = false;
            }
        }

        public void RegisterCross(PlayerEntity crosser)
        {
            // attackers with a box-runner role are told to attack the box
            TeamController tc = teams[crosser.teamIndex];
            if (tc == null) return;
            for (int i = 0; i < tc.players.Count; i++)
            {
                PlayerEntity p = tc.players[i];
                if (p == null || p == crosser || p.brain == null) continue;
                FormationSlot slot = tc.SlotOf(p);
                if (slot == null || slot.boxRunner < 0.35f) continue;
                float d = MathX.Dist2D(p.transform.position, Pitch.AttackGoal(tc.teamIndex));
                if (d > 38f) continue;
                if (p.brain.boxRunTimer <= 0f)
                {
                    p.brain.boxRunTimer = 2.6f;
                    Vector3 goal = Pitch.AttackGoal(tc.teamIndex);
                    float inward = -Pitch.AttackDir(tc.teamIndex);
                    p.brain.runTargetPoint = new Vector3(goal.x + inward * Random.Range(5f, 10f), 0f, Random.Range(-5f, 5f));
                }
            }
        }

        private void CheckHalfEnd()
        {
            if (state != MatchState.Playing) return;
            float limit = HalfLengthMinutes;
            if (clock < limit) return;

            if (currentHalf == 1)
            {
                currentHalf = 2;
                clock = limit;                      // the clock restarts at 45:00
                state = MatchState.HalfTime;
                if (commentary != null) commentary.OnHalfTime(score[0], score[1]);
                // swap ends and restart
                Pitch.Flip = -1f;
                clock = 0f;
                rules.ResetForNewHalf();
                rules.StartKickOff(1);
                state = MatchState.KickOff;
            }
            else
            {
                state = MatchState.FullTime;
                if (commentary != null) commentary.OnFullTime(score[0], score[1]);
                MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                if (st != null)
                {
                    st.Feed("پایان بازی / Full time: " + ScoreLine());
                    PlayerMatchStats best = st.BestPlayer();
                    if (best != null && best.player != null)
                        st.Feed("بهترین بازیکن / Man of the match: " + best.player.attributes.fullName + " (" + best.Rating.ToString("0.0") + ")");
                }
                for (int i = 0; i < PlayerEntity.All.Count; i++)
                    if (PlayerEntity.All[i] != null) PlayerEntity.All[i].StandStill();
            }
        }

        // ==================================================================
        //  PUBLIC HELPERS FOR THE UI
        // ==================================================================
        public string ClockText()
        {
            float halfLength = HalfLengthMinutes;
            float total = (currentHalf - 1) * halfLength + Mathf.Min(clock, halfLength);
            int minutes = Mathf.FloorToInt(total);
            int seconds = Mathf.FloorToInt((total - minutes) * 60f);
            return minutes.ToString("00") + ":" + seconds.ToString("00");
        }

        public void RestartMatch()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
    }
}
