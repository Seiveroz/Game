// -----------------------------------------------------------------------------
//  Pitch.cs — the geometry of a real football pitch (metres).  Everything in
//  the game (AI zones, crosses, offside line, goal detection) refers to these
//  constants so the pitch is always consistent.
//
//      +X  = towards the AWAY goal (team B defends +X)
//      -X  = towards the HOME goal (team A defends -X)
//      +Z  = one touchline, -Z = the other touchline
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Core
{
    public static class Pitch
    {
        public const float Length = 105f;          // goal line to goal line
        public const float Width = 68f;            // touchline to touchline
        public const float HalfLength = Length * 0.5f;   // 52.5
        public const float HalfWidth = Width * 0.5f;     // 34
        public const float GoalWidth = 7.32f;
        public const float GoalHeight = 2.44f;
        public const float GoalDepth = 2.0f;
        public const float GoalPostRadius = 0.06f;
        public const float PenaltyAreaDepth = 16.5f;
        public const float PenaltyAreaWidth = 40.32f;
        public const float GoalAreaDepth = 5.5f;
        public const float GoalAreaWidth = 18.32f;
        public const float PenaltySpot = 11f;
        public const float CentreCircleRadius = 9.15f;
        public const float CornerArcRadius = 1f;
        public const float LineWidth = 0.12f;
        public const float BallRadius = 0.11f;
        public const float GrassMarginX = 9f;      // grass around the lines
        public const float GrassMarginZ = 7f;

        /// <summary>+1 in the first half, -1 in the second half: the teams change ends.</summary>
        public static float Flip = 1f;
        /// <summary>Direction the given team is attacking right now.</summary>
        public static float AttackDir(int teamIndex) { return (teamIndex == 0 ? 1f : -1f) * Flip; }

        public static Vector3 Centre { get { return Vector3.zero; } }
        public static Vector3 PlusXGoal { get { return new Vector3(HalfLength, 0f, 0f); } }
        public static Vector3 MinusXGoal { get { return new Vector3(-HalfLength, 0f, 0f); } }

        /// <summary>The goal the given team is attacking.</summary>
        public static Vector3 AttackGoal(int teamIndex) { return AttackDir(teamIndex) > 0f ? PlusXGoal : MinusXGoal; }
        /// <summary>The goal the given team is defending.</summary>
        public static Vector3 OwnGoal(int teamIndex) { return AttackDir(teamIndex) > 0f ? MinusXGoal : PlusXGoal; }

        public static bool InsideField(Vector3 p, float margin = 0f)
        {
            return Mathf.Abs(p.x) <= HalfLength + margin && Mathf.Abs(p.z) <= HalfWidth + margin;
        }

        /// <summary>Clamp a point back inside the pitch (used as AI safety net).</summary>
        public static Vector3 Clamp(Vector3 p, float margin = 1.5f)
        {
            p.x = Mathf.Clamp(p.x, -HalfLength - margin, HalfLength + margin);
            p.z = Mathf.Clamp(p.z, -HalfWidth - margin, HalfWidth + margin);
            return p;
        }

        /// <summary>Is this point inside the penalty area of the given team?</summary>
        public static bool InsidePenaltyArea(Vector3 p, int defendingTeam)
        {
            float goalX = OwnGoal(defendingTeam).x;
            float dir = AttackDir(defendingTeam);        // inward direction
            float dx = (p.x - goalX) * dir;
            return dx >= 0f && dx <= PenaltyAreaDepth && Mathf.Abs(p.z) <= PenaltyAreaWidth * 0.5f;
        }

        public static bool InsideGoalArea(Vector3 p, int defendingTeam)
        {
            float goalX = OwnGoal(defendingTeam).x;
            float dir = AttackDir(defendingTeam);
            float dx = (p.x - goalX) * dir;
            return dx >= 0f && dx <= GoalAreaDepth && Mathf.Abs(p.z) <= GoalAreaWidth * 0.5f;
        }

        /// <summary>How wide is the point (0 = centre, 1 = touchline).</summary>
        public static float WidthRatio(Vector3 p) { return Mathf.Clamp01(Mathf.Abs(p.z) / HalfWidth); }
        /// <summary>How advanced is the point in the attack direction (0 = own goal, 1 = opponent goal).</summary>
        public static float AttackProgress(Vector3 p, int team)
        {
            return Mathf.Clamp01((p.x * AttackDir(team) + HalfLength) / Length);
        }

        /// <summary>Is the ball inside the goal mouth of the given (defending) team?</summary>
        public static bool IsGoal(Vector3 ballPos, int defendingTeam)
        {
            float goalLine = OwnGoal(defendingTeam).x;
            float dir = AttackDir(defendingTeam);
            bool crossed = dir > 0f ? ballPos.x < goalLine + BallRadius * 0.4f
                                    : ballPos.x > goalLine - BallRadius * 0.4f;
            return crossed && Mathf.Abs(ballPos.z) < GoalWidth * 0.5f && ballPos.y < GoalHeight;
        }
    }
}
