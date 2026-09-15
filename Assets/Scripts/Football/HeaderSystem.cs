// -----------------------------------------------------------------------------
//  HeaderSystem.cs  —  STEP 15 of the project: HEADING (and aerial duels).
//
//  How it works
//  ------------
//  The system continuously predicts where the ball will be when it comes down to
//  head height.  Every player that can reach that point in time gets the
//  "aerialChallengeTimer" — the brain then runs him to the spot (that is what you
//  see as attackers attacking a cross and defenders tracking back).  When the ball
//  actually arrives within the contact sphere, the duel is resolved:
//
//      * attacking header  -> aimed at the far post / back across goal
//      * defensive header  -> cleared up and away from the danger zone
//      * supporting header -> knocked down to the nearest free team mate
//
//  The winner of a duel is decided by heading + jumping + strength versus the
//  opponent's, so a tall, powerful centre back really does win most aerial balls.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public static class HeaderSystem
    {
        private static GameTuning T { get { return GameTuning.I; } }

        private static readonly System.Collections.Generic.List<PlayerEntity> candidates = new System.Collections.Generic.List<PlayerEntity>(8);
        private static readonly System.Collections.Generic.List<float> candidateScores = new System.Collections.Generic.List<float>(8);

        public static void Update(float dt)
        {
            BallController ball = BallController.I;
            if (ball == null) return;

            GameTuning t = T;
            float minHeight = t != null ? t.header.minBallHeight : 1.35f;

            // ---- 1. is there an aerial ball at all? --------------------------
            bool aerial = ball.Height > minHeight * 0.75f && !ball.IsFrozen;
            if (!aerial)
            {
                ClearChallenges();
                return;
            }

            // ---- 2. who can get there? ---------------------------------------
            candidates.Clear();
            candidateScores.Clear();
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity p = all[i];
                if (p == null || p.IsDown) continue;
                if (p.IsGoalkeeper) continue;                  // keepers use their hands (Goalkeeper.cs)

                float headY = p.HeadHeight;
                float tArrive = ball.TimeToHeight(Mathf.Max(minHeight, headY * 0.92f));
                if (tArrive < 0f || tArrive > 2.4f) continue;

                Vector3 ballAt = ball.Predict(tArrive);
                float runTime = MathX.TimeToReach(p.transform.position, ballAt, p.Attributes.SprintSpeed * 0.95f);
                if (runTime > tArrive + 0.32f) continue;       // he simply cannot get there

                float score = 10f
                            - runTime * 2.2f
                            + (tArrive - runTime) * 1.4f
                            + p.Attributes.HeaderQuality * 2.2f
                            + (p.Attributes.jumping / 99f) * 0.8f
                            + (p.Attributes.height - 1.8f) * 2.5f;

                // the team that is attacking the box wants it more
                if (Pitch.AttackProgress(ballAt, p.teamIndex) > 0.6f) score += 0.6f;

                p.aerialChallengeTimer = tArrive + 0.35f;
                p.aerialTargetPoint = ballAt;

                candidates.Add(p);
                candidateScores.Add(score);
            }

            // ---- 3. only the very best challengers keep chasing it -----------
            // (this is the "no more 10 players running at the ball" rule)
            if (candidates.Count > 0)
            {
                int keep = Mathf.Min(4, candidates.Count);
                for (int k = 0; k < keep; k++)
                {
                    int bi = -1;
                    float bs = float.MinValue;
                    for (int i = 0; i < candidateScores.Count; i++)
                    {
                        if (candidateScores[i] > bs) { bs = candidateScores[i]; bi = i; }
                    }
                    if (bi < 0) break;
                    candidateScores[bi] = float.MinValue;
                }
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidateScores[i] == float.MinValue) continue;
                    candidates[i].aerialChallengeTimer = 0f;
                }
            }

            // ---- 4. resolve a real contact -----------------------------------
            ResolveContacts(ball);
        }

        private static void ClearChallenges()
        {
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) all[i].aerialChallengeTimer = 0f;
        }

        private static void ResolveContacts(BallController ball)
        {
            GameTuning t = T;
            float contactRadius = t != null ? t.header.contactRadius : 0.62f;
            Vector3 bp = ball.transform.position;

            // gather everybody that can touch the ball with the head right now
            PlayerEntity best = null;
            float bestScore = float.MinValue;
            float bestHeadDelta = 0f;

            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity p = all[i];
                if (p == null || p.IsDown || p.IsGoalkeeper) continue;
                if (p.TouchCooldown > 0f) continue;

                float headY = p.HeadHeight;
                float dy = bp.y - headY;
                if (dy < -0.45f || dy > 0.75f) continue;                    // not at head height for him
                float dxz = MathX.Dist2D(p.transform.position, bp);
                if (dxz > contactRadius + 0.35f) continue;
                if (bp.y < (t != null ? t.header.minBallHeight : 1.35f) * 0.72f) continue;

                float score = p.Attributes.HeaderQuality * 3f
                            + (p.IsSprinting ? 0.4f : 0f)
                            + (p.aerialChallengeTimer > 0f ? 0.9f : 0f)
                            - Mathf.Abs(dy) * 1.2f
                            - dxz * 0.6f
                            + Random.value * 0.35f;
                if (score > bestScore) { bestScore = score; best = p; bestHeadDelta = dy; }
            }

            if (best == null) return;

            // he jumps if the ball is above his standing head
            float standingHead = best.transform.position.y + best.Attributes.height * 0.94f;
            if (bp.y > standingHead - 0.1f) best.Jump(1f);
            if (best.rig != null) best.rig.TriggerHeader();

            ExecuteHeader(best, ball, bestHeadDelta);
        }

        private static void ExecuteHeader(PlayerEntity p, BallController ball, float heightDelta)
        {
            GameTuning t = T;
            Vector3 bp = ball.transform.position;
            int attackTeam = p.teamIndex;
            Vector3 opponentGoal = Pitch.AttackGoal(attackTeam);
            Vector3 ownGoal = Pitch.OwnGoal(attackTeam);

            bool inOpponentBox = Pitch.InsidePenaltyArea(bp, 1 - attackTeam);
            bool inOwnBox = Pitch.InsidePenaltyArea(bp, attackTeam);
            Vector3 dir;
            float power;
            float quality = p.Attributes.HeaderQuality;

            if (inOpponentBox && !inOwnBox)
            {
                // ATTACKING HEADER — aim away from the keeper, towards the corner
                Vector3 goal = opponentGoal;
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 aim = new Vector3(goal.x, Mathf.Lerp(0.6f, 1.9f, Random.value), side * Mathf.Lerp(1.6f, 3.2f, Random.value));
                dir = (aim - bp).normalized;
                power = Mathf.Lerp(8f, t != null ? t.header.headerPower : 15f, quality);
                power *= Mathf.Lerp(0.8f, 1.15f, Mathf.Clamp01(p.Speed / 6f));
                // a big defender under pressure heads it down
                if (heightDelta < 0f) power *= 0.9f;
            }
            else if (inOwnBox)
            {
                // DEFENSIVE HEADER — clear it high and wide, away from the goal
                Vector3 away = MathX.Flat(bp - ownGoal).normalized;
                float lateral = Mathf.Sign(bp.z == 0f ? Random.Range(-1f, 1f) : bp.z);
                dir = (away * 0.6f + new Vector3(0f, 0f, lateral) * 0.75f).normalized;
                power = (t != null ? t.header.clearancePower : 22f) * (0.75f + 0.35f * quality);
                dir.y = 0.55f;
                dir.Normalize();
                Match.MatchStats st0 = GameRoot.I != null ? GameRoot.I.stats : null;
                if (st0 != null) st0.Clearance(p);
            }
            else
            {
                // SUPPORTING HEADER — knock it down to a free team mate
                PlayerEntity mate = BestKnockDownTarget(p);
                if (mate != null)
                {
                    Vector3 aim = mate.transform.position + MathX.Flat(mate.motor.velocity) * 0.4f;
                    dir = (aim - bp).normalized;
                    power = 7f + 5f * quality;
                }
                else
                {
                    dir = MathX.Flat(Vector3.Lerp(bp, opponentGoal, 0.35f) - bp).normalized;
                    power = 10f + 6f * quality;
                }
            }

            // a header has its own accuracy: less than a pass but still attribute driven
            float errDeg = (1f - quality) * 26f + KickSystem.PressureOn(p) * 6f;
            Vector3 flatDir = MathX.Flat(dir).normalized;
            flatDir = KickSystem.AddAimError(flatDir, errDeg);
            float up = Mathf.Clamp(dir.y, 0f, 0.75f);
            Vector3 velocity = (flatDir * Mathf.Cos(up * Mathf.PI * 0.5f) + Vector3.up * up) * power;

            ball.Kick(velocity, Vector3.Cross(Vector3.up, flatDir) * -3f, p, inOwnBox ? KickIntent.Clearance : KickIntent.Cross, null);
            p.TouchCooldown = 0.35f;
            p.aerialChallengeTimer = 0f;

            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (st != null) st.Header(p, true);

            Match.MatchEngine me = GameRoot.I != null ? GameRoot.I.match : null;
            if (me != null && me.commentary != null) me.commentary.OnHeader(p, inOpponentBox);
        }

        private static PlayerEntity BestKnockDownTarget(PlayerEntity p)
        {
            float best = float.MinValue;
            PlayerEntity bestMate = null;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == p || m.teamIndex != p.teamIndex) continue;
                float d = MathX.Dist2D(m.transform.position, p.transform.position);
                if (d > 22f) continue;
                float score = -d * 0.1f + m.Attributes.ControlQuality * 1.2f;
                score += CrossSystem.NearestOpponentDistance(m, 10f) * 0.15f;
                if (score > best) { best = score; bestMate = m; }
            }
            return bestMate;
        }
    }
}
