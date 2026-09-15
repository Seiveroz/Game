// -----------------------------------------------------------------------------
//  CrossSystem.cs  —  STEP 14 of the project: CROSSING.
//
//  A cross is not just "pass to the box".  The system answers three questions:
//
//    1) IS a cross the right choice?   (flank position, how advanced, how many
//       attackers are already attacking the box, is a defender blocking the lane)
//    2) WHO should receive it?         (nearest to the goal, unmarked, good in the
//       air, moving towards the goal, and preferably a team mate that is actively
//       making a run into the box)
//    3) HOW is it delivered?           (whipped in-swinger, out-swinger, driven
//       low cut-back, or a deep lofted ball — chosen from the situation)
//
//  The delivery itself is executed by KickSystem.Cross which handles the physics
//  (loft, speed, curl/spin) and the attribute based error.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public static class CrossSystem
    {
        private static GameTuning T { get { return GameTuning.I; } }

        /// <summary>Is he hugging a touchline?</summary>
        public static bool InWideZone(PlayerEntity p)
        {
            float d = T != null ? T.cross.wide : 17f;
            return Mathf.Abs(p.transform.position.z) > Pitch.HalfWidth - d;
        }

        /// <summary>Wide AND already in the attacking half (where crosses make sense).</summary>
        public static bool InCrossZone(PlayerEntity p)
        {
            if (!InWideZone(p)) return false;
            float progress = Pitch.AttackProgress(p.transform.position, p.teamIndex);
            return progress > 0.55f;
        }

        /// <summary>How attractive is a cross right now? 0..1 (used by the AI brain).</summary>
        public static float CrossAppeal(PlayerEntity p)
        {
            if (p == null || !InCrossZone(p)) return 0f;
            Vector3 pos = p.transform.position;
            float progress = Pitch.AttackProgress(pos, p.teamIndex);

            PlayerEntity target;
            Vector3 point;
            bool lofted;
            if (!FindTarget(p, out target, out point, out lofted)) return 0f;

            // is there an opponent in the crossing lane (a blocked cross is wasted)
            float laneBlock = 0f;
            Vector3 toBox = (point - pos);
            toBox.y = 0f;
            Vector3 dir = toBox.normalized;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == p.teamIndex) continue;
                Vector3 rel = o.transform.position - pos;
                rel.y = 0f;
                float along = Vector3.Dot(rel, dir);
                if (along < 0.5f || along > toBox.magnitude) continue;
                float lateral = (rel - dir * along).magnitude;
                if (lateral < 1.6f) laneBlock += 1f - lateral / 1.6f;
            }

            float appeal = 0.45f
                         + MathX.Remap01(progress, 0.55f, 0.95f) * 0.5f
                         + Mathf.Clamp01(TargetQuality(target, p) * 0.5f)
                         - Mathf.Clamp01(laneBlock * 0.6f);

            // the closer to the byline, the more attractive the cut-back / cross
            return Mathf.Clamp01(appeal);
        }

        private static float TargetQuality(PlayerEntity target, PlayerEntity crosser)
        {
            if (target == null) return 0f;
            Vector3 goal = Pitch.AttackGoal(crosser.teamIndex);
            float d = MathX.Dist2D(target.transform.position, goal);
            float nearGoal = MathX.Remap01(1f - d / 25f, 0f, 1f);
            float header = target.Attributes.HeaderQuality;
            float marking = NearestOpponentDistance(target, 12f);
            float unmarked = MathX.Remap01(marking, 1.2f, 6f);
            return Mathf.Clamp01(nearGoal * 0.35f + header * 0.3f + unmarked * 0.35f);
        }

        public static float NearestOpponentDistance(PlayerEntity p, float maxSearch)
        {
            float best = maxSearch;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o.teamIndex == p.teamIndex) continue;
                float d = MathX.Dist2D(o.transform.position, p.transform.position);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Choose who the cross is aimed at and where the ball should land.</summary>
        public static bool FindTarget(PlayerEntity p, out PlayerEntity target, out Vector3 point, out bool lofted)
        {
            target = null;
            point = Vector3.zero;
            lofted = true;
            if (p == null) return false;

            GameTuning t = T;
            Vector3 goal = Pitch.AttackGoal(p.teamIndex);
            float bestScore = float.MinValue;
            int candidates = 0;

            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity m = all[i];
                if (m == null || m == p || m.teamIndex != p.teamIndex) continue;
                if (m.IsGoalkeeper) continue;

                Vector3 pos = m.transform.position;
                float distGoal = MathX.Dist2D(pos, goal);
                if (distGoal > 24f) continue;                        // too far from the box
                if (!Pitch.InsidePenaltyArea(pos, 1 - p.teamIndex) && distGoal > 17f) continue;

                float score = 0f;
                score += MathX.Remap01(1f - distGoal / 22f) * 1.5f;             // near the goal is good
                score += m.Attributes.HeaderQuality * 1.2f;                     // good in the air
                float marking = NearestOpponentDistance(m, 14f);
                score += MathX.Remap01(marking, 1.0f, 7f) * 1.3f;               // unmarked
                // running towards the goal = perfect target
                float towardsGoal = Vector3.Dot(MathX.Flat(m.motor.velocity).normalized, MathX.Flat(goal - pos).normalized);
                score += Mathf.Clamp01(towardsGoal) * 0.8f;
                // team mate actively attacking the box gets a bonus
                if (m.aerialChallengeTimer > 0f) score += 0.5f;
                if (m.brain != null && m.brain.boxRunTimer > 0f) score += 0.45f;
                // players behind the ball are useless as cross targets
                if (Pitch.AttackProgress(pos, p.teamIndex) < 0.62f) score -= 1f;

                if (score > bestScore) { bestScore = score; target = m; }
                candidates++;
            }

            if (target == null || candidates < 1) return false;

            // where the ball should arrive: slightly ahead of the runner, chest/head height,
            // between the runner and the goal so he attacks it while moving
            Vector3 lead = MathX.Flat(target.motor.velocity) * 0.55f;
            Vector3 towardsGoalDir = MathX.Flat(goal - target.transform.position).normalized;
            float ahead = T != null ? T.cross.leadAhead : 1.6f;
            point = target.transform.position + lead + towardsGoalDir * ahead;
            point.y = Mathf.Lerp(1.55f, 2.05f, target.Attributes.height > 1.85f ? 1f : 0.4f);

            // a deep, tight area -> driven low cross; otherwise a lofted whipped ball
            float distToGoal = MathX.Dist2D(p.transform.position, goal);
            lofted = distToGoal > 14f ? true : Random.value > 0.55f;
            return true;
        }

        /// <summary>Execute the cross.</summary>
        public static void Execute(PlayerEntity p, PlayerEntity target, bool lofted)
        {
            if (p == null) return;
            Vector3 point;
            bool dummyLoft;
            PlayerEntity dummyTarget;
            if (target != null)
            {
                Vector3 goal = Pitch.AttackGoal(p.teamIndex);
                Vector3 towardsGoalDir = MathX.Flat(goal - target.transform.position).normalized;
                Vector3 lead = MathX.Flat(target.motor.velocity) * 0.55f;
                point = target.transform.position + lead + towardsGoalDir * (T != null ? T.cross.leadAhead : 1.6f);
                point.y = lofted ? 1.85f : 0.45f;
            }
            else if (!FindTarget(p, out dummyTarget, out point, out dummyLoft))
            {
                // nobody in the box: drive it into the danger area anyway
                Vector3 goal = Pitch.AttackGoal(p.teamIndex);
                point = new Vector3(goal.x - Pitch.AttackDir(p.teamIndex) * 8f, 0.4f, 0f);
            }

            p.carryDirection = MathX.Flat(point - p.transform.position).normalized;
            KickSystem.Cross(p, point, lofted, T != null ? T.cross.curl : 0.55f);
            // the runners are told a cross is coming so they attack the ball
            Match.MatchEngine me = GameRoot.I != null ? GameRoot.I.match : null;
            if (me != null) me.RegisterCross(p);
        }

        /// <summary>Corner kick delivery — same physics, targets the crowded six yard box.</summary>
        public static void Corner(PlayerEntity taker, bool leftSide)
        {
            if (taker == null) return;
            int defender = 1 - taker.teamIndex;
            Vector3 goal = Pitch.AttackGoal(taker.teamIndex);
            float inward = -Pitch.AttackDir(taker.teamIndex);
            Vector3 point = new Vector3(goal.x + inward * Random.Range(5f, 9f), 1.9f, Random.Range(-3.5f, 3.5f));
            KickSystem.Cross(taker, point, true, 0.8f);
            Match.MatchEngine me = GameRoot.I != null ? GameRoot.I.match : null;
            if (me != null) me.RegisterCross(taker);
            if (defender < 0) return;
        }
    }
}
