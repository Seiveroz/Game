// -----------------------------------------------------------------------------
//  DribbleSystem.cs  —  STEP 13 of the project: DRIBBLING.
//
//  How it works
//  ------------
//  The player never "carries" the ball by parenting it to his body — that looks
//  glued and breaks physics.  Instead, when he is the ball owner, a small touch
//  (an impulse in the ball's physics) is applied at a rhythm:
//
//      ball speed  ≈  player speed  *  carry factor
//      touch power =  ball speed    *  touch interval
//
//  so the ball keeps rolling about one metre in front of him exactly like a real
//  dribble.  Everything is modulated by the player's attributes:
//
//    * ballControl / dribbling  -> how tight the touches are and how often he
//      loses the ball under pressure,
//    * pace / acceleration      -> how fast the ball may roll in front of him,
//    * pressure from defenders  -> shorter touches (shield the ball) or a knock-on
//      into space when the AI decides to take a defender on,
//    * fatigue                  -> a tired player takes heavier, wilder touches.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public static class DribbleSystem
    {
        private static GameTuning T { get { return GameTuning.I; } }

        /// <summary>Distance the ball should sit in front of the dribbler right now.</summary>
        public static float DesiredTouchDistance(PlayerEntity p, bool sprinting)
        {
            GameTuning t = T;
            float baseDist = t != null ? t.dribble.touchDistance : 1.15f;
            float sprintDist = t != null ? t.dribble.sprintTouchDistance : 2.6f;
            float d = sprinting ? sprintDist : baseDist;

            // a technically strong player keeps the ball closer, an aggressive press forces it closer too
            float skill = p.Attributes.ControlQuality;
            d *= Mathf.Lerp(1.22f, 0.85f, skill);

            float pressure = KickSystem.PressureOn(p);
            d *= Mathf.Lerp(1f, 0.78f, pressure);

            // fatigue makes the touches heavier and less controlled
            d *= Mathf.Lerp(1.18f, 1f, p.Stamina01);

            if (p.IsGoalkeeper) d *= 0.8f;
            return Mathf.Clamp(d, 0.55f, 4.5f);
        }

        /// <summary>Called every frame by the MatchEngine for the player in possession.</summary>
        public static void UpdateOwner(float dt)
        {
            BallController ball = BallController.I;
            if (ball == null) return;
            PlayerEntity p = ball.owner;
            if (p == null) return;
            if (p.TouchCooldown > 0f) return;

            // the ball already left him (he was dispossessed or he passed)
            if (ball.timeSinceKick < 0.04f) return;

            bool sprinting = p.IsSprinting;
            float desired = DesiredTouchDistance(p, sprinting);
            float dist = Vector3.Distance(p.transform.position, ball.transform.position);
            float timeSince = ball.timeSinceKick;
            float interval = T != null ? T.dribble.touchInterval : 0.34f;

            bool needTouch = timeSince >= interval * 0.92f || dist > desired * 1.45f;
            if (!needTouch) return;

            // do not touch a ball that is too high (he will head it or chest it instead)
            if (ball.transform.position.y > 1.35f) return;
            // do not touch the ball from too far away — first close the distance
            if (dist > desired * 2.2f) return;

            Vector3 dir = p.carryDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = p.Facing;
            dir.Normalize();

            Touch(p, dir, desired, sprinting);
        }

        /// <summary>Apply one dribbling touch.</summary>
        public static void Touch(PlayerEntity p, Vector3 dir, float touchDistance, bool sprinting)
        {
            BallController ball = BallController.I;
            if (ball == null || p == null) return;

            float interval = T != null ? T.dribble.touchInterval : 0.34f;
            float playerSpeed = p.Speed;

            // ball speed follows the player's own speed so the ball never runs away
            float wantedSpeed = Mathf.Max(playerSpeed * (T != null ? T.dribble.carryTransfer : 0.92f), 2.2f);
            float distanceFromSpeed = wantedSpeed * interval;
            float finalDistance = Mathf.Lerp(distanceFromSpeed, touchDistance, 0.45f);
            finalDistance = Mathf.Clamp(finalDistance, 0.5f, sprinting ? 4.5f : 2.6f);

            // small chance of a heavy touch when he is exhausted or under real pressure
            float riskOfHeavyTouch = (1f - p.Stamina01) * 0.10f + KickSystem.PressureOn(p) * 0.06f + (1f - p.Attributes.ControlQuality) * 0.08f;
            if (Random.value < riskOfHeavyTouch)
            {
                finalDistance *= Random.Range(1.9f, 3.1f);
                ball.DribbleTouch(p, dir, finalDistance);
                Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                if (st != null) st.Loss(p);
                return;
            }

            ball.DribbleTouch(p, dir, finalDistance);
        }

        /// <summary>A deliberate knock-on: push the ball past a defender and chase it.</summary>
        public static void KnockOn(PlayerEntity p, Vector3 dir, float distance)
        {
            if (p == null) return;
            dir = MathX.Flat(dir).normalized;
            BallController ball = BallController.I;
            if (ball == null) return;
            ball.DribbleTouch(p, dir, Mathf.Clamp(distance, 3f, 12f));
            p.carryDirection = dir;
            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Dribble(p, true);
        }

        /// <summary>
        /// How much free space there is in a given direction: 0 = blocked by an
        /// opponent, 1 = totally free (also returns the closest opponent distance).
        /// </summary>
        public static float SpaceAhead(PlayerEntity p, Vector3 dir, float maxDist, out float nearestOpponentDistance, out int defendersInPath)
        {
            nearestOpponentDistance = maxDist;
            defendersInPath = 0;
            if (p == null) return 0f;
            dir = MathX.Flat(dir);
            if (dir.sqrMagnitude < 1e-5f) return 0f;
            dir.Normalize();

            Vector3 origin = p.transform.position;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == p.teamIndex) continue;
                Vector3 to = o.transform.position - origin;
                to.y = 0f;
                float along = Vector3.Dot(to, dir);
                if (along < 0f || along > maxDist) continue;
                Vector3 perp = to - dir * along;
                float lateral = perp.magnitude;
                if (lateral < 2.2f)
                {
                    defendersInPath++;
                    if (along < nearestOpponentDistance) nearestOpponentDistance = along;
                }
            }
            float space = Mathf.Clamp01(nearestOpponentDistance / maxDist);
            return space;
        }

        /// <summary>
        /// Utility score for "should I dribble into this direction?" — used by the
        /// AI brain.  It rewards space, progress towards the goal, and how close the
        /// ball is to the player's feet.
        /// </summary>
        public static float DribbleScore(PlayerEntity p, Vector3 dir)
        {
            if (p == null) return 0f;
            float nearest;
            int blocked;
            float space = SpaceAhead(p, dir, 16f, out nearest, out blocked);

            // progress towards the opponent goal
            float attackDir = Pitch.AttackDir(p.teamIndex);
            float progress = Mathf.Clamp01((dir.x * attackDir) * 0.5f + 0.5f);

            // how far he still is from his own goal: attackers take more risks
            float advanced = Pitch.AttackProgress(p.transform.position, p.teamIndex);

            float score = space * 1.35f + progress * 0.9f + advanced * 0.25f;
            score -= blocked * 0.55f;
            if (nearest < 3.0f) score -= 0.6f;                       // a defender right in front

            // technical quality and flair decide whether he trusts his feet
            score *= Mathf.Lerp(0.55f, 1.25f, p.Attributes.ControlQuality);
            score += p.Attributes.Flair * 0.35f;

            // a tired player is less keen to run with the ball
            score *= Mathf.Lerp(0.75f, 1f, p.Stamina01);
            return score;
        }

        /// <summary>Pick the best direction to dribble into (used by the AI).</summary>
        public static Vector3 BestDribbleDirection(PlayerEntity p, out float score)
        {
            Vector3 best = p.carryDirection;
            score = float.MinValue;
            if (p == null) return Vector3.forward;

            Vector3 goal = Pitch.AttackGoal(p.teamIndex) - p.transform.position;
            float goalAngle = MathX.SignedAngleXZ(Vector3.forward, goal);

            // 9 candidate directions fanned around the goal direction
            for (int i = -4; i <= 4; i++)
            {
                float a = goalAngle + i * 20f;
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                float s = DribbleScore(p, dir);
                // prefer to stay on the pitch
                Vector3 probe = p.transform.position + dir * 6f;
                if (Mathf.Abs(probe.z) > Pitch.HalfWidth - 0.5f || Mathf.Abs(probe.x) > Pitch.HalfLength - 0.5f) s -= 0.8f;
                if (s > score) { score = s; best = dir; }
            }
            return best;
        }
    }
}
