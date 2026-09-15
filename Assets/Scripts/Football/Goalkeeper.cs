// -----------------------------------------------------------------------------
//  Goalkeeper.cs — the keeper's brain: positioning on the ball line, sweeping
//  behind the defence, claiming crosses, shot stopping (dives, catches, parries)
//  and distribution after a catch.
//
//  A keeper is only as good as his attributes here:
//    gkReflexes  -> how quickly he reacts to a shot
//    gkDiving    -> how far he reaches when he throws himself at the ball
//    gkHandling  -> how often he holds the ball instead of parrying it
//    gkPosition  -> how well he covers the angle before the shot even happens
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public class Goalkeeper : MonoBehaviour
    {
        public PlayerEntity entity;

        [Header("وضعیت لحظه‌ای")]
        public bool holdingBall;
        public float holdTimer;
        public float diveTimer;
        public float reactionDelay;
        public bool committedToShot;
        public Vector3 committedPoint;
        [System.NonSerialized] public float smotherCooldown;

        private BallController ball;
        private float goalLineX;
        private int teamIndex;
        private float saveCooldown;
        private Vector3 diveDir;
        [System.NonSerialized] public bool dove;
        private float distributionTimer = -1f;

        private GameTuning T { get { return GameTuning.I; } }

        public void Initialise(PlayerEntity owner)
        {
            entity = owner;
            teamIndex = owner.teamIndex;
            goalLineX = Pitch.OwnGoal(teamIndex).x;
            ball = BallController.I;
        }

        // ------------------------------------------------------------------
        public void Tick(float dt)
        {
            if (entity == null || ball == null) return;
            ball = BallController.I;
            goalLineX = Pitch.OwnGoal(teamIndex).x;

            if (saveCooldown > 0f) saveCooldown -= dt;
            if (diveTimer > 0f) diveTimer -= dt;
            if (reactionDelay > 0f) reactionDelay -= dt;

            if (holdingBall) { UpdateHolding(dt); return; }
            if (entity.IsDown) return;

            Vector3 ballPos = ball.transform.position;
            float distToGoal = MathX.Dist2D(ballPos, Pitch.OwnGoal(teamIndex));

            // ---- 1. distribution countdown after a goal kick ------------------
            if (distributionTimer > 0f)
            {
                distributionTimer -= dt;
                if (distributionTimer <= 0f) Distribute();
            }

            // ---- 2. does the ball threaten the goal? (shot stopping) ----------
            bool shotThreat = IsThreat(ballPos);
            if (shotThreat)
            {
                HandleShot(dt, ballPos);
                return;
            }

            // ---- 3. crosses / high balls into the box ------------------------
            if (TryClaimAerial(dt)) return;

            // ---- 3b. an opponent is carrying the ball in ---------------------
            // Without this rule a striker can simply walk the ball into the net.
            if (TrySmotherCarrier(dt, ballPos)) return;

            // ---- 4. otherwise: hold the right position ------------------------
            Vector3 target = HomePosition(ballPos, distToGoal);
            float d = MathX.Dist2D(entity.transform.position, target);
            float intensity = d > 8f ? 1f : Mathf.Lerp(0.35f, 0.85f, Mathf.Clamp01(d / 6f));
            entity.MoveTo(target, intensity, 0.4f);
            entity.LookAt(ballPos);
        }

        // ------------------------------------------------------------------
        //  Positioning
        // ------------------------------------------------------------------
        private Vector3 HomePosition(Vector3 ballPos, float distToGoal)
        {
            Vector3 goal = Pitch.OwnGoal(teamIndex);
            Vector3 inward = new Vector3(-MathX.Flat(goal).normalized.x, 0f, 0f); // towards the pitch
            Vector3 toBall = MathX.Flat(ballPos - goal);
            if (toBall.sqrMagnitude < 0.01f) toBall = inward;
            toBall.Normalize();

            // depth grows with the distance of the ball (sweeper keeper)
            float depth = distToGoal < 14f ? 0.9f
                        : distToGoal < 30f ? Mathf.Lerp(0.9f, 4.5f, (distToGoal - 14f) / 16f)
                        : Mathf.Lerp(4.5f, 11f, Mathf.Clamp01((distToGoal - 30f) / 45f));

            // better positioning means he stays closer to the perfect angle
            float positioning = Mathf.Lerp(0.7f, 1f, entity.Attributes.gkPositioning / 99f);
            Vector3 target = goal + toBall * depth * positioning;
            // never in front of the ball
            target = new Vector3(Mathf.Lerp(goal.x, target.x, 0.55f) + (target.x - goal.x) * 0.45f, 0f, target.z);
            target.x = goal.x + Mathf.Sign(-goal.x) * Mathf.Max(0.4f, Mathf.Abs(target.x - goal.x));
            target.z = Mathf.Clamp(target.z, -Pitch.GoalWidth * 0.5f - 4.5f, Pitch.GoalWidth * 0.5f + 4.5f);
            target.z *= positioning;
            target.y = 0f;
            return target;
        }

        /// <summary>
        /// The keeper comes out at an opponent who is carrying the ball into the
        /// box.  He closes the angle at full speed, then either takes the ball
        /// (safe hands) or concedes a foul - the risk every real keeper takes.
        /// </summary>
        private bool TrySmotherCarrier(float dt, Vector3 ballPos)
        {
            if (smotherCooldown > 0f) { smotherCooldown -= dt; return false; }
            PlayerEntity carrier = ball.owner;
            if (carrier == null || carrier.teamIndex == teamIndex || carrier.IsDown) return false;

            float distGoal = MathX.Dist2D(ballPos, Pitch.OwnGoal(teamIndex));
            bool inBox = Pitch.InsidePenaltyArea(ballPos, teamIndex);
            if (!inBox && distGoal > 15f) return false;

            Vector3 carrierPos = carrier.transform.position;
            float myDist = MathX.Dist2D(entity.transform.position, carrierPos);

            // is the keeper the man for the job, or is a defender already on it?
            float nearestMate = float.MaxValue;
            TeamController team = entity.team;
            if (team != null)
            {
                for (int i = 0; i < team.players.Count; i++)
                {
                    PlayerEntity mate = team.players[i];
                    if (mate == null || mate == entity || mate == team.goalkeeper) continue;
                    nearestMate = Mathf.Min(nearestMate, MathX.Dist2D(mate.transform.position, carrierPos));
                }
            }
            if (!inBox && myDist > nearestMate + 1.5f) return false;

            if (myDist < 1.7f)
            {
                float skill = (entity.Attributes.GkDiveReach + entity.Attributes.GkQuality) * 0.5f;
                float beat = carrier.Attributes.ControlQuality;
                float chance = Mathf.Clamp01(0.40f + (skill - beat) * 0.6f + (inBox ? 0f : 0.15f));

                if (Random.value < chance)
                {
                    holdingBall = true;
                    holdTimer = 0.75f;
                    ball.SetOwner(entity);
                    ball.FreezeAt(GrabPoint());
                    Match.MatchEngine me = Match.MatchEngine.I;
                    if (me != null && me.commentary != null)
                        me.commentary.Add("دروازه‌بان توپ را در دهان مهاجم جمع کرد", "The keeper smothers the ball at the striker's feet");
                }
                else if (Random.value < 0.22f)
                {
                    Match.MatchRules rules = Match.MatchEngine.I != null ? Match.MatchEngine.I.rules : null;
                    if (rules != null) rules.Foul(entity, carrier, ballPos);
                }
                smotherCooldown = 1.4f;
                return true;
            }

            // close him down at full speed, staying goal side
            Vector3 come = new Vector3(carrierPos.x, 0f, carrierPos.z);
            entity.MoveTo(come, 1f, 1.1f);
            entity.LookAt(ballPos);
            return true;
        }

        private bool IsThreat(Vector3 ballPos)
        {
            Vector3 v = ball.Velocity;
            if (v.magnitude < 6f) return false;
            float toGoalX = goalLineX - ballPos.x;
            if (Mathf.Abs(v.x) < 0.1f) return false;
            if (Mathf.Sign(v.x) != Mathf.Sign(toGoalX)) return false;      // moving away from the goal
            float t = toGoalX / v.x;
            if (t < 0f || t > 2.2f) return false;
            Vector3 cross = ballPos + v * t + new Vector3(0f, -0.5f * MathX.G * t * t, 0f);
            if (Mathf.Abs(cross.z) > Pitch.GoalWidth * 0.5f + 2.4f) return false;
            if (cross.y > Pitch.GoalHeight + 1.2f) return false;
            return true;
        }

        private void HandleShot(float dt, Vector3 ballPos)
        {
            Vector3 v = ball.Velocity;
            float toGoalX = goalLineX - ballPos.x;
            float t = toGoalX / v.x;
            Vector3 cross = ballPos + v * t + new Vector3(0f, -0.5f * MathX.G * t * t, 0f);
            cross.x = goalLineX;

            // where should his body be to stop it
            Vector3 stopPoint = new Vector3(goalLineX + Mathf.Sign(-goalLineX) * 0.4f, Mathf.Clamp(cross.y, 0.2f, 2.2f), Mathf.Clamp(cross.z, -4.2f, 4.2f));

            float distance = Vector3.Distance(Flat3(entity.transform.position), Flat3(stopPoint));
            float reach = entity.Attributes.GkDiveReach;

            // move towards the stop point (on the ground)
            Vector3 groundTarget = new Vector3(stopPoint.x, 0f, stopPoint.z);
            float d = MathX.Dist2D(entity.transform.position, groundTarget);
            if (d > 0.35f) entity.MoveTo(groundTarget, d > 2.5f ? 1f : 0.7f, 0.3f);
            entity.LookAt(ballPos);

            // dive when the ball is nearly there
            if (!dove && t < 0.55f && distance > 0.8f && diveTimer <= 0f)
            {
                diveDir = MathX.Flat(groundTarget - entity.transform.position).normalized;
                if (diveDir.sqrMagnitude < 0.01f) diveDir = entity.Facing;
                if (entity.rig != null) entity.rig.TriggerDive(diveDir, 0.9f);
                diveTimer = 0.9f;
                dove = true;
                entity.motor.Knock(Vector3.zero);
            }

            // the actual save attempt: the ball must be within his reach
            float ballDist = Vector3.Distance(Flat3(entity.transform.position), Flat3(ballPos));
            float heightGap = Mathf.Abs(entity.transform.position.y + 1.0f - ballPos.y);
            bool canReach = ballDist < reach + 0.55f && heightGap < 1.45f;
            if (canReach && saveCooldown <= 0f && t < 1.2f && reactionDelay <= 0f)
            {
                saveCooldown = 0.6f;
                float speed = v.magnitude;
                float difficulty = Mathf.Clamp01(speed / 30f);
                float coverage = Mathf.Clamp01(1f - (ballDist / (reach + 0.55f)) * 0.85f);
                float chance = entity.Attributes.GkQuality * (1.25f - difficulty * 0.75f) * (0.45f + coverage * 0.75f);
                chance = Mathf.Clamp01(chance);
                if (Random.value < chance) DoSave(ballPos, v, speed);
                else if (Random.value < 0.35f) Parry(ballPos, v);
            }
        }

        private static Vector3 Flat3(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        private void DoSave(Vector3 ballPos, Vector3 velocity, float speed)
        {
            bool catchIt = speed < 22f && Random.value < entity.Attributes.gkHandling / 99f;
            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Save(entity, catchIt);
            Match.MatchEngine me = Match.MatchEngine.I;
            if (me != null && me.commentary != null) me.commentary.OnSave(entity);

            if (catchIt)
            {
                holdingBall = true;
                holdTimer = Random.Range(1.4f, 3.2f);
                ball.FreezeAt(GrabPoint());
                ball.owner = entity;
                ball.RegisterTouch(entity);
                entity.LookAt(new Vector3(Pitch.AttackGoal(teamIndex).x, 0f, Random.Range(-20f, 20f)));
            }
            else
            {
                Parry(ballPos, velocity);
            }
        }

        private void Parry(Vector3 ballPos, Vector3 velocity)
        {
            // push it away from the goal, wide -> usually out for a corner
            Vector3 away = MathX.Flat(ballPos - Pitch.OwnGoal(teamIndex)).normalized;
            float side = Mathf.Sign(ballPos.z == 0f ? Random.Range(-1f, 1f) : ballPos.z);
            Vector3 dir = (away * 0.25f + new Vector3(0f, 0f, side) * 1.1f + new Vector3(-Mathf.Sign(velocity.x), 0f, 0f)).normalized;
            ball.Kick(dir * Random.Range(7f, 13f) + Vector3.up * Random.Range(2f, 5f), Vector3.zero, entity, KickIntent.Clearance, null);
            if (entity.rig != null) entity.rig.TriggerDive(dir, 0.6f);
            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Save(entity, false);
        }

        private bool TryClaimAerial(float dt)
        {
            if (ball.IsFrozen || ball.owner != null) return false;
            if (ball.transform.position.y < 1.2f) return false;
            if (!Pitch.InsidePenaltyArea(ball.transform.position, teamIndex)) return false;

            float tArrive = ball.TimeToHeight(2.0f);
            if (tArrive < 0f || tArrive > 1.6f) return false;
            Vector3 landing = ball.Predict(tArrive);
            float myTime = MathX.TimeToReach(entity.transform.position, landing, entity.Attributes.SprintSpeed);
            if (myTime > tArrive + 0.25f) return false;

            // is an attacker closer to it? then he punches/competes instead of claiming
            float attackerTime = float.MaxValue;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == teamIndex) continue;
                float tt = MathX.TimeToReach(o.transform.position, landing, o.Attributes.SprintSpeed);
                if (tt < attackerTime) attackerTime = tt;
            }

            entity.MoveTo(new Vector3(landing.x, 0f, landing.z), 1f, 0.35f);
            entity.LookAt(ball.transform.position);

            if (MathX.Dist2D(entity.transform.position, ball.transform.position) < 1.6f && ball.transform.position.y < 2.6f)
            {
                float chance = Mathf.Clamp01(entity.Attributes.gkHandling / 99f * 1.1f - (attackerTime < myTime ? 0.25f : 0f));
                float roll = Random.value;
                if (roll < chance)
                {
                    holdingBall = true;
                    holdTimer = Random.Range(1.0f, 2.4f);
                    ball.FreezeAt(GrabPoint());
                    ball.owner = entity;
                    ball.RegisterTouch(entity);
                    Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                    if (st != null) st.Save(entity, true);
                    if (entity.rig != null) entity.rig.TriggerJump();
                }
                else if (roll < chance + 0.45f)
                {
                    // punch clear
                    Vector3 away = MathX.Flat(entity.transform.position - Pitch.OwnGoal(teamIndex)).normalized;
                    away = (away * 0.4f + new Vector3(0f, 0f, Mathf.Sign(entity.transform.position.z == 0f ? 1f : entity.transform.position.z))).normalized;
                    ball.Kick((away + Vector3.up * 0.6f).normalized * Random.Range(11f, 17f), Vector3.zero, entity, KickIntent.Clearance, null);
                    if (entity.rig != null) entity.rig.TriggerJump();
                    Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                    if (st != null) st.Save(entity, false);
                }
            }
            return true;
        }

        private Vector3 GrabPoint()
        {
            Vector3 p = entity.transform.position + entity.Facing * 0.35f + Vector3.up * 1.35f;
            // the ball is held slightly in front of the chest
            return new Vector3(p.x, 1.25f, p.z);
        }

        private void UpdateHolding(float dt)
        {
            ball.FreezeAt(GrabPoint());
            ball.owner = entity;
            holdTimer -= dt;
            entity.StandStill();
            entity.LookAt(new Vector3(Pitch.AttackGoal(teamIndex).x, 0f, 0f));
            if (holdTimer <= 0f)
            {
                holdingBall = false;
                Distribute();
            }
        }

        /// <summary>Throws or kicks the ball to a team mate after a catch.</summary>
        public void Distribute()
        {
            ball.Release(Vector3.zero);
            ball.owner = null;

            PlayerEntity target = BestDistributionTarget(out bool longBall);
            if (target == null)
            {
                Vector3 upfield = new Vector3(Pitch.AttackGoal(teamIndex).x, 0f, Random.Range(-18f, 18f));
                KickSystem.RestartKick(entity, upfield, true, 24f);
                return;
            }

            if (longBall)
            {
                Vector3 aim = target.transform.position + MathX.Flat(target.motor.velocity) * 0.6f;
                KickSystem.RestartKick(entity, aim, true, 26f);
            }
            else
            {
                // quick throw: flatter and faster than a pass
                Vector3 aim = target.transform.position + Vector3.up * 0.6f;
                Vector3 dir3 = aim - ball.transform.position;
                float d = dir3.magnitude;
                Vector3 v = dir3.normalized * Mathf.Clamp(d * 0.9f, 8f, 18f);
                v.y += d * 0.22f;
                ball.Kick(v, Vector3.zero, entity, KickIntent.GoalkeeperThrow, target);
                if (entity.rig != null) entity.rig.TriggerKick(0.4f, false);
            }
            entity.TouchCooldown = 0.4f;
        }

        private PlayerEntity BestDistributionTarget(out bool longBall)
        {
            longBall = false;
            PlayerEntity best = null;
            float bestScore = float.MinValue;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == entity || m.teamIndex != teamIndex) continue;
                float d = MathX.Dist2D(m.transform.position, entity.transform.position);
                if (d < 6f || d > 60f) continue;
                float space = CrossSystem.NearestOpponentDistance(m, 14f);
                if (d < 25f && space < 3.5f) continue;                  // too tightly marked for a throw
                float score = space * 0.5f + Pitch.AttackProgress(m.transform.position, teamIndex) * 6f - d * 0.03f;
                if (score > bestScore) { bestScore = score; best = m; }
            }
            longBall = best != null && MathX.Dist2D(best.transform.position, entity.transform.position) > 26f;
            return best;
        }

        /// <summary>Called when the ball is placed for a goal kick.</summary>
        public void TakeGoalKick()
        {
            distributionTimer = Random.Range(0.8f, 1.6f);
            holdingBall = false;
        }
    }
}
