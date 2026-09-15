// -----------------------------------------------------------------------------
//  PlayerInputController.cs — the human player.  It uses exactly the same
//  actions as the AI (KickSystem / CrossSystem / DribbleSystem), so what you see
//  the AI do you can do yourself, with the same physics and the same error model.
//
//  Keys
//    W A S D / arrows  move (relative to the camera)
//    Shift             sprint
//    Space             pass (through ball if a runner is available)
//    E                 shoot
//    C                 cross / lob
//    F                 tackle (when you are not the one with the ball)
//    Q / Tab           switch to the player closest to the ball
//    V                 change camera, X slow motion, F1 debug info, Esc pause
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.AI;
using FootballLife.Util;
using FootballLife.UI;

namespace FootballLife.Match
{
    public class PlayerInputController : MonoBehaviour
    {
        public PlayerEntity controlled;
        public MatchCamera cam;
        public bool autoSwitch = true;

        private float switchCooldown;
        private GameTuning T { get { return GameTuning.I; } }

        private void Start()
        {
            if (cam == null) cam = Object.FindObjectOfType<MatchCamera>();
        }

        private void Update()
        {
            if (MatchEngine.I == null) return;
            if (MatchEngine.I.state == MatchState.FullTime || MatchEngine.I.state == MatchState.HalfTime) return;

            if (controlled == null) PickNearestToBall();

            // ---- automatic player switching when we do not have the ball ------
            if (switchCooldown > 0f) switchCooldown -= Time.deltaTime;
            GameRoot root = GameRoot.I;
            if (root != null && autoSwitch && MatchEngine.I.state == MatchState.Playing)
            {
                BallController ball = BallController.I;
                bool weHaveIt = ball != null && ball.owner != null && ball.owner.isHuman;
                if (!weHaveIt && switchCooldown <= 0f)
                {
                    PlayerEntity nearest = NearestTeammateToBall();
                    if (nearest != null && nearest != controlled &&
                        (ball == null || ball.owner == null || ball.owner.teamIndex != controlled.teamIndex))
                    {
                        controlled = nearest;
                        root.humanPlayer = nearest;
                        switchCooldown = 0.6f;
                    }
                }
            }

            if (Inp.SwitchPressed)
            {
                SwitchToNearest();
                switchCooldown = 0.5f;
            }

            if (controlled == null) return;

            // ---- movement ------------------------------------------------------
            Vector3 move = CameraRelativeMove();
            BallController b = BallController.I;
            bool hasBall = b != null && b.owner == controlled;

            if (MatchEngine.I.IsSetPiece && MatchEngine.I.rules.taker != controlled)
            {
                controlled.StandStill();
            }
            else
            {
                float intensity = 0f;
                if (move.sqrMagnitude > 0.01f)
                {
                    intensity = Inp.Sprint ? 1f : 0.72f;
                    controlled.MoveDirection(move, intensity);
                }
                else
                {
                    controlled.MoveDirection(Vector3.zero, 0f);
                    // keep facing the ball (or the goal) when standing still
                    if (b != null) controlled.LookAt(b.transform.position);
                }
                if (b != null) controlled.carryDirection = move.sqrMagnitude > 0.01f ? move.normalized : controlled.Facing;
            }

            // ---- actions --------------------------------------------------------
            if (hasBall)
            {
                if (Inp.ShootPressed) Shoot();
                else if (Inp.CrossPressed) CrossOrLob();
                else if (Inp.PassPressed) Pass();
            }
            else
            {
                if (Inp.TacklePressed) Tackle();
                if (Inp.PassPressed) TryControlBall();
            }
        }

        private Vector3 CameraRelativeMove()
        {
            float h = Inp.Horizontal;
            float v = Inp.Vertical;
            if (Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f) return Vector3.zero;

            Camera c = Camera.main;
            if (c == null || cam == null || cam.mode == MatchCamera.Mode.Broadcast)
            {
                // broadcast view: the pitch axes are fixed
                return new Vector3(v, 0f, -h).normalized;
            }
            Vector3 fwd = MathX.Flat(c.transform.forward).normalized;
            Vector3 right = MathX.Flat(c.transform.right).normalized;
            Vector3 dir = fwd * v + right * h;
            return dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.zero;
        }

        // ------------------------------------------------------------------
        private void Pass()
        {
            BallController ball = BallController.I;
            if (ball == null || controlled == null) return;

            // a team mate making a run gets a through ball, otherwise the best option
            PlayerEntity runner = null;
            float bestRun = float.MinValue;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == controlled || m.teamIndex != controlled.teamIndex) continue;
                if (m.brain == null) continue;
                if (m.brain.boxRunTimer <= 0f && m.brain.runCooldown <= 0f) continue;
                float d = MathX.Dist2D(controlled.transform.position, m.transform.position);
                if (d < 6f || d > 40f) continue;
                float score = Pitch.AttackProgress(m.transform.position, controlled.teamIndex) * 10f - d * 0.1f;
                if (score > bestRun) { bestRun = score; runner = m; }
            }

            if (runner != null)
            {
                Vector3 point = runner.brain.runTargetPoint != Vector3.zero ? runner.brain.runTargetPoint : runner.transform.position;
                KickSystem.PassToPoint(controlled, point, PassType.ThroughBall, runner);
                GameRoot.I.hud.PulseAction(Loc.T("پاس عمقی", "Through ball"));
            }
            else if (KickSystem.PassToBestOption(controlled))
            {
                GameRoot.I.hud.PulseAction(Loc.T("پاس", "Pass"));
            }
        }

        private void Shoot()
        {
            BallController ball = BallController.I;
            if (ball == null || controlled == null) return;
            Vector3 goal = Pitch.AttackGoal(controlled.teamIndex);
            float dist = MathX.Dist2D(ball.transform.position, goal);
            TeamController opp = GameRoot.I.OpponentOf(controlled.team);
            float gkZ = opp != null && opp.goalkeeper != null ? opp.goalkeeper.transform.position.z : 0f;
            float side = gkZ > 0f ? -1f : 1f;
            Vector3 aim = new Vector3(goal.x, Random.Range(0.5f, 1.9f), side * Random.Range(1.5f, 3.3f));
            float power = Mathf.Clamp01(MathX.Remap01(dist, 6f, 26f) * 0.7f + 0.35f);
            KickSystem.Shoot(controlled, aim, power);
            GameRoot.I.hud.PulseAction(Loc.T("شوت", "Shoot"));
        }

        private void CrossOrLob()
        {
            BallController ball = BallController.I;
            if (ball == null || controlled == null) return;
            if (CrossSystem.InCrossZone(controlled))
            {
                PlayerEntity target;
                Vector3 point;
                bool lofted;
                if (CrossSystem.FindTarget(controlled, out target, out point, out lofted))
                    CrossSystem.Execute(controlled, target, lofted);
                else CrossSystem.Execute(controlled, null, true);
                GameRoot.I.hud.PulseAction(Loc.T("سانتر", "Cross"));
            }
            else
            {
                // a lobbed pass forward
                Vector3 goal = Pitch.AttackGoal(controlled.teamIndex);
                Vector3 dir = MathX.Flat(goal - controlled.transform.position).normalized;
                Vector3 point = controlled.transform.position + dir * 22f;
                KickSystem.PassToPoint(controlled, point, PassType.Lofted, null, 22f);
                GameRoot.I.hud.PulseAction(Loc.T("پاس بلند", "Lob pass"));
            }
        }

        private void Tackle()
        {
            BallController ball = BallController.I;
            if (ball == null || controlled == null) return;
            PlayerEntity carrier = ball.owner;
            float d = controlled.DistanceToBall;

            if (carrier != null && carrier.teamIndex != controlled.teamIndex && d < 2.6f)
            {
                if (d < 1.4f) TackleSystem.AttemptStanding(controlled, carrier, ball);
                else TackleSystem.AttemptSlide(controlled, carrier, ball);
                controlled.TackleCooldown = 0.8f;
            }
            else if (carrier == null && d < 1.6f)
            {
                TryControlBall();
            }
        }

        private void TryControlBall()
        {
            BallController ball = BallController.I;
            if (ball == null || controlled == null) return;
            if (ball.owner != null) return;
            if (controlled.DistanceToBall < 1.6f && ball.Height < 1.3f)
            {
                ball.SetOwner(controlled);
                ball.RegisterTouch(controlled);
            }
        }

        // ------------------------------------------------------------------
        public void PickNearestToBall()
        {
            PlayerEntity p = NearestTeammateToBall();
            if (p != null)
            {
                controlled = p;
                if (GameRoot.I != null) GameRoot.I.humanPlayer = p;
            }
        }

        private void SwitchToNearest()
        {
            PlayerEntity p = NearestTeammateToBall();
            if (p != null)
            {
                controlled = p;
                if (GameRoot.I != null) GameRoot.I.humanPlayer = p;
            }
        }

        private PlayerEntity NearestTeammateToBall()
        {
            BallController ball = BallController.I;
            if (ball == null || GameRoot.I == null || GameRoot.I.humanPlayer == null) return null;
            TeamController myTeam = GameRoot.I.TeamOf(GameRoot.I.humanPlayer);
            if (myTeam == null) return null;

            PlayerEntity best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < myTeam.players.Count; i++)
            {
                PlayerEntity p = myTeam.players[i];
                if (p == null || p.IsDown) continue;
                float d = MathX.Dist2D(p.transform.position, ball.transform.position);
                // prefer outfield players unless the keeper really is the closest
                if (p.IsGoalkeeper) d += 4f;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }
    }
}
