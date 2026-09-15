// -----------------------------------------------------------------------------
//  MatchRules.cs — the laws of the game.
//
//    * throw-ins, corners, goal kicks, free kicks, penalties and kick offs
//    * offside (detected at the moment the pass is played, punished on the touch)
//    * fouls and cards (yellow / second yellow / red) with suspensions later on
//
//  A restart is a little state machine: the ball is frozen, both teams take their
//  positions (defenders at least 9.15 m away), the taker walks to the ball, and
//  when the timer expires the ball is put back in play by the correct player.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.Util;
using FootballLife.AI;

namespace FootballLife.Match
{
    public enum RestartType { None, KickOff, ThrowIn, Corner, GoalKick, FreeKick, Penalty, DroppedBall }

    public class MatchRules : MonoBehaviour
    {
        public RestartType restart = RestartType.None;
        public int restartTeam;
        public Vector3 restartPosition;
        public float restartTimer;
        public PlayerEntity taker;
        public PlayerEntity pendingOffside;
        public float offsideCheckTimer;
        public bool goalScored;
        public int goalTeam = -1;
        public PlayerEntity goalScorer, goalAssist;

        private MatchEngine engine;
        private readonly Dictionary<PlayerEntity, int> yellowCards = new Dictionary<PlayerEntity, int>(8);
        private readonly Dictionary<PlayerEntity, int> redCards = new Dictionary<PlayerEntity, int>(4);
        private GameTuning T { get { return GameTuning.I; } }

        public bool IsRestart { get { return restart != RestartType.None; } }

        public void Initialise(MatchEngine owner) { engine = owner; }

        public int YellowOf(PlayerEntity p) { int v; return p != null && yellowCards.TryGetValue(p, out v) ? v : 0; }
        public int RedOf(PlayerEntity p) { int v; return p != null && redCards.TryGetValue(p, out v) ? v : 0; }

        // ==================================================================
        //  RESTARTS
        // ==================================================================
        public void StartKickOff(int team)
        {
            restart = RestartType.KickOff;
            restartTeam = team;
            restartPosition = Vector3.zero;
            restartTimer = T != null ? T.match.restartDelay * 1.4f : 1.5f;
            pendingOffside = null;
            goalScored = false;
            goalTeam = -1;
            goalScorer = null;
            goalAssist = null;
            PlaceBall(new Vector3(0f, Pitch.BallRadius, 0f));
            engine.PositionTeamsForRestart(restartPosition, team, 9.15f);
            taker = PickTaker(team, 0);
            engine.OnRestartStarted(restart);
        }

        public void ThrowIn(int team, Vector3 where)
        {
            restart = RestartType.ThrowIn;
            restartTeam = team;
            float z = Mathf.Sign(where.z) * (Pitch.HalfWidth - 0.15f);
            restartPosition = new Vector3(Mathf.Clamp(where.x, -Pitch.HalfLength + 1f, Pitch.HalfLength - 1f), 0f, z);
            restartTimer = 0.9f;
            PlaceBall(new Vector3(restartPosition.x, Pitch.BallRadius, restartPosition.z));
            engine.PositionTeamsForRestart(restartPosition, team, 3f);
            taker = PickTakerNear(team, restartPosition, 3);
            engine.OnRestartStarted(restart);
            if (engine.commentary != null) engine.commentary.OnThrowIn(team);
        }

        public void Corner(int attackingTeam, Vector3 where)
        {
            restart = RestartType.Corner;
            restartTeam = attackingTeam;
            float z = Mathf.Sign(where.z) * (Pitch.HalfWidth - 0.3f);
            float x = Mathf.Sign(where.x) * (Pitch.HalfLength - 0.3f);
            restartPosition = new Vector3(x, 0f, z);
            restartTimer = 1.3f;
            PlaceBall(new Vector3(x, Pitch.BallRadius, z));
            engine.PositionTeamsForRestart(restartPosition, attackingTeam, 3f);
            taker = PickTakerNear(attackingTeam, restartPosition, 3);
            engine.OnRestartStarted(restart);
            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.team[attackingTeam].corners++;
            if (engine.commentary != null) engine.commentary.OnCorner(attackingTeam);
        }

        public void GoalKick(int defendingTeam, Vector3 where)
        {
            restart = RestartType.GoalKick;
            restartTeam = defendingTeam;
            float dir = Pitch.AttackDir(defendingTeam);
            float x = Pitch.OwnGoal(defendingTeam).x + dir * (Pitch.GoalAreaDepth * 0.7f);
            float z = Mathf.Clamp(where.z, -Pitch.GoalAreaWidth * 0.4f, Pitch.GoalAreaWidth * 0.4f);
            restartPosition = new Vector3(x, 0f, z);
            restartTimer = 1.4f;
            PlaceBall(new Vector3(x, Pitch.BallRadius, z));
            engine.PositionTeamsForRestart(restartPosition, defendingTeam, 9.15f);
            TeamController tc = GameRoot.I != null ? GameRoot.I.teams[defendingTeam] : null;
            taker = tc != null ? tc.goalkeeper : null;
            if (taker == null) taker = PickTaker(defendingTeam, 0);
            Goalkeeper gk = taker != null ? taker.GetComponent<Goalkeeper>() : null;
            if (gk != null) gk.TakeGoalKick();
            engine.OnRestartStarted(restart);
            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.team[defendingTeam].goalKicks++;
            if (engine.commentary != null) engine.commentary.OnGoalKick(defendingTeam);
        }

        public void FreeKick(int team, Vector3 where)
        {
            restart = RestartType.FreeKick;
            restartTeam = team;
            restartPosition = Pitch.Clamp(where, 1f);
            restartPosition.y = 0f;
            restartTimer = 1.2f;
            PlaceBall(new Vector3(restartPosition.x, Pitch.BallRadius, restartPosition.z));
            engine.PositionTeamsForRestart(restartPosition, team, 9.15f);
            taker = PickTakerNear(team, restartPosition, 4);
            engine.OnRestartStarted(restart);
            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.team[team].freeKicks++;
        }

        public void Penalty(int team, Vector3 where)
        {
            restart = RestartType.Penalty;
            restartTeam = team;
            float dir = Pitch.AttackDir(team);
            Vector3 spot = Pitch.AttackGoal(team) + new Vector3(-dir * Pitch.PenaltySpot, 0f, 0f);
            restartPosition = spot;
            restartTimer = 1.6f;
            PlaceBall(new Vector3(spot.x, Pitch.BallRadius, spot.z));
            engine.PositionTeamsForRestart(spot, team, 9.15f);
            taker = PickBestPenaltyTaker(team);
            engine.OnRestartStarted(restart);
        }

        private void PlaceBall(Vector3 position)
        {
            BallController b = BallController.I;
            if (b != null) b.FreezeAt(position);
            offlineBallTeam = restartTeam;
        }

        private int offlineBallTeam = -1;
        public int OfflineBallTeam { get { return offlineBallTeam; } }

        // ==================================================================
        //  FOULS & CARDS
        // ==================================================================
        public void Foul(PlayerEntity fouler, PlayerEntity victim, Vector3 where)
        {
            if (fouler == null) return;
            int team = 1 - fouler.teamIndex;
            if (engine != null && engine.commentary != null) engine.commentary.OnFoul(fouler, victim, where);

            // card decision
            bool fromBehind = victim != null && Vector3.Dot(fouler.Facing, MathX.Flat(victim.transform.position - fouler.transform.position).normalized) > 0.5f;
            bool promising = victim != null && Pitch.AttackProgress(victim.transform.position, victim.teamIndex) > 0.62f;
            float cardRoll = Random.value + (fouler.Attributes.Aggression - 0.5f) * 0.35f;
            bool yellow = cardRoll > 0.78f || (promising && Random.value < 0.5f) || fromBehind && Random.value < 0.35f;
            bool straightRed = Random.value < 0.02f + (promising ? 0.02f : 0f);

            if (straightRed)
            {
                AddRed(fouler);
                if (engine != null && engine.commentary != null) engine.commentary.OnCard(fouler, true);
            }
            else if (yellow)
            {
                AddYellow(fouler);
                if (engine != null && engine.commentary != null) engine.commentary.OnCard(fouler, YellowOf(fouler) >= 2);
                if (YellowOf(fouler) >= 2) { AddRed(fouler); }
            }

            // send off -> remove him from play (he stays on the pitch edge, inactive)
            if (RedOf(fouler) > 0)
            {
                fouler.downTimer = 9999f;
                fouler.StandStill();
            }

            if (Pitch.InsidePenaltyArea(where, fouler.teamIndex))
                Penalty(team, where);
            else
                FreeKick(team, where);
        }

        public void AddYellow(PlayerEntity p)
        {
            if (p == null) return;
            int v = YellowOf(p) + 1;
            yellowCards[p] = v;
            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) { st.For(p).cards++; st.team[p.teamIndex].cards++; }
        }

        public void AddRed(PlayerEntity p)
        {
            if (p == null) return;
            int v = RedOf(p) + 1;
            redCards[p] = v;
        }

        // ==================================================================
        //  OFFSIDE
        // ==================================================================
        public void WatchPass(PlayerEntity passer, PlayerEntity receiver)
        {
            pendingOffside = null;
            if (T != null && !T.match.offside) return;
            if (passer == null || receiver == null || passer.team == null) return;
            if (receiver.IsGoalkeeper) return;

            float dir = passer.team.AttackDir;
            float limit = passer.team.offsideLimitX - dir * (T != null ? T.match.offsideMargin : 0.35f);
            Vector3 pos = receiver.transform.position;

            // not offside in your own half
            if (dir > 0f && pos.x < 0f) return;
            if (dir < 0f && pos.x > 0f) return;

            bool beyond = dir > 0f ? pos.x > limit : pos.x < limit;
            if (!beyond) return;

            pendingOffside = receiver;
            offsideCheckTimer = 2.2f;
        }

        public void Tick(float dt)
        {
            if (pendingOffside != null)
            {
                offsideCheckTimer -= dt;
                if (offsideCheckTimer <= 0f) pendingOffside = null;
            }
        }

        /// <summary>Called whenever somebody touches the ball — punishes a pending offside.</summary>
        public bool CheckOffsideOnTouch(PlayerEntity toucher)
        {
            if (pendingOffside == null || toucher == null) return false;
            if (toucher != pendingOffside) return false;
            PlayerEntity off = pendingOffside;
            pendingOffside = null;
            if (engine != null && engine.commentary != null) engine.commentary.OnOffside(off);
            MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.team[off.teamIndex].offsides++;
            FreeKick(1 - off.teamIndex, off.transform.position);
            return true;
        }

        // ==================================================================
        //  TAKERS
        // ==================================================================
        private PlayerEntity PickTaker(int team, int preferRole)
        {
            TeamController tc = GameRoot.I != null ? GameRoot.I.teams[team] : null;
            return tc != null ? tc.goalkeeper : null;
        }

        private PlayerEntity PickTakerNear(int team, Vector3 where, float searchRadius)
        {
            TeamController tc = GameRoot.I != null ? GameRoot.I.teams[team] : null;
            if (tc == null) return null;
            PlayerEntity best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < tc.players.Count; i++)
            {
                PlayerEntity p = tc.players[i];
                if (p == null || p == tc.goalkeeper || p.IsDown) continue;
                float d = MathX.Dist2D(p.transform.position, where);
                // wide players take throw-ins and corners
                float d2 = d - (p.attributes.role == Role.LB || p.attributes.role == Role.RB ||
                                p.attributes.role == Role.LW || p.attributes.role == Role.RW ? searchRadius : 0f);
                if (d2 < bestD) { bestD = d2; best = p; }
            }
            return best;
        }

        private PlayerEntity PickBestPenaltyTaker(int team)
        {
            TeamController tc = GameRoot.I != null ? GameRoot.I.teams[team] : null;
            if (tc == null) return null;
            PlayerEntity best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < tc.players.Count; i++)
            {
                PlayerEntity p = tc.players[i];
                if (p == null || p.IsDown) continue;
                float score = p.Attributes.finishing * 0.6f + p.Attributes.composure * 0.6f + p.Attributes.longShots * 0.2f;
                if (p.IsGoalkeeper) score -= 30f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        /// <summary>Executes the restart once the timer is over.</summary>
        public void TakeRestart()
        {
            BallController ball = BallController.I;
            if (ball == null) return;

            if (taker == null) taker = PickTakerNear(restartTeam, restartPosition, 5f);

            switch (restart)
            {
                case RestartType.KickOff:
                case RestartType.FreeKick:
                case RestartType.GoalKick:
                    {
                        if (taker == null) { ball.Release(Vector3.zero); break; }
                        MoveTakerToBall();
                        Vector3 target = engine != null ? engine.BestForwardTarget(restartTeam, restartPosition) : new Vector3(0f, 0f, Random.Range(-15f, 15f));
                        bool lofted = restart == RestartType.GoalKick || restart == RestartType.KickOff;
                        float speed = restart == RestartType.GoalKick ? 26f : restart == RestartType.KickOff ? 14f : 18f;
                        ball.Release(Vector3.zero);
                        KickSystem.RestartKick(taker, target, lofted, speed);
                        break;
                    }
                case RestartType.Corner:
                    {
                        if (taker == null) { ball.Release(Vector3.zero); break; }
                        MoveTakerToBall();
                        ball.Release(Vector3.zero);
                        CrossSystem.Corner(taker, restartPosition.z < 0f);
                        break;
                    }
                case RestartType.ThrowIn:
                    {
                        if (taker == null) { ball.Release(Vector3.zero); break; }
                        MoveTakerToBall();
                        Vector3 target = engine != null ? engine.BestForwardTarget(restartTeam, restartPosition) : new Vector3(restartPosition.x, 0f, restartPosition.z - Mathf.Sign(restartPosition.z) * 8f);
                        ball.Release(Vector3.zero);
                        Vector3 dir = (target - ball.transform.position);
                        float dist = dir.magnitude;
                        Vector3 v = dir.normalized * Mathf.Clamp(dist * 0.85f, 7f, 16f);
                        v.y += dist * 0.18f;
                        ball.Kick(v, Vector3.zero, taker, KickIntent.ThrowIn, null);
                        if (taker.rig != null) taker.rig.TriggerKick(0.5f, false);
                        break;
                    }
                case RestartType.Penalty:
                    {
                        if (taker == null) { ball.Release(Vector3.zero); break; }
                        MoveTakerToBall();
                        ball.Release(Vector3.zero);
                        Vector3 goal = Pitch.AttackGoal(restartTeam);
                        Vector3 aim = new Vector3(goal.x, Random.Range(0.5f, 2.0f), Random.Range(-3.2f, 3.2f));
                        KickSystem.Shoot(taker, aim, 0.8f);
                        break;
                    }
                default:
                    ball.Release(Vector3.zero);
                    break;
            }

            restart = RestartType.None;
            if (engine != null) engine.OnRestartTaken();
        }

        private void MoveTakerToBall()
        {
            if (taker == null) return;
            BallController ball = BallController.I;
            if (ball == null) return;
            Vector3 ballPos = ball.transform.position;
            Vector3 side = MathX.Flat(ballPos - Pitch.AttackGoal(restartTeam)).normalized;
            Vector3 stand = ballPos + side * 0.8f;
            taker.motor.ResetTo(new Vector3(stand.x, 0f, stand.z), -side);
        }

        public void ResetForNewHalf()
        {
            yellowCards.Clear();
            redCards.Clear();
            pendingOffside = null;
            restart = RestartType.None;
        }
    }
}
