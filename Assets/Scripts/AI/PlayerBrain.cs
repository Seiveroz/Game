// -----------------------------------------------------------------------------
//  PlayerBrain.cs — the per player decision making (STEPS 17 + 18 + 22 of the
//  roadmap: AI players, AI movement and the interactive match decisions).
//
//  TWO completely different modes:
//
//   1) WITH THE BALL — the brain scores every option every 0.08 s and picks the
//      best one:
//        SHOOT      value = expected goals * finishing quality * tactic weight
//        PASS       value = lane safety * progress gained * receiver quality
//        THROUGH    value = space behind the line * receiver pace
//        CROSS      value = CrossSystem appeal * box runners * tactic weight
//        DRIBBLE    value = space in front * flair * tactic weight
//        SHIELD     value = pressure * strength  (protect the ball, wait for help)
//        CLEAR      value = danger close to own goal * pressure
//      All of that is multiplied by the player's attributes, his stamina and the
//      team's TacticsData, so a technical playmaker in a possession team really
//      does play short, while a counter attacking team launches it forward.
//
//   2) WITHOUT THE BALL — the brain may ONLY do what TeamController allows:
//        * chase permit  -> press the ball / attack the loose ball
//        * cover role    -> drop behind the presser
//        * marking duty  -> mark the assigned opponent, goal side
//        * otherwise     -> hold the tactical shape, offer a passing option,
//                           make timed runs in behind, attack crosses as a box
//                           runner, or hold the defensive line.
//      This is what makes the team look organised instead of ball chasing.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.Match;
using FootballLife.Util;

namespace FootballLife.AI
{
    public class PlayerBrain : MonoBehaviour
    {
        public PlayerEntity entity;

        [Header("وضعیت تصمیم‌گیری")]
        public float thinkTimer;
        public string decisionLabel = "-";
        public float boxRunTimer;
        public float runCooldown;
        public float pressCommitTimer;
        public bool shielding;
        public Vector3 runTargetPoint;
        public bool attackingBall;

        private BallController ball;
        private float decisionBlend;      // small memory so he does not flip decisions every frame

        private GameTuning T { get { return GameTuning.I; } }

        public void Initialise(PlayerEntity owner)
        {
            entity = owner;
            ball = BallController.I;
        }

        private void Update()
        {
            if (entity == null || entity.isHuman) return;
            float dt = Time.deltaTime;
            if (boxRunTimer > 0f) boxRunTimer -= dt;
            if (runCooldown > 0f) runCooldown -= dt;
            if (pressCommitTimer > 0f) pressCommitTimer -= dt;
            if (decisionBlend > 0f) decisionBlend -= dt;
            Think(dt);
        }

        public void OnKnocked()
        {
            decisionLabel = "زمین‌خورده / knocked down";
            pressCommitTimer = 0f;
            entity.carryDirection = Vector3.zero;
        }

        // ==================================================================
        //  MAIN THINK
        // ==================================================================
        private void Think(float dt)
        {
            ball = BallController.I;
            MatchEngine me = MatchEngine.I;
            if (ball == null || entity.team == null) return;

            // during a restart only the taker (or the set piece routine) may move
            if (me != null && me.IsSetPiece)
            {
                entity.StandStill();
                entity.carryDirection = entity.Facing;
                return;
            }

            // ---- first touch -------------------------------------------------
            // A ball that has just been received has to be brought under control
            // before anything else happens.  This single rule is what makes the
            // football look like football instead of a pinball machine.
            if (entity.commitTimer > 0f) entity.commitTimer -= dt;
            if (entity.controlTimer > 0f)
            {
                entity.controlTimer -= dt;
                decisionLabel = "FIRST TOUCH";
                PlayerEntity marker = NearestOpponent(entity.Position);
                if (marker != null && MathX.Dist2D(marker.Position, entity.Position) < 4f)
                    entity.carryDirection = MathX.Flat(entity.Position - marker.Position).normalized;   // shield it
                else if (entity.carryDirection.sqrMagnitude < 0.01f)
                    entity.carryDirection = entity.Facing;
                return;
            }

            // ---- commitment ---------------------------------------------------
            // A dribble is an action a player carries out, not a coin toss he
            // repeats ten times a second: once he has decided to run with the ball
            // he keeps going until the situation changes or he is closed down.
            if (entity.commitTimer > 0f)
            {
                float press0 = KickSystem.PressureOn(entity);
                if (entity.commitChoice == 1 && press0 <= 0.72f)
                {
                    decisionLabel = "DRIBBLE (carry)";
                    return;
                }
                if (entity.commitChoice == 2 && press0 >= 0.45f)
                {
                    decisionLabel = "HOLD";
                    return;
                }
                entity.commitTimer = 0f; entity.commitChoice = 0;
            }

            thinkTimer -= dt;
            if (thinkTimer > 0f) return;
            // reaction time: smarter players react quicker, sprinkling the ticks
            float react = T != null ? T.ai.reactionTime : 0.28f;
            thinkTimer = (T != null ? T.ai.thinkInterval : 0.08f) + react * (1f - entity.Attributes.ReactionSpeed) + Random.value * 0.04f;

            if (ball.owner == entity) OnBallDecision();
            else OffBallDecision();
        }

        // ==================================================================
        //  1. WITH THE BALL
        // ==================================================================
        private void OnBallDecision()
        {
            Vector3 myPos = entity.transform.position;
            Vector3 ballPos = ball.transform.position;
            float pressure = KickSystem.PressureOn(entity);
            TacticsData tac = entity.team.tactics;
            AiTuning ai = T != null ? T.ai : new AiTuning();

            // ---------- gather the situation --------------------------------
            Vector3 goal = Pitch.AttackGoal(entity.teamIndex);
            float distGoal = MathX.Dist2D(ballPos, goal);
            float shotAngle = KickSystem.ShotAngle(ballPos, entity.teamIndex);
            float attackProgress = Pitch.AttackProgress(myPos, entity.teamIndex);

            float shootScore = -1f;
            if (distGoal < (T != null ? T.shot.maxDistance : 30f) && shotAngle > 13f)
            {
                float xg = KickSystem.ExpectedGoals(ballPos, entity.teamIndex, pressure);
                shootScore = xg * 6.5f * (0.5f + entity.Attributes.ShotQuality)
                           * (tac != null ? Mathf.Lerp(0.7f, 1.35f, tac.shotRange) : 1f)
                           * (ai.shootBias);
                if (distGoal < 12f) shootScore *= 1.35f;
                if (pressure > 0.55f) shootScore *= 0.85f;
            }

            // ---------- passes ------------------------------------------------
            PlayerEntity bestPass = null;
            float bestPassScore = -1f;
            bool bestPassIsThrough = false;
            PlayerEntity bestThrough = null;
            Vector3 bestThroughPoint = Vector3.zero;
            float bestThroughScore = -1f;

            var all = PlayerEntity.All;
            float maxPass = T != null ? T.pass.maxDistance : 45f;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == entity || m.teamIndex != entity.teamIndex) continue;
                float d = MathX.Dist2D(myPos, m.transform.position);
                if (d < 2.0f || d > maxPass) continue;
                if (m.IsGoalkeeper && attackProgress > 0.45f) continue;      // no back pass to the keeper in the final third

                float risk;
                float lane = PassLaneScore(entity, m, out risk);
                if (lane <= 0f) continue;

                float progressGain = Pitch.AttackProgress(m.transform.position, entity.teamIndex) - attackProgress;
                float receiverQuality = m.Attributes.ControlQuality * 0.6f + m.Attributes.positioning / 99f * 0.4f;
                float space = CrossSystem.NearestOpponentDistance(m, 12f);
                float score = lane * 1.6f
                            + progressGain * 3.4f
                            + receiverQuality * 1.1f
                            + MathX.Remap01(space, 1f, 8f) * 0.8f
                            - d * 0.05f;
                // the tactic's risk tolerance decides how much a dangerous pass is worth
                score -= risk * (tac != null ? Mathf.Lerp(2.6f, 0.9f, tac.risk) : 1.6f);
                if (score > bestPassScore) { bestPassScore = score; bestPass = m; }

                // ---------- through ball: pass into the space behind the line ----
                if (progressGain > -0.02f)
                {
                    Vector3 spacePoint = SpaceBehindDefence(m);
                    if (spacePoint != Vector3.zero)
                    {
                        float spaceDist = MathX.Dist2D(m.transform.position, spacePoint);
                        if (spaceDist > 4f && spaceDist < 32f)
                        {
                            float runSpeed = m.Attributes.pace / 99f;
                            float throughRisk = risk * 1.15f;
                            float tScore = 2.2f + runSpeed * 2.2f
                                         + Pitch.AttackProgress(spacePoint, entity.teamIndex) * 2.4f
                                         - throughRisk * (tac != null ? Mathf.Lerp(3.2f, 1.0f, tac.risk) : 2f)
                                         + (tac != null ? tac.directness * 1.4f : 0.5f);
                            // the passer must have the vision to see it
                            tScore *= Mathf.Lerp(0.35f, 1.25f, entity.Attributes.vision / 99f);
                            if (tScore > bestThroughScore) { bestThroughScore = tScore; bestThrough = m; bestThroughPoint = spacePoint; if (tScore > bestPassScore) bestPassIsThrough = true; }
                        }
                    }
                }
            }

            // ---------- cross ------------------------------------------------
            float crossScore = -1f;
            if (CrossSystem.InCrossZone(entity))
            {
                float appeal = CrossSystem.CrossAppeal(entity);
                if (appeal > 0.15f || KickSystem.PressureOn(entity) > 0.6f)
                    crossScore = appeal * 3.4f * (tac != null ? Mathf.Lerp(0.6f, 1.5f, tac.crossTendency) : 1f) * ai.crossBias;
            }

            // ---------- dribble ----------------------------------------------
            float dribbleScore = -1f;
            Vector3 dribbleDir = Vector3.zero;
            {
                float ds;
                Vector3 dir = DribbleSystem.BestDribbleDirection(entity, out ds);
                float nearest;
                int blocked;
                DribbleSystem.SpaceAhead(entity, dir, 14f, out nearest, out blocked);
                dribbleScore = ds * 1.25f * (tac != null ? Mathf.Lerp(0.6f, 1.5f, tac.dribbleTendency) : 1f) * ai.dribbleBias;
                dribbleScore -= pressure * 1.5f;
                if (attackProgress > 0.66f) dribbleScore += 0.5f;
                dribbleDir = dir;
            }

            // ---------- shield / hold ------------------------------------------
            float holdScore = 0.55f * ai.holdBias;
            if (pressure > 0.5f) holdScore += 1.1f;                     // under pressure, keep it
            if (attackProgress > 0.8f && pressure > 0.6f) holdScore += 0.6f;
            if (entity.IsGoalkeeper) holdScore = 0f;

            // ---------- clearance (defenders in danger) --------------------------
            float clearScore = -1f;
            if (attackProgress < 0.28f && pressure > 0.6f)
                clearScore = 1.6f + pressure * 1.8f + (entity.attributes.role == Role.CB ? 0.8f : 0f);

            // ---------- pick an action -------------------------------------------
            // Every option is scored, then one is drawn at random *weighted by its
            // score* and by a context multiplier.  Two consequences that matter:
            //   * the AI is varied - the same picture is sometimes passed, sometimes
            //     carried, sometimes played long, instead of one rule swallowing
            //     every other option (the old "everybody only passes" problem);
            //   * the *mix* stays football-like, because the multipliers say what is
            //     sensible where: clear in your own box, cross from the wide final
            //     third, shoot in the box.
            string[] names = { "SHOOT", "PASS", "THROUGH", "CROSS", "DRIBBLE", "HOLD", "CLEAR" };
            float[] scores = { shootScore, bestPassScore, bestThrough != null ? bestThroughScore : -1f,
                               crossScore, dribbleScore, holdScore, clearScore };
            float[] mult = { 1f, 1.5f, 1f, 1f, 1f, 0.55f, 0.4f };

            float crossZone = CrossSystem.InCrossZone(entity) ? 1f : 0f;
            if (attackProgress < 0.3f) { mult[6] = 2.6f; mult[4] = 0.5f; mult[2] = 0.45f; mult[0] = 0f; }
            if (attackProgress > 0.6f) { mult[0] = 2.0f; mult[6] = 0f; mult[4] = 0.9f; }
            if (attackProgress > 0.75f) { mult[0] = 2.2f; mult[2] = 1.3f; }
            if (crossZone > 0f) mult[3] = 2.6f;
            if (distGoal < 25f) { mult[0] = 4f; mult[3] = 1.4f; }
            if (Pitch.InsidePenaltyArea(ballPos, 1 - entity.teamIndex)) { mult[0] = 6f; mult[4] = 0.35f; mult[6] = 0f; }
            if (pressure > 0.6f) { mult[5] = 0.5f; mult[1] = 1.5f; }

            float total = 0f;
            for (int i = 0; i < scores.Length; i++)
            {
                if (i == 2 && bestThrough == null) continue;
                total += Mathf.Max(0f, scores[i] + 1.05f) * mult[i];
            }
            string choice = "HOLD";
            float best = holdScore;
            if (total > 0.0001f)
            {
                float roll = Random.value * total;
                for (int i = 0; i < scores.Length; i++)
                {
                    if (i == 2 && bestThrough == null) continue;
                    roll -= Mathf.Max(0f, scores[i] + 1.05f) * mult[i];
                    if (roll <= 0f) { choice = names[i]; best = scores[i]; break; }
                }
            }
            if (choice == "THROUGH" && bestThrough == null) choice = bestPass != null ? "PASS" : "HOLD";

            decisionLabel = choice + " (" + best.ToString("0.0") + ")";

            switch (choice)
            {
                case "SHOOT":
                    {
                        Vector3 aim = AimAtGoal(ballPos);
                        float power = Mathf.Clamp01(Mathf.Lerp(0.55f, 1f, MathX.Remap01(distGoal, 6f, 26f)) * (0.75f + 0.3f * entity.Attributes.ShotQuality));
                        KickSystem.Shoot(entity, aim, power);
                        entity.carryDirection = MathX.Flat(aim - ballPos).normalized;
                        break;
                    }
                case "CROSS":
                    {
                        PlayerEntity target;
                        Vector3 point;
                        bool lofted;
                        if (CrossSystem.FindTarget(entity, out target, out point, out lofted))
                            CrossSystem.Execute(entity, target, lofted);
                        else
                            CrossSystem.Execute(entity, null, true);
                        break;
                    }
                case "THROUGH":
                    {
                        if (bestThrough != null)
                        {
                            KickSystem.PassToPoint(entity, bestThroughPoint, PassType.ThroughBall, bestThrough);
                            // tell the receiver to run for it
                            if (bestThrough.brain != null) { bestThrough.brain.runTargetPoint = bestThroughPoint; bestThrough.brain.boxRunTimer = 1.6f; }
                        }
                        else if (bestPass != null) KickSystem.Pass(entity, bestPass, PassType.Short);
                        break;
                    }
                case "PASS":
                    {
                        if (bestPass != null)
                        {
                            float d = MathX.Dist2D(myPos, bestPass.transform.position);
                            PassType type = d > 30f ? PassType.Long : PassType.Short;
                            if (tac != null && tac.directness > 0.7f && d > 18f) type = PassType.Lofted;
                            KickSystem.Pass(entity, bestPass, type);
                            if (bestPass.brain != null) bestPass.brain.attackingBall = true;
                        }
                        break;
                    }
                case "CLEAR":
                    {
                        Vector3 upfield = MathX.Flat(Vector3.Lerp(myPos, Pitch.AttackGoal(entity.teamIndex), 0.4f) - myPos).normalized;
                        upfield = Quaternion.AngleAxis(Random.Range(-25f, 25f), Vector3.up) * upfield;
                        KickSystem.Clear(entity, upfield, 1f);
                        break;
                    }
                case "DRIBBLE":
                    {
                        entity.carryDirection = dribbleDir;
                        entity.commitTimer = Random.Range(0.7f, 1.5f);
                        entity.commitChoice = 1;

                        // ---- beating a man ------------------------------------
                        // If a defender is sitting in front of the run, do not walk
                        // into him: push the ball past him on the outside and go.
                        PlayerEntity blocker = NearestOpponent(entity.Position + dribbleDir * 4f);
                        if (blocker != null && outfieldNearby(blocker, dribbleDir))
                        {
                            Vector3 side = Vector3.Cross(Vector3.up, dribbleDir).normalized;
                            if (Random.value < 0.5f) side = -side;
                            Vector3 beat = (dribbleDir * 0.55f + side * 0.85f).normalized;
                            float nearestOpp;
                            int blocked2;
                            float room = DribbleSystem.SpaceAhead(entity, beat, 12f, out nearestOpp, out blocked2);
                            if (blocked2 == 0 && room > 0.35f)
                            {
                                DribbleSystem.KnockOn(entity, beat, Mathf.Clamp(4.5f + entity.Attributes.ControlQuality * 3f, 4.5f, 8.5f));
                                entity.carryDirection = beat;
                                decisionLabel = "DRIBBLE (beat)";
                            }
                        }
                        // if the space ahead is huge and he is quick, knock it and run
                        float nearest;
                        int blocked;
                        DribbleSystem.SpaceAhead(entity, dribbleDir, 14f, out nearest, out blocked);
                        if (blocked == 0 && nearest > 9f && entity.Attributes.pace > 70)
                        {
                            DribbleSystem.KnockOn(entity, dribbleDir, Mathf.Clamp(nearest * 0.45f, 4f, 9f));
                        }
                        break;
                    }
                default: // HOLD
                    {
                        // shield: put the body between the ball and the closest opponent
                        PlayerEntity nearestOpp = NearestOpponent(myPos);
                        Vector3 away = nearestOpp != null
                            ? MathX.Flat(myPos - nearestOpp.transform.position).normalized
                            : MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - myPos).normalized;
                        // slow down and keep the ball on the safe side
                        entity.carryDirection = Vector3.Lerp(entity.Facing, away, 0.45f).normalized;
                        entity.MoveDirection(away * 0.4f + entity.Facing * 0.6f, 0.5f);
                        break;
                    }
            }
        }

        /// <summary>Pick the corner of the goal to aim at (away from the keeper).</summary>
        /// <summary>Is this defender close enough and in front of the run to block it?</summary>
        private bool outfieldNearby(PlayerEntity defender, Vector3 dir)
        {
            if (defender == null || defender.IsGoalkeeper) return false;
            Vector3 rel = MathX.Flat(defender.Position - entity.Position);
            float d = rel.magnitude;
            if (d < 1.4f || d > 7.5f) return false;
            return Vector3.Dot(rel / Mathf.Max(0.01f, d), dir) > 0.4f;
        }

        private Vector3 AimAtGoal(Vector3 ballPos)
        {
            Vector3 goal = Pitch.AttackGoal(entity.teamIndex);
            PlayerEntity gk = entity.team != null ? entity.team.keeper != null ? entity.team.keeper.entity : null : null;
            TeamController opp = GameRoot.I != null ? GameRoot.I.OpponentOf(entity.team) : null;
            gk = opp != null ? opp.goalkeeper : gk;

            float gkZ = gk != null ? gk.transform.position.z : 0f;
            float side = gkZ > 0f ? -1f : 1f;
            side *= Random.value < 0.25f ? -1f : 1f;
            float aimZ = side * Mathf.Lerp(1.2f, 3.2f, Random.value);
            float aimY = Mathf.Lerp(0.4f, Pitch.GoalHeight * 0.85f, Random.value * 0.7f);
            return new Vector3(goal.x, aimY, aimZ);
        }

        /// <summary>Where a through ball should be played for this receiver.</summary>
        private Vector3 SpaceBehindDefence(PlayerEntity receiver)
        {
            TeamController opp = GameRoot.I != null ? GameRoot.I.OpponentOf(entity.team) : null;
            if (opp == null) return Vector3.zero;

            Vector3 goal = Pitch.AttackGoal(entity.teamIndex);
            Vector3 dirToGoal = MathX.Flat(goal - receiver.transform.position).normalized;
            if (dirToGoal.sqrMagnitude < 0.01f) return Vector3.zero;

            // candidate points at 6..26 metres in front of the receiver
            float bestScore = float.MinValue;
            Vector3 best = Vector3.zero;
            for (float d = 6f; d <= 26f; d += 4f)
            {
                Vector3 p = receiver.transform.position + dirToGoal * d;
                if (Mathf.Abs(p.z) > Pitch.HalfWidth - 1f) continue;
                if (Mathf.Abs(p.x) > Pitch.HalfLength - 1f) continue;
                if (Pitch.AttackProgress(p, entity.teamIndex) < Pitch.AttackProgress(receiver.transform.position, entity.teamIndex)) continue;

                float nearest = 30f;
                var all = PlayerEntity.All;
                for (int i = 0; i < all.Count; i++)
                {
                    PlayerEntity o = all[i];
                    if (o == null || o.teamIndex == entity.teamIndex) continue;
                    float dd = MathX.Dist2D(o.transform.position, p);
                    if (dd < nearest) nearest = dd;
                }
                float runGap = MathX.Dist2D(receiver.transform.position, p) / Mathf.Max(1f, receiver.Attributes.SprintSpeed);
                float score = nearest * 1.4f + Pitch.AttackProgress(p, entity.teamIndex) * 8f - runGap * 2.2f;
                // do not play him into a hopeless offside position
                if (opp != null && IsOffsideAt(p, entity.team)) score -= 14f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return bestScore > 6f ? best : Vector3.zero;
        }

        private bool IsOffsideAt(Vector3 point, TeamController team)
        {
            if (team == null) return false;
            GameTuning t = T;
            if (t != null && !t.match.offside) return false;
            float dir = team.AttackDir;
            float limit = team.offsideLimitX - dir * (t != null ? t.match.offsideMargin : 0.35f);
            if (dir > 0f) return point.x > limit;
            return point.x < limit;
        }

        private PlayerEntity NearestOpponent(Vector3 from)
        {
            float best = float.MaxValue;
            PlayerEntity bestP = null;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || entity.team == null || o.teamIndex == entity.teamIndex) continue;
                float d = MathX.Dist2D(o.transform.position, from);
                if (d < best) { best = d; bestP = o; }
            }
            return bestP;
        }

        /// <summary>
        /// How good is the passing lane to this receiver?  Returns 0 when the lane is
        /// blocked and stores the risk (0 = safe, 1 = very dangerous) in 'risk'.
        /// </summary>
        public static float PassLaneScore(PlayerEntity passer, PlayerEntity receiver, out float risk)
        {
            risk = 0f;
            if (passer == null || receiver == null) return 0f;
            Vector3 a = passer.transform.position;
            Vector3 b = receiver.transform.position;
            Vector3 ab = b - a;
            float length = ab.magnitude;
            if (length < 1.5f) return 0f;
            Vector3 dir = ab / length;

            float worstBlocker = 0f;
            float nearestPressure = 20f;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == passer.teamIndex) continue;
                Vector3 rel = o.transform.position - a;
                rel.y = 0f;
                float along = Vector3.Dot(rel, dir);
                if (along < 0.5f || along > length - 0.5f) continue;
                Vector3 perp = rel - dir * along;
                float lateral = perp.magnitude;
                float laneWidth = 2.0f;
                if (lateral < laneWidth)
                {
                    // a defender standing in the lane; the closer to the middle, the worse
                    float block = (1f - lateral / laneWidth) * (1f - Mathf.Abs(along - length * 0.5f) / (length * 0.5f) * 0.3f);
                    // an interception expert makes the lane riskier
                    block *= Mathf.Lerp(0.7f, 1.35f, o.Attributes.positioning / 99f);
                    if (block > worstBlocker) worstBlocker = block;
                }
                if (along > length * 0.5f && lateral < 3f && lateral < nearestPressure) nearestPressure = lateral;
            }

            risk = Mathf.Clamp01(worstBlocker);
            float receiverSpace = MathX.Remap01(CrossSystem.NearestOpponentDistance(receiver, 12f), 1.5f, 9f);
            float lane = (1f - risk) * (0.55f + 0.45f * receiverSpace);
            // long passes are inherently harder
            lane *= Mathf.Lerp(1.1f, 0.55f, MathX.Remap01(length, 12f, 45f));
            if (length < 8f) lane *= 1.15f;
            return lane;
        }

        // ==================================================================
        //  2. WITHOUT THE BALL
        // ==================================================================
        private void OffBallDecision()
        {
            TeamController team = entity.team;
            Vector3 myPos = entity.transform.position;
            Vector3 ballPos = ball.transform.position;
            Vector3 ballSoon = ball.Predict(0.4f);

            GameTuning t = T;
            float baseIntensity = t != null ? t.ai.offBallSpeedRatio : 0.92f;

            // ---- 0. the keeper has his own brain ------------------------------
            if (entity.IsGoalkeeper) return;

            // ---- 1. aerial challenge: attack the ball with the head -------------
            if (entity.aerialChallengeTimer > 0f)
            {
                decisionLabel = "AERIAL";
                attackBallPosition(entity.aerialTargetPoint, 1f);
                return;
            }

            // ---- 2. a pass is coming to me ---------------------------------------
            bool ballComing = ball.intent == KickIntent.Pass || ball.intent == KickIntent.ThroughBall || ball.intent == KickIntent.Cross;
            if (ballComing && ball.lastKicker != null && ball.lastKicker.teamIndex == entity.teamIndex)
            {
                bool iAmTarget = ball.intendedReceiver == entity;
                float myDist = MathX.Dist2D(myPos, ballSoon);
                if (iAmTarget || (myDist < 8f && (team.firstChaser == entity || team.HasChasePermit(entity))))
                {
                    decisionLabel = iAmTarget ? "RECEIVE" : "COLLECT";
                    attackBallPosition(ballSoon, 1f);
                    return;
                }
            }

            // ---- 3. loose ball --------------------------------------------------
            if (team.phase == TeamController.Phase.LooseBall)
            {
                if (team.HasChasePermit(entity))
                {
                    decisionLabel = "CHASE LOOSE";
                    attackBallPosition(ballSoon, 1f);
                    return;
                }
                decisionLabel = "HOLD SHAPE";
                HoldShape(1.0f);
                return;
            }

            // ---- 4. out of possession -------------------------------------------
            if (!team.inPossession)
            {
                if (entity.isPresser)
                {
                    decisionLabel = "PRESS";
                    PressBall(ballSoon, ballPos);
                    return;
                }
                if (entity.isCover)
                {
                    decisionLabel = "COVER";
                    CoverPresser(ballSoon);
                    return;
                }
                if (entity.markTarget != null)
                {
                    decisionLabel = "MARK " + entity.markTarget.shirtNumber;
                    MarkOpponent(entity.markTarget);
                    return;
                }
                if (team.HasChasePermit(entity))
                {
                    decisionLabel = "PRESS";
                    PressBall(ballSoon, ballPos);
                    return;
                }
                decisionLabel = "HOLD LINE";
                HoldShape(0.85f);
                return;
            }

            // ---- 5. in possession: support, run, offer an option -------------------
            decisionLabel = "SUPPORT";
            SupportPlay(ballPos, ballSoon, baseIntensity);
        }

        // ------------------------------------------------------------------
        //  Off ball behaviours
        // ------------------------------------------------------------------
        private void attackBallPosition(Vector3 point, float intensity)
        {
            attackingBall = true;
            entity.MoveTo(point, intensity, 0.25f);
            entity.LookAt(point);
            entity.carryDirection = MathX.Flat(point - entity.transform.position).normalized;
        }

        private void PressBall(Vector3 ballSoon, Vector3 ballPos)
        {
            // press the ball itself if it is free, otherwise the man on the ball
            PlayerEntity carrier = ball.owner;
            Vector3 target = carrier != null ? carrier.transform.position : ballSoon;

            if (carrier != null)
            {
                // approach from the goal side so a tackle knocks the ball away from our goal
                Vector3 toGoal = MathX.Flat(Pitch.OwnGoal(entity.teamIndex) - carrier.transform.position).normalized;
                target = carrier.transform.position - toGoal * 0.75f;
                // cut the passing lane to the most dangerous option as well
                Vector3 vel = carrier.motor != null ? carrier.motor.velocity : Vector3.zero;
                target += MathX.Flat(vel) * 0.25f;
            }

            // never let the presser run past the ball
            entity.MoveTo(target, 1f, 0.35f);
            entity.LookAt(ballPos);
            entity.carryDirection = MathX.Flat(ballPos - entity.transform.position).normalized;
            pressCommitTimer = 0.5f;

            // small jockey: if he is already very close, do not overshoot the carrier
            float d = MathX.Dist2D(entity.transform.position, ballPos);
            if (d < 1.4f && carrier != null)
            {
                entity.MoveDirection(MathX.Flat(target - entity.transform.position), 0.4f);
            }
        }

        private void CoverPresser(Vector3 ballSoon)
        {
            // stand between the ball and our goal, a few metres behind the presser
            Vector3 ownGoal = Pitch.OwnGoal(entity.teamIndex);
            Vector3 toGoal = MathX.Flat(ownGoal - ballSoon).normalized;
            float depth = T != null ? T.defend.coverDepth : 4.5f;
            Vector3 target = ballSoon + toGoal * depth;
            // slide towards the middle to protect the passing lane
            target.z *= 0.7f;
            entity.MoveTo(target, 0.9f, 0.6f);
            entity.LookAt(ballSoon);
        }

        private void MarkOpponent(PlayerEntity target)
        {
            Vector3 ownGoal = Pitch.OwnGoal(entity.teamIndex);
            Vector3 toGoal = MathX.Flat(ownGoal - target.transform.position).normalized;
            Vector3 targetPos = target.transform.position + toGoal * 1.7f;
            // stay with his run but on the goal side
            Vector3 vel = target.motor != null ? target.motor.velocity : Vector3.zero;
            targetPos += MathX.Flat(vel) * 0.35f;

            float d = MathX.Dist2D(entity.transform.position, targetPos);
            entity.MoveTo(targetPos, d > 5f ? 0.95f : 0.7f, 0.5f);
            entity.LookAt(target.transform.position);
            entity.carryDirection = MathX.Flat(target.transform.position - entity.transform.position).normalized;
        }

        private void HoldShape(float intensity)
        {
            TeamController team = entity.team;
            FormationSlot slot = team.SlotOf(entity);
            Vector3 target = team.SlotWorldPosition(slot);
            if (slot == null) target = team.blockCentre;

            // shift a little towards the ball to be a passing option / to cover space
            Vector3 ballPos = ball.transform.position;
            float drift = team.inPossession ? 0.28f : 0.22f;
            if (slot != null)
            {
                if (slot.holdWidth > 0.6f) target.z = Mathf.Lerp(target.z, slot.z * Pitch.HalfWidth, 0.75f);
                else target.z = Mathf.Lerp(target.z, ballPos.z * 0.75f, (1f - slot.holdWidth) * drift * 2f);
            }

            // defenders hold the offside line while defending
            if (!team.inPossession && slot != null && (slot.role == Role.CB || slot.role == Role.LB || slot.role == Role.RB))
            {
                float dir = team.AttackDir;
                float line = team.defensiveLineX;
                target.x = dir > 0f ? Mathf.Max(target.x, line - 0.5f) : Mathf.Min(target.x, line + 0.5f);
            }

            // attackers must not stand in an offside position for ever
            if (team.inPossession)
            {
                float dir = team.AttackDir;
                float limit = team.offsideLimitX - dir * 0.6f;
                bool beyond = dir > 0f ? target.x > limit : target.x < limit;
                if (beyond) target.x = limit;
            }

            entity.MoveTo(target, intensity * 0.85f, 0.6f);
            entity.LookAt(ball.transform.position);
            if (!team.inPossession) entity.carryDirection = MathX.Flat(ballPos - entity.transform.position).normalized;
        }

        private void SupportPlay(Vector3 ballPos, Vector3 ballSoon, float baseIntensity)
        {
            TeamController team = entity.team;
            FormationSlot slot = team.SlotOf(entity);
            if (slot == null) { HoldShape(baseIntensity); return; }

            PlayerEntity carrier = ball.owner;
            float distToBall = MathX.Dist2D(entity.transform.position, ballPos);
            float attackProgress = Pitch.AttackProgress(ballPos, entity.teamIndex);
            float dir = team.AttackDir;

            // ---- A. a cross is coming: attack the box ------------------------------
            bool crossSituation = (ball.intent == KickIntent.Cross) ||
                                  (CrossSystem.InWideZone(ball.lastTouch != null ? ball.lastTouch : entity) && attackProgress > 0.6f && ball.owner != null);
            if (crossSituation && slot.boxRunner > 0.35f && boxRunTimer <= 0f && runCooldown <= 0f && attackProgress > 0.55f)
            {
                boxRunTimer = 2.4f;
                runCooldown = 4.5f;
                PlayerEntity target;
                Vector3 point;
                bool lofted;
                CrossSystem.FindTarget(carrier != null ? carrier : entity, out target, out point, out lofted);
                runTargetPoint = target != null ? point : new Vector3(Pitch.AttackGoal(entity.teamIndex).x - dir * 7f, 0f, Random.Range(-4f, 4f));
            }
            if (boxRunTimer > 0f && slot.boxRunner > 0.35f)
            {
                decisionLabel = "BOX RUN";
                attackBallPosition(runTargetPoint, 1f);
                return;
            }

            // ---- B. run in behind the defence --------------------------------------
            if (carrier != null && slot.attackingFreedom > 0.7f && boxRunTimer <= 0f && runCooldown <= 0f && attackProgress > 0.5f)
            {
                bool carrierHasTime = KickSystem.PressureOn(carrier) < 0.55f;
                bool facingForward = Vector3.Dot(carrier.Facing, MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - carrier.transform.position).normalized) > 0.2f;
                if (carrierHasTime && facingForward && Random.value < 0.35f)
                {
                    float myProgress = Pitch.AttackProgress(entity.transform.position, entity.teamIndex);
                    if (myProgress < 0.72f)
                    {
                        runCooldown = Mathf.Lerp(6f, 2.5f, entity.Attributes.workRate / 99f);
                        boxRunTimer = 2.8f;
                        Vector3 runDir = MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - entity.transform.position).normalized;
                        runTargetPoint = entity.transform.position + runDir * Random.Range(10f, 18f);
                        // never run offside
                        float limit = team.offsideLimitX - dir * 0.8f;
                        if (dir > 0f) runTargetPoint.x = Mathf.Min(runTargetPoint.x, limit);
                        else runTargetPoint.x = Mathf.Max(runTargetPoint.x, limit);
                    }
                }
            }
            if (boxRunTimer > 0f)
            {
                decisionLabel = "RUN BEHIND";
                attackBallPosition(runTargetPoint, 1f);
                return;
            }

            // ---- C. overlap on the flank --------------------------------------------
            if (slot.holdWidth > 0.6f && carrier != null && attackProgress > 0.45f && runCooldown <= 0f)
            {
                bool onMyFlank = Mathf.Sign(ballPos.z) == Mathf.Sign(slot.z < 0f ? -1f : 1f);
                if (onMyFlank && entity.transform.position.x * dir < ballPos.x * dir)
                {
                    float nd;
                    int blocked;
                    float space = DribbleSystem.SpaceAhead(entity, MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - entity.transform.position).normalized, 18f, out nd, out blocked);
                    if (space > 0.45f && blocked == 0)
                    {
                        decisionLabel = "OVERLAP";
                        Vector3 target = ballPos + MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - ballPos).normalized * 14f;
                        target.z = Mathf.Lerp(target.z, slot.z * Pitch.HalfWidth, 0.8f);
                        float limit = team.offsideLimitX - dir * 0.8f;
                        if (dir > 0f) target.x = Mathf.Min(target.x, limit); else target.x = Mathf.Max(target.x, limit);
                        entity.MoveTo(target, 1f, 0.8f);
                        entity.LookAt(ballPos);
                        entity.carryDirection = MathX.Flat(target - entity.transform.position).normalized;
                        runCooldown = 3.5f;
                        return;
                    }
                }
            }

            // ---- D. normal support: offer an angle, keep the shape -------------------
            Vector3 slotPos = team.SlotWorldPosition(slot);
            Vector3 support = slotPos;

            if (carrier != null && distToBall < (T != null ? T.ai.supportRadius : 22f))
            {
                // position on the opposite side of the ball so the pass is easy
                Vector3 toMe = MathX.Flat(entity.transform.position - ballPos).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toMe);
                Vector3 carrierToGoal = MathX.Flat(Pitch.AttackGoal(entity.teamIndex) - ballPos).normalized;
                float sideSign = Vector3.Dot(side, carrierToGoal) >= 0f ? 1f : -1f;
                Vector3 offset = (side * sideSign * 0.75f + carrierToGoal * 0.65f).normalized;
                float want = Mathf.Clamp(T != null ? T.ai.supportDistance : 13f, 7f, 18f);
                support = ballPos + offset * want;
                // blend with the tactical slot so the shape is never lost
                support = Vector3.Lerp(slotPos, support, 0.45f);
            }

            // never be offside waiting for the pass
            float dir2 = team.AttackDir;
            float offLimit = team.offsideLimitX - dir2 * 0.7f;
            if (dir2 > 0f) support.x = Mathf.Min(support.x, offLimit);
            else support.x = Mathf.Max(support.x, offLimit);

            support = Pitch.Clamp(support, 1.2f);
            entity.MoveTo(support, baseIntensity * (distToBall > 25f ? 0.85f : 0.95f), 0.9f);
            entity.LookAt(ballPos);
            entity.carryDirection = MathX.Flat(support - entity.transform.position).normalized;
        }
    }
}
