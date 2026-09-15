// -----------------------------------------------------------------------------
//  KickSystem.cs — the "kicking brain" shared by the human player and the AI.
//  Every pass, through ball, shot, cross and clearance goes through here, which
//  guarantees identical physics and identical error model for everybody.
//
//  Error model:  final error = base error * (1 - quality) * context factor
//  where 'quality' comes from the attributes (passing, finishing, crossing...) and
//  the context factor grows with distance, with pressure from defenders and with
//  fatigue.  This is what makes a 90-rated playmaker visibly better than a 60.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public enum PassType { Short, Long, ThroughBall, Lofted, BackPass }

    public static class KickSystem
    {
        private static GameTuning T { get { return GameTuning.I; } }

        // ------------------------------------------------------------------
        //  Power helpers
        // ------------------------------------------------------------------
        public static float PassSpeed(float distance)
        {
            GameTuning t = T;
            float shortS = t != null ? t.pass.shortPass : 15f;
            float medS = t != null ? t.pass.mediumPass : 19f;
            float longS = t != null ? t.pass.longPass : 25f;
            if (distance < 12f) return Mathf.Lerp(9f, shortS, distance / 12f);
            if (distance < 26f) return Mathf.Lerp(shortS, medS, (distance - 12f) / 14f);
            return Mathf.Lerp(medS, longS, Mathf.Clamp01((distance - 26f) / 25f));
        }

        public enum KickStyle { Ground, Driven, Lofted }

        /// <summary>
        /// Integrate a free flight with exactly the physics the ball uses (drag,
        /// gravity, bounce, rolling friction) and return where it ends up.  This is
        /// the ground truth every kick is solved against.
        /// </summary>
        public static Vector3 SimulateFlight(Vector3 from, Vector3 velocity, float maxT)
        {
            GameTuning t = T;
            float drag = t != null ? t.ball.airDrag / Mathf.Max(0.1f, t.ball.mass) : 0.031f;
            float bounce = t != null ? t.ball.bounce : 0.62f;
            float roll = t != null ? t.ball.rollFriction : 0.12f;
            float radius = t != null ? t.ball.radius : 0.11f;

            const float dt = 1f / 24f;
            Vector3 p = from;
            Vector3 v = velocity;
            int bounces = 0;
            int settled = 0;
            for (float time = 0f; time < maxT; time += dt)
            {
                float sp = v.magnitude;
                if (sp > 0.01f) v -= v * (drag * sp * dt);
                v.y -= MathX.G * dt;
                p += v * dt;

                if (p.y < radius)
                {
                    p.y = radius;
                    if (v.y < 0f) { v.y = -v.y * bounce; bounces++; }
                    if (Mathf.Abs(v.y) < 0.7f) v.y = 0f;
                    float fs = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                    if (fs > 0.02f)
                    {
                        float f = Mathf.Max(0f, fs - roll * MathX.G * dt) / fs;
                        v.x *= f; v.z *= f;
                    }
                }
                if (bounces > 0 && v.magnitude < 1.2f) { settled++; if (settled > 4) break; }
            }
            return p;
        }

        /// <summary>
        /// Solve the kick that arrives at a target: the launch angle follows the style
        /// (a ground pass skims, a cross is lofted) and the speed is found by bisection
        /// against the flight model.  This is why passes now reach their man instead of
        /// being hit on a hopeful parabola.
        /// </summary>
        public static Vector3 SolveKick(Vector3 from, Vector3 to, KickStyle style)
        {
            Vector3 flat = MathX.Flat(to - from);
            float targetDist = Mathf.Max(0.5f, flat.magnitude);
            Vector3 dir = targetDist > 0.01f ? flat / targetDist : Vector3.forward;

            float angleDeg;
            if (style == KickStyle.Driven) angleDeg = targetDist > 24f ? 11f : 7f;
            else if (style == KickStyle.Lofted) angleDeg = Mathf.Clamp(18f + targetDist * 0.55f, 22f, 42f);
            else angleDeg = targetDist > 26f ? 8f : (targetDist > 14f ? 5.5f : 3.5f);

            float a = angleDeg * Mathf.Deg2Rad;
            Vector3 target = new Vector3(to.x, Mathf.Max(0.11f, to.y), to.z);
            Vector3 axis = dir * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);

            float lo = 5f, hi = 38f;
            Vector3 best = axis * lo;
            float bestErr = float.MaxValue;
            for (int i = 0; i < 14; i++)
            {
                float v = (lo + hi) * 0.5f;
                Vector3 vel = axis * v;
                Vector3 land = SimulateFlight(from, vel, 5f);
                float err = MathX.Dist2D(land, target);
                if (err < bestErr) { bestErr = err; best = vel; }
                if (MathX.Dist2D(land, from) < targetDist) lo = v; else hi = v;
            }
            return best;
        }

        public static bool ShouldLoft(float distance, PassType type)
        {
            if (type == PassType.Lofted) return true;
            if (type == PassType.ThroughBall) return distance > 22f;
            return distance > 30f;
        }

        /// <summary>Pressure on the kicker: 0 = totally free, 1 = swarmed.</summary>
        public static float PressureOn(PlayerEntity p)
        {
            if (p == null) return 0f;
            float worst = 0f;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == p.teamIndex) continue;
                float d = MathX.Dist2D(o.transform.position, p.transform.position);
                if (d < 7f) worst += 1f - d / 7f;
            }
            return Mathf.Clamp01(worst * 0.42f);
        }

        /// <summary>Gaussian-ish random in [-1,1] (two samples averaged).</summary>
        private static float Gauss()
        {
            return (Random.value + Random.value - 1f);
        }

        /// <summary>Rotate a horizontal direction by a random error in degrees.</summary>
        public static Vector3 AddAimError(Vector3 dir, float errorDegrees)
        {
            if (errorDegrees <= 0.001f) return dir;
            float a = Gauss() * errorDegrees;
            Vector3 e = Quaternion.AngleAxis(a, Vector3.up) * dir;
            e.y = dir.y;
            return e.normalized;
        }

        /// <summary>Error (degrees) for a ground kick.</summary>
        public static float ErrorDegrees(float baseError, float quality, float distance, float pressure, float fatigue)
        {
            float q = Mathf.Clamp01(quality);
            float dist = MathX.Remap01(distance, 6f, 45f);
            float f = Mathf.Clamp01(fatigue);
            float deg = baseError * 62f * (1f - q) * (0.55f + dist * 1.15f) * (1f + pressure * 1.05f) * (1f + f * 0.5f);
            return deg;
        }

        // ------------------------------------------------------------------
        //  Passes
        // ------------------------------------------------------------------
        public static void PassToPoint(PlayerEntity passer, Vector3 targetPoint, PassType type, PlayerEntity receiverHint = null, float speedOverride = 0f)
        {
            BallController ball = BallController.I;
            if (ball == null || passer == null) return;

            Vector3 ballPos = ball.transform.position;
            float distance = MathX.Dist2D(ballPos, targetPoint);
            bool loft = ShouldLoft(distance, type);
            float baseSpeed = speedOverride > 0f ? speedOverride : PassSpeed(distance);

            // leads the pass ahead of the receiver (or into the space he is running into)
            Vector3 aimPoint = targetPoint;
            if (type == PassType.ThroughBall && receiverHint != null)
            {
                float lead = Mathf.Clamp(distance / Mathf.Max(6f, baseSpeed) * (T != null ? T.pass.leadFactor : 0.85f), 0f, 1.1f);
                Vector3 predicted = receiverHint.transform.position + receiverHint.motor.velocity * lead;
                aimPoint = Vector3.Lerp(targetPoint, predicted, 0.45f);
                baseSpeed = T != null ? T.pass.through : 17f;
            }
            else if (receiverHint != null)
            {
                float lead = Mathf.Clamp(distance / Mathf.Max(6f, baseSpeed), 0f, 0.6f);
                aimPoint = Vector3.Lerp(targetPoint, receiverHint.transform.position + receiverHint.motor.velocity * lead * 0.8f, 0.35f);
            }

            float pressure = PressureOn(passer);
            float fatigue = 1f - passer.Stamina01;
            float errDeg = ErrorDegrees(T != null ? T.pass.baseError : 0.09f, passer.Attributes.PassQuality, distance, pressure, fatigue);
            if (loft) errDeg *= 0.8f;

            Vector3 launchDir = aimPoint - ballPos;
            Vector3 flatDir = MathX.Flat(launchDir).normalized;
            Vector3 flatDirErr = AddAimError(flatDir, errDeg);

            // solve the kick against the real ball physics
            KickStyle style = loft ? KickStyle.Lofted
                            : (distance > 18f || type == PassType.ThroughBall ? KickStyle.Driven : KickStyle.Ground);
            Vector3 aim = ballPos + new Vector3(flatDirErr.x, 0f, flatDirErr.z).normalized * distance;
            aim.y = loft ? Mathf.Max(0.4f, aimPoint.y) : 0.12f;
            Vector3 velocity = SolveKick(ballPos, aim, style);

            // a little pace error: an average passer underhits the ball
            float speedErr = 1f + Gauss() * 0.06f * (1.2f - passer.Attributes.PassQuality);
            velocity *= Mathf.Clamp(speedErr, 0.85f, 1.15f);

            KickIntent intent = type == PassType.ThroughBall ? KickIntent.ThroughBall : KickIntent.Pass;
            RegisterKickForAnimation(passer, flatDirErr, distance, false);
            ball.Kick(velocity, Vector3.Cross(Vector3.up, flatDirErr) * -4f, passer, intent, receiverHint);

            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.PassAttempt(passer);
            passer.rig.TriggerKick(Mathf.Clamp01(distance / 35f), IsLeftFooted(passer, flatDirErr));
        }

        public static void Pass(PlayerEntity passer, PlayerEntity receiver, PassType type)
        {
            if (receiver == null) return;
            Vector3 point = receiver.transform.position;
            point += MathX.Flat(receiver.motor.velocity) * 0.25f;
            PassToPoint(passer, point, type, receiver);
        }

        /// <summary>Pass to the team mate that best continues the attack (used by AI and by the "pass to best" key).</summary>
        public static bool PassToBestOption(PlayerEntity passer, float maxDistance = 40f)
        {
            PlayerEntity best = null;
            float bestScore = float.MinValue;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == passer || m.teamIndex != passer.teamIndex) continue;
                float d = MathX.Dist2D(passer.transform.position, m.transform.position);
                if (d < 2.5f || d > maxDistance) continue;
                float score = AI.PlayerBrain.PassLaneScore(passer, m, out float laneRisk);
                score -= d * 0.06f;
                if (score > bestScore) { bestScore = score; best = m; }
            }
            if (best == null) return false;
            PassType type = MathX.Dist2D(passer.transform.position, best.transform.position) > 26f ? PassType.Long : PassType.Short;
            Pass(passer, best, type);
            return true;
        }

        // ------------------------------------------------------------------
        //  Shots
        // ------------------------------------------------------------------
        /// <summary>Estimated chance that a shot from 'fromPos' goes in (xG).</summary>
        public static float ExpectedGoals(Vector3 fromPos, int attackingTeam, float pressure = 0f)
        {
            Vector3 goal = Pitch.AttackGoal(attackingTeam);
            float dist = MathX.Dist2D(fromPos, goal);
            float angle = ShotAngle(fromPos, attackingTeam);
            float distFactor = Mathf.Clamp01(1f - dist / 30f);
            float angleFactor = Mathf.Clamp01(angle / 45f);
            float xg = Mathf.Pow(distFactor, 1.7f) * (0.35f + 0.65f * angleFactor) * 0.55f;
            xg *= (1f - pressure * 0.45f);
            return Mathf.Clamp(xg, 0.01f, 0.85f);
        }

        /// <summary>Angle (degrees) between the two goal posts as seen from a position.</summary>
        public static float ShotAngle(Vector3 from, int attackingTeam)
        {
            Vector3 goal = Pitch.AttackGoal(attackingTeam);
            Vector3 a = goal + new Vector3(0f, 0f, -Pitch.GoalWidth * 0.5f) - from;
            Vector3 b = goal + new Vector3(0f, 0f, Pitch.GoalWidth * 0.5f) - from;
            a.y = 0f; b.y = 0f;
            return Vector3.Angle(a, b);
        }

        public static void Shoot(PlayerEntity shooter, Vector3 aimPoint, float power01, bool isHeader = false)
        {
            BallController ball = BallController.I;
            if (ball == null || shooter == null) return;

            GameTuning t = T;
            float maxS = t != null ? t.shot.maxSpeed : 32f;
            float minS = t != null ? t.shot.minSpeed : 17f;
            float speed = Mathf.Lerp(minS, maxS, Mathf.Clamp01(power01)) * (0.9f + 0.2f * (shooter.Attributes.finishing / 99f));

            Vector3 ballPos = ball.transform.position;
            float distance = MathX.Dist2D(ballPos, aimPoint);
            float pressure = PressureOn(shooter);
            float fatigue = 1f - shooter.Stamina01;
            float errDeg = ErrorDegrees((t != null ? t.shot.baseError : 0.14f) * (isHeader ? 1.25f : 1f),
                                        shooter.Attributes.ShotQuality, distance, pressure, fatigue);
            // long shots are harder
            errDeg *= Mathf.Lerp(1f, 1.7f, MathX.Remap01(distance, 14f, 30f));

            Vector3 dir = MathX.Flat(aimPoint - ballPos).normalized;
            dir = AddAimError(dir, errDeg);

            // aim height: keep it low but off the ground, sometimes into the roof of the net
            float targetHeight = 0.35f + (t != null ? t.shot.targetHeight : 0.35f) * Pitch.GoalHeight;
            Vector3 flatAim = new Vector3(ballPos.x + dir.x * distance, targetHeight, ballPos.z + dir.z * distance);
            Vector3 velocity = SolveKick(ballPos, flatAim, KickStyle.Driven);
            float horizontal = MathX.Flat(velocity).magnitude;
            if (horizontal > 0.01f) velocity *= Mathf.Clamp(speed / horizontal, 0.6f, 2.2f);

            ball.Kick(velocity, Vector3.Cross(Vector3.up, dir) * -8f * (0.5f + Random.value), shooter, isHeader ? KickIntent.Cross : KickIntent.Shot, null);
            if (shooter.rig != null) shooter.rig.TriggerKick(Mathf.Clamp01(power01), IsLeftFooted(shooter, dir));

            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null)
            {
                float xg = ExpectedGoals(ballPos, shooter.teamIndex, pressure);
                bool onTarget = IsShotOnTarget(velocity, ballPos, shooter.teamIndex);
                st.Shot(shooter, xg, onTarget);
            }
            Match.MatchEngine me = GameRoot.I != null ? GameRoot.I.match : null;
            if (me != null) me.OnShotTaken(shooter, ballPos);
            if (me != null && me.commentary != null)
                me.commentary.OnShot(shooter, GameRoot.I != null ? me.LastShotDistance : 18f);
        }

        public static bool IsShotOnTarget(Vector3 velocity, Vector3 from, int attackingTeam)
        {
            Vector3 goal = Pitch.AttackGoal(attackingTeam);
            // where does the ball cross the goal line plane?
            float dx = velocity.x;
            if (Mathf.Abs(dx) < 0.001f) return false;
            float t = (goal.x - from.x) / dx;
            if (t < 0f) return false;
            Vector3 p = from + velocity * t + new Vector3(0f, -0.5f * MathX.G * t * t, 0f);
            return Mathf.Abs(p.z) < Pitch.GoalWidth * 0.5f + 0.25f && p.y < Pitch.GoalHeight + 0.25f && p.y > -0.5f;
        }

        // ------------------------------------------------------------------
        //  Crosses & clearances
        // ------------------------------------------------------------------
        public static void Cross(PlayerEntity crosser, Vector3 targetPoint, bool lofted, float curlAmount)
        {
            BallController ball = BallController.I;
            if (ball == null || crosser == null) return;
            GameTuning t = T;

            Vector3 ballPos = ball.transform.position;
            float distance = Vector3.Distance(ballPos, targetPoint);
            float speed = Mathf.Lerp(t != null ? t.cross.minSpeed : 16f, t != null ? t.cross.maxSpeed : 24f,
                                     Mathf.Clamp01(distance / 40f));
            float pressure = PressureOn(crosser);
            float errDeg = ErrorDegrees(0.11f, crosser.Attributes.CrossQuality, distance, pressure, 1f - crosser.Stamina01) * 0.85f;

            Vector3 flatDir = MathX.Flat(targetPoint - ballPos).normalized;
            flatDir = AddAimError(flatDir, errDeg);

            Vector3 target = new Vector3(ballPos.x + flatDir.x * distance,
                                          lofted ? Mathf.Max(1.2f, targetPoint.y) : 0.3f,
                                          ballPos.z + flatDir.z * distance);
            Vector3 velocity = SolveKick(ballPos, target, lofted ? KickStyle.Lofted : KickStyle.Driven);

            // curl: an in-swinger bends back towards the goal
            float curlSign = Mathf.Sign(Vector3.Cross(Vector3.up, flatDir).y) * Mathf.Sign(ballPos.z) * -1f;
            Vector3 spin = Vector3.up * (curlSign * (t != null ? t.cross.curl : 0.55f) * 55f);

            ball.Kick(velocity, spin, crosser, KickIntent.Cross, null);
            if (crosser.rig != null) crosser.rig.TriggerKick(0.7f, IsLeftFooted(crosser, flatDir));

            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Cross(crosser, false);
            Match.MatchEngine me = GameRoot.I != null ? GameRoot.I.match : null;
            if (me != null && me.commentary != null) me.commentary.OnCross(crosser);
            if (me != null) me.RegisterCross(crosser);
        }

        public static void Clear(PlayerEntity defender, Vector3 direction, float power01 = 1f)
        {
            BallController ball = BallController.I;
            if (ball == null || defender == null) return;
            GameTuning t = T;
            Vector3 dir = MathX.Flat(direction).normalized;
            float errDeg = ErrorDegrees(0.10f, defender.Attributes.TackleQuality * 0.7f + 0.3f, 20f, PressureOn(defender), 1f - defender.Stamina01);
            dir = AddAimError(dir, errDeg);
            // a clearance is aimed at a place on the pitch, never into the stand
            float reach = Mathf.Lerp(32f, 46f, Mathf.Clamp01(power01));
            Vector3 spot = Pitch.Clamp(ball.transform.position + dir * reach, 4f);
            Vector3 v = SolveKick(ball.transform.position, new Vector3(spot.x, 0.2f, spot.z), KickStyle.Lofted);
            ball.Kick(v, Vector3.zero, defender, KickIntent.Clearance, null);
            if (defender.rig != null) defender.rig.TriggerKick(0.9f, IsLeftFooted(defender, dir));
            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Clearance(defender);
        }

        /// <summary>Used for the kick-off, throw-ins, goal kicks and free kicks.</summary>
        public static void RestartKick(PlayerEntity taker, Vector3 targetPoint, bool lofted, float speed)
        {
            BallController ball = BallController.I;
            if (ball == null || taker == null) return;
            Vector3 ballPos = ball.transform.position;
            Vector3 flatDir = MathX.Flat(targetPoint - ballPos).normalized;
            flatDir = AddAimError(flatDir, ErrorDegrees(0.08f, taker.Attributes.PassQuality, MathX.Dist2D(ballPos, targetPoint), 0f, 1f - taker.Stamina01));
            Vector3 velocity;
            if (lofted)
            {
                float angleDeg;
                Vector3 to = new Vector3(targetPoint.x, Mathf.Max(0.4f, targetPoint.y), targetPoint.z);
                if (!MathX.SolveLaunchAngle(ballPos, to, speed, MathX.G, true, out angleDeg)) speed *= 1.15f;
                float a = angleDeg * Mathf.Deg2Rad;
                velocity = (new Vector3(flatDir.x, 0f, flatDir.z) * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * speed;
            }
            else velocity = new Vector3(flatDir.x, 0.06f, flatDir.z).normalized * speed;
            ball.Kick(velocity, Vector3.zero, taker, KickIntent.ThrowIn, null);
            if (taker.rig != null) taker.rig.TriggerKick(0.5f, IsLeftFooted(taker, flatDir));
        }

        // ------------------------------------------------------------------
        public static bool IsLeftFooted(PlayerEntity p, Vector3 kickDirection)
        {
            if (p == null) return false;
            Vector3 right = Vector3.Cross(Vector3.up, p.Facing);
            float side = Vector3.Dot(right, kickDirection);
            if (p.Attributes.preferredFoot == Foot.Left) return side > -0.15f;
            if (p.Attributes.preferredFoot == Foot.Both) return side > 0f;
            return side < -0.25f;
        }

        private static void RegisterKickForAnimation(PlayerEntity p, Vector3 dir, float distance, bool isShot)
        {
            if (p == null || p.rig == null) return;
            float power = Mathf.Clamp01(distance / 35f);
            if (isShot) power = Mathf.Max(power, 0.7f);
            p.rig.TriggerKick(power, IsLeftFooted(p, dir));
        }
    }
}
