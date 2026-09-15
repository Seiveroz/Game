// -----------------------------------------------------------------------------
//  TackleSystem.cs — winning the ball back: standing tackles, sliding tackles,
//  interceptions of travelling passes and blocked shots.
//
//  Everything is a probability driven by attributes, so a great defender
//  (tackling 88, marking 85) genuinely dispossesses an average winger far more
//  often than a poor one.  The system also decides when a failed tackle becomes
//  a FOUL, which then gives the opposition a free kick.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public static class TackleSystem
    {
        private static GameTuning T { get { return GameTuning.I; } }

        public static void Update(float dt)
        {
            BallController ball = BallController.I;
            if (ball == null || ball.IsFrozen) return;

            if (ball.owner != null) UpdateTackles(ball, dt);
            UpdateInterceptions(ball, dt);
        }

        // ------------------------------------------------------------------
        //  Tackling the ball carrier
        // ------------------------------------------------------------------
        private static void UpdateTackles(BallController ball, float dt)
        {
            PlayerEntity carrier = ball.owner;
            if (carrier == null || carrier.IsDown) return;

            GameTuning t = T;
            float radius = t != null ? t.dribble.tackleRadius : 1.05f;
            Vector3 bp = ball.transform.position;

            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity d = all[i];
                if (d == null || d.IsDown || d.teamIndex == carrier.teamIndex) continue;
                if (d.TackleCooldown > 0f) continue;
                if (d.IsGoalkeeper) continue;                     // keepers use their hands

                float distToBall = MathX.Dist2D(d.transform.position, bp);
                if (distToBall > radius * 1.25f) continue;

                // sliding tackle only when arriving at speed from a distance
                bool slide = d.Speed > 5.6f && distToBall > radius * 0.75f && Random.value < 0.55f;
                if (slide) AttemptSlide(d, carrier, ball);
                else AttemptStanding(d, carrier, ball);
                d.TackleCooldown = slide ? 1.6f : 1.05f;
            }
        }

        public static void AttemptStanding(PlayerEntity d, PlayerEntity carrier, BallController ball)
        {
            GameTuning t = T;
            float baseChance = t != null ? t.defend.tackleBaseSuccess : 0.55f;

            float attack = d.Attributes.TackleQuality * 1.15f;
            float defenceOfCarrier = carrier.Attributes.ControlQuality * 0.95f;
            // goal side defending is much easier
            Vector3 goalSide = MathX.Flat(Pitch.OwnGoal(d.teamIndex) - d.transform.position);
            float coverBonus = Vector3.Dot(goalSide.normalized, MathX.Flat(carrier.transform.position - d.transform.position).normalized) > 0.3f ? 0.12f : 0f;
            float speedPenalty = Mathf.Clamp01(d.Speed / 9f) * 0.10f;
            float carrierBalance = carrier.Attributes.balance / 99f * 0.10f;

            float chance = Mathf.Clamp01(baseChance + (attack - defenceOfCarrier) * 0.55f + coverBonus - speedPenalty - carrierBalance);

            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
            if (Random.value < chance)
            {
                // won the ball: either he takes it or it breaks loose
                bool clean = Random.value < 0.45f + d.Attributes.TackleQuality * 0.3f;
                if (clean && MathX.Dist2D(d.transform.position, ball.transform.position) < 1.4f)
                {
                    ball.SetOwner(d);
                    d.TouchCooldown = 0.12f;
                }
                else
                {
                    Vector3 away = MathX.Flat(ball.transform.position - carrier.transform.position).normalized;
                    away = Quaternion.AngleAxis(Random.Range(-40f, 40f), Vector3.up) * away;
                    ball.Kick(away * Random.Range(4f, 9f) + Vector3.up * 0.4f, Vector3.zero, d, KickIntent.Clearance, null);
                    ball.RegisterTouch(d);
                }
                carrier.Knock(MathX.Flat(carrier.transform.position - d.transform.position), 0.45f);
                if (st != null) { st.Tackle(d, true); st.Loss(carrier); }
                CommentaryFor(d, carrier, true);
            }
            else
            {
                if (st != null) st.Tackle(d, false);
                float foulChance = (t != null ? t.defend.foulChance : 0.16f) * (0.6f + d.Attributes.Aggression);
                if (Random.value < foulChance)
                {
                    Match.MatchRules rules = Match.MatchEngine.Rules;
                    if (st != null) st.Foul(d);
                    if (rules != null) rules.Foul(d, carrier, ball.transform.position);
                    carrier.Knock(MathX.Flat(carrier.transform.position - d.transform.position), 1.1f);
                }
                else
                {
                    // beaten: he must recover before trying again
                    d.TackleCooldown = 1.4f;
                }
            }
        }

        public static void AttemptSlide(PlayerEntity d, PlayerEntity carrier, BallController ball)
        {
            GameTuning t = T;
            if (d.rig != null) d.rig.TriggerTackle();
            Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;

            float attack = d.Attributes.TackleQuality * 1.05f + Mathf.Clamp01(d.Speed / 9f) * 0.25f;
            float defence = carrier.Attributes.ControlQuality;
            float chance = Mathf.Clamp01(0.42f + (attack - defence) * 0.6f);

            if (Random.value < chance)
            {
                Vector3 away = MathX.Flat(ball.transform.position - d.transform.position).normalized;
                ball.Kick(away * Random.Range(6f, 12f) + Vector3.up * 0.5f, Vector3.zero, d, KickIntent.Clearance, null);
                ball.RegisterTouch(d);
                carrier.Knock(MathX.Flat(carrier.transform.position - d.transform.position), 1.0f);
                if (st != null) { st.Tackle(d, true); st.Loss(carrier); }
                CommentaryFor(d, carrier, true);
            }
            else
            {
                if (st != null) st.Tackle(d, false);
                float foulChance = (t != null ? t.defend.foulChance : 0.16f) * 2.2f;
                if (Random.value < Mathf.Clamp01(foulChance))
                {
                    Match.MatchRules rules = Match.MatchEngine.Rules;
                    if (st != null) st.Foul(d);
                    if (rules != null) rules.Foul(d, carrier, ball.transform.position);
                    carrier.Knock(MathX.Flat(carrier.transform.position - d.transform.position), 1.4f);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Interceptions & blocks
        // ------------------------------------------------------------------
        private static void UpdateInterceptions(BallController ball, float dt)
        {
            if (ball.owner != null) return;
            Vector3 v = ball.Velocity;
            float speed = v.magnitude;
            if (speed < 3.5f) return;

            // only meaningful for a travelling ball
            if (ball.intent != KickIntent.Pass && ball.intent != KickIntent.ThroughBall &&
                ball.intent != KickIntent.Cross && ball.intent != KickIntent.Shot) return;

            Vector3 bp = ball.transform.position;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity d = all[i];
                if (d == null || d.IsDown || d.TackleCooldown > 0f) continue;
                if (ball.lastKicker != null && d.teamIndex == ball.lastKicker.teamIndex) continue;

                float dist = MathX.Dist2D(d.transform.position, bp);
                float reach = 1.5f + (d.Attributes.height - 1.8f) * 0.8f;
                if (ball.transform.position.y > 2.3f) continue;                  // too high to intercept
                if (dist > reach) continue;

                // does the ball actually travel towards him?
                Vector3 toPlayer = MathX.Flat(d.transform.position - bp);
                if (Vector3.Dot(toPlayer.normalized, MathX.Flat(v).normalized) < 0.25f) continue;

                float quality = d.Attributes.ControlQuality * 0.6f + d.Attributes.positioning / 99f * 0.4f;
                float difficulty = Mathf.Clamp01(speed / 26f);
                bool block = ball.intent == KickIntent.Shot;
                float chance = block ? 0.55f * quality : (0.85f * quality * (1.15f - difficulty));
                chance *= Mathf.Clamp01(1.25f - dist / reach * 0.6f);

                if (Random.value < chance * dt * 12f)
                {
                    Match.MatchStats st = GameRoot.I != null ? GameRoot.I.stats : null;
                    float control = d.Attributes.ControlQuality * (1.1f - difficulty);
                    if (control > 0.55f && Random.value < 0.6f)
                    {
                        ball.SetOwner(d);
                        ball.RegisterTouch(d);
                    }
                    else
                    {
                        Vector3 away = MathX.Flat(bp - d.transform.position).normalized;
                        away = Quaternion.AngleAxis(Random.Range(-55f, 55f), Vector3.up) * away;
                        ball.Kick(away * Mathf.Max(3f, speed * 0.35f) + Vector3.up * 0.7f, Vector3.zero, d, KickIntent.Clearance, null);
                        ball.RegisterTouch(d);
                    }
                    d.TackleCooldown = 0.6f;
                    if (st != null) st.Interception(d);
                    if (GameRoot.I != null && GameRoot.I.match != null && GameRoot.I.match.commentary != null)
                    {
                        if (block) GameRoot.I.match.commentary.OnBlock(d);
                        else GameRoot.I.match.commentary.OnInterception(d);
                    }
                }
            }
        }

        private static void CommentaryFor(PlayerEntity defender, PlayerEntity carrier, bool won)
        {
            Match.MatchEngine me = Match.MatchEngine.I;
            if (me == null || me.commentary == null) return;
            me.commentary.OnTackle(defender, carrier, won);
        }
    }
}
