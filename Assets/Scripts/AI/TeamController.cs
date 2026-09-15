// -----------------------------------------------------------------------------
//  TeamController.cs — the TEAM BRAIN.
//
//  This is the class that stops the classic "all 10 players run at the ball"
//  behaviour.  Every frame it decides, for the whole team at once:
//
//    * PHASE           in possession / out of possession / loose ball / set piece
//    * CHASE PERMITS   exactly ONE player is allowed to press the ball carrier,
//                      a SECOND one covers behind him, and — only when the ball
//                      is genuinely free — up to three players may chase it.
//                      Everybody else is *forbidden* to run at the ball and must
//                      instead hold the shape, mark or offer a passing option.
//    * DEFENSIVE LINE  how high the back four stands, how compact the block is,
//                      and where the offside line is.
//    * MARKING         who marks which opponent (greedy assignment, defenders and
//                      midfielders only).
//    * COUNTER PRESS   after losing the ball, the 2-3 closest players may press
//                      for a few seconds to win it straight back.
//
//  PlayerBrain only executes what this class allows — that is why the team keeps
//  its shape no matter where the ball goes.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.Util;

namespace FootballLife.AI
{
    public class TeamController : MonoBehaviour
    {
        [Header("هویت تیم")]
        public int teamIndex;
        public TeamSetup setup;
        public FormationData formation;
        public TacticsData tactics;

        [Header("بازیکنان")]
        public readonly List<PlayerEntity> players = new List<PlayerEntity>(11);
        public PlayerEntity goalkeeper;
        public Goalkeeper keeper;

        [Header("وضعیت بازی (خودکار)")]
        public Phase phase = Phase.LooseBall;
        public bool inPossession;
        public bool ballInFlight;
        public PlayerEntity presser;
        public PlayerEntity cover;
        public PlayerEntity firstChaser;
        public readonly List<PlayerEntity> looseChasers = new List<PlayerEntity>(4);
        public float counterPressTimer;
        public float ballProgress;
        public Vector3 blockCentre;
        public float defensiveLineX;
        public float offsideLimitX;
        public float blockShiftX;
        public float possessionTime;

        public enum Phase { InPossession, OutOfPossession, LooseBall, SetPiece }

        private readonly Dictionary<PlayerEntity, PlayerEntity> marks = new Dictionary<PlayerEntity, PlayerEntity>(16);
        private readonly List<PlayerEntity> sorted = new List<PlayerEntity>(11);
        private float tickTimer;
        private static readonly List<PlayerEntity> tmpOpponents = new List<PlayerEntity>(11);

        private GameTuning T { get { return GameTuning.I; } }
        public float AttackDir { get { return Pitch.AttackDir(teamIndex); } }
        public int OpponentIndex { get { return 1 - teamIndex; } }
        public bool Owns(PlayerEntity p) { return p != null && p.teamIndex == teamIndex; }

        // ------------------------------------------------------------------
        public void Setup(TeamSetup teamSetup, FormationType formationType)
        {
            setup = teamSetup;
            formation = FormationData.Get(formationType);
            tactics = TacticsData.For(teamSetup.style);
        }

        public void AddPlayer(PlayerEntity p, int slot)
        {
            p.slotIndex = slot;
            p.team = this;
            if (!players.Contains(p)) players.Add(p);
            if (formation != null && slot >= 0 && slot < formation.Count)
                p.attributes.role = formation.slots[slot].role;
            if (p.attributes.role == Role.GK)
            {
                goalkeeper = p;
                keeper = p.GetComponent<Goalkeeper>();
            }
        }

        public void SetFormation(FormationType type)
        {
            formation = FormationData.Get(type);
            for (int i = 0; i < players.Count; i++)
                if (i < formation.Count) players[i].attributes.role = formation.slots[i].role;
        }

        public FormationSlot SlotOf(PlayerEntity p)
        {
            if (formation == null || p == null) return null;
            if (p.slotIndex < 0 || p.slotIndex >= formation.Count) return null;
            return formation.slots[p.slotIndex];
        }

        // ------------------------------------------------------------------
        //  MAIN TICK
        // ------------------------------------------------------------------
        public void Tick(float dt)
        {
            BallController ball = BallController.I;
            if (ball == null) return;

            Vector3 bp = ball.transform.position;
            ballProgress = Pitch.AttackProgress(bp, teamIndex);

            bool weOwn = ball.owner != null && ball.owner.teamIndex == teamIndex;
            bool theyOwn = ball.owner != null && ball.owner.teamIndex != teamIndex;
            ballInFlight = ball.owner == null && ball.intent != KickIntent.None &&
                           (ball.intent == KickIntent.Pass || ball.intent == KickIntent.ThroughBall ||
                            ball.intent == KickIntent.Cross || ball.intent == KickIntent.Shot ||
                            ball.intent == KickIntent.Clearance || ball.intent == KickIntent.GoalkeeperThrow);
            bool lastTouchOurs = ball.lastTouch != null && ball.lastTouch.teamIndex == teamIndex;

            if (weOwn) phase = Phase.InPossession;
            else if (theyOwn) phase = Phase.OutOfPossession;
            else if (ball.owner == null && ballInFlight) phase = lastTouchOurs ? Phase.InPossession : Phase.OutOfPossession;
            else phase = Phase.LooseBall;

            inPossession = phase == Phase.InPossession;

            // counter press window right after losing the ball
            if (theyOwn && lastTouchOurs) counterPressTimer = 3.2f;
            if (counterPressTimer > 0f) counterPressTimer -= dt;
            if (weOwn) possessionTime += dt; else possessionTime = 0f;

            // the whole tick after this only needs to run a few times per second
            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                tickTimer = 0.12f;
                ComputeShape(bp);
            }

            ComputeChasePermits(bp);
            ApplyPermitsToPlayers();
        }

        /// <summary>Where the team block is, how high the line is, who is offside.</summary>
        private void ComputeShape(Vector3 ballPos)
        {
            float dir = AttackDir;
            float ownGoalX = Pitch.OwnGoal(teamIndex).x;

            // ---- block position ------------------------------------------------
            float ballFromOurGoal = Mathf.Clamp01((ballPos.x * dir + Pitch.HalfLength) / Pitch.Length);
            float shiftMax = Pitch.Length * 0.40f;
            float wanted = (ballFromOurGoal - 0.5f) * Pitch.Length * 0.85f;
            blockShiftX = Mathf.Clamp(wanted, -shiftMax, shiftMax);

            // when defending, the block must sit between the ball and our goal
            if (!inPossession)
            {
                float spaceBehindBall = (ballPos.x - ownGoalX) * dir;
                blockShiftX = Mathf.Min(blockShiftX, Mathf.Max(-shiftMax, spaceBehindBall - Pitch.Length * 0.22f));
            }

            blockCentre = new Vector3(ownGoalX + dir * (Pitch.Length * 0.5f + blockShiftX), 0f, ballPos.z * 0.45f);

            // ---- defensive line --------------------------------------------------
            float lineHeight = tactics != null ? tactics.lineHeight : 0.4f;
            // pressing high = the line follows the press
            if (!inPossession) lineHeight = Mathf.Lerp(lineHeight * 0.75f, lineHeight * 1.25f, Mathf.Clamp01(1f - ballFromOurGoal * 1.4f));
            float lineX = ownGoalX + dir * Pitch.Length * Mathf.Clamp(lineHeight, 0.12f, 0.8f);
            // never in front of the ball by more than a few metres
            float ballLimit = ballPos.x + dir * 1.5f;
            lineX = dir > 0f ? Mathf.Min(lineX, ballLimit) : Mathf.Max(lineX, ballLimit);
            // never behind our own penalty spot
            float minLine = ownGoalX + dir * Pitch.PenaltyAreaDepth * 0.85f;
            lineX = dir > 0f ? Mathf.Max(lineX, minLine) : Mathf.Min(lineX, minLine);
            defensiveLineX = lineX;

            // ---- offside line for our attack (opponent's second last defender) ----
            offsideLimitX = OppositeOffsideLine();
        }

        /// <summary>The x of the opponent's second-last defender — attackers may not go beyond it.</summary>
        public float OppositeOffsideLine()
        {
            TeamController opp = GameRoot.I != null ? GameRoot.I.OpponentOf(this) : null;
            BallController ball = BallController.I;
            float dir = AttackDir;
            float ballX = ball != null ? ball.transform.position.x : 0f;

            if (opp == null || opp.players.Count < 2) return dir > 0f ? 1000f : -1000f;

            // second highest (dir>0) / second lowest (dir<0) x among the opponents
            float best1 = dir > 0f ? float.MinValue : float.MaxValue;
            float best2 = best1;
            for (int i = 0; i < opp.players.Count; i++)
            {
                PlayerEntity o = opp.players[i];
                if (o == null) continue;
                float x = o.transform.position.x;
                if (dir > 0f)
                {
                    if (x > best1) { best2 = best1; best1 = x; }
                    else if (x > best2) best2 = x;
                }
                else
                {
                    if (x < best1) { best2 = best1; best1 = x; }
                    else if (x < best2) best2 = x;
                }
            }
            if (best2 == float.MinValue || best2 == float.MaxValue) best2 = ballX;
            // the offside line is the further of (second last defender, the ball)
            return dir > 0f ? Mathf.Max(best2, ballX) : Mathf.Min(best2, ballX);
        }

        // ------------------------------------------------------------------
        //  CHASE PERMITS  —  the heart of "do not all run at the ball"
        // ------------------------------------------------------------------
        private void ComputeChasePermits(Vector3 ballPos)
        {
            GameTuning t = T;
            AiTuning ai = t != null ? t.ai : new AiTuning();
            DefendTuning df = t != null ? t.defend : new DefendTuning();

            presser = null;
            cover = null;
            firstChaser = null;
            looseChasers.Clear();

            BallController ball = BallController.I;
            float pressRadius = df.pressRadius * (tactics != null ? Mathf.Lerp(0.55f, 1.35f, tactics.pressIntensity) : 1f);
            // How many players may hunt the ball — never more than three, whatever
            // the situation.  This is the rule that stops a whole team chasing the
            // ball like children; everybody else keeps his position and marks.
            const int MaxChasers = 3;
            int budget = inPossession ? 1
                       : (phase == Phase.LooseBall ? ai.maxChasersLoose : (tactics != null ? tactics.maxPressers : 2));
            if (!inPossession)
            {
                float progressForAttacker = Pitch.AttackProgress(ballPos, 1 - teamIndex);
                if (progressForAttacker < 0.28f) budget = 1;   // no chase deep inside their own third
                if (Pitch.InsidePenaltyArea(ballPos, teamIndex)) budget = Mathf.Max(budget, 2);
            }
            if (counterPressTimer > 0f) budget = Mathf.Max(budget, 2);
            int maxPressers = Mathf.Clamp(budget, 1, MaxChasers);

            // Ball position used for the decision: where it will be in a moment
            Vector3 ballSoon = ball != null ? ball.Predict(0.35f) : ballPos;

            // ---- build a sorted candidate list (outfield players only) ----------
            sorted.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                PlayerEntity p = players[i];
                if (p == null || p == goalkeeper || p.IsDown) continue;
                sorted.Add(p);
            }
            sorted.Sort(CompareByChasePriority(ballSoon));

            if (inPossession)
            {
                // In possession nobody runs at his own ball carrier.  If the ball is
                // travelling to us, only the intended receiver (or the single closest
                // player) is allowed to go and collect it.
                if (ball != null && ball.owner == null && ballInFlight)
                {
                    PlayerEntity receiver = ball.intendedReceiver;
                    if (receiver != null && receiver.teamIndex == teamIndex)
                    {
                        firstChaser = receiver;
                    }
                    else if (sorted.Count > 0)
                    {
                        firstChaser = sorted[0];
                    }
                    // a second player may support if the ball is genuinely loose (rebounds)
                    if (firstChaser != null && ball.intent == KickIntent.Clearance)
                    {
                        for (int i = 0; i < sorted.Count && looseChasers.Count < MaxChasers; i++)
                            if (sorted[i] != firstChaser) looseChasers.Add(sorted[i]);
                    }
                }
                return;
            }

            // ---- out of possession / loose ball --------------------------------
            bool loose = phase == Phase.LooseBall;
            int budget = maxPressers;

            for (int i = 0; i < sorted.Count && looseChasers.Count < budget; i++)
            {
                PlayerEntity p = sorted[i];
                float d = MathX.Dist2D(p.transform.position, ballSoon);

                // an attacker at the far end of the pitch does not run 60 metres to press
                FormationSlot slot = SlotOf(p);
                float roleFreedom = slot != null ? slot.attackingFreedom : 0.5f;
                float extra = Mathf.Lerp(6f, -8f, roleFreedom);          // defenders press more willingly
                if (d > pressRadius + extra && !loose) continue;

                if (looseChasers.Count == 0)
                {
                    presser = p;
                    firstChaser = p;
                    looseChasers.Add(p);
                }
                else if (looseChasers.Count == 1 && !loose)
                {
                    cover = p;
                    looseChasers.Add(p);
                }
                else
                {
                    looseChasers.Add(p);
                }
            }

            // if the man in possession is being pressed, everybody else must NOT
            // leave the shape: mark, cover space, or hold the line.
            if (counterPressTimer > 0f)
            {
                int extra = 0;
                for (int i = 0; i < sorted.Count && extra < 2 && looseChasers.Count < MaxChasers; i++)
                {
                    PlayerEntity p = sorted[i];
                    if (looseChasers.Contains(p)) continue;
                    if (MathX.Dist2D(p.transform.position, ballSoon) > df.pressRadius * 0.8f) continue;
                    looseChasers.Add(p);
                    extra++;
                }
            }
        }

        private Comparison<PlayerEntity> CompareByChasePriority(Vector3 ballSoon)
        {
            return delegate (PlayerEntity a, PlayerEntity b)
            {
                float da = ChaseScore(a, ballSoon);
                float db = ChaseScore(b, ballSoon);
                return da.CompareTo(db);
            };
        }

        /// <summary>Lower = better candidate to go to the ball.</summary>
        private float ChaseScore(PlayerEntity p, Vector3 ballSoon)
        {
            float d = MathX.Dist2D(p.transform.position, ballSoon);
            FormationSlot slot = SlotOf(p);
            if (slot != null)
            {
                // defensive players and central midfielders recover/press first
                if (slot.role == Role.CB || slot.role == Role.DM || slot.role == Role.CM) d *= 0.85f;
                if (slot.role == Role.ST) d *= 1.25f;
                if (slot.role == Role.AM || slot.role == Role.LW || slot.role == Role.RW) d *= 1.12f;
            }
            // a fast player closes the gap faster
            d -= (p.Attributes.pace - 60) * 0.03f;
            if (p.IsSprinting) d -= 1.2f;
            return d;
        }

        private void ApplyPermitsToPlayers()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PlayerEntity p = players[i];
                if (p == null) continue;
                p.chasePermit = looseChasers.Contains(p);
                p.isPresser = p == presser;
                p.isCover = p == cover;
                PlayerEntity mark;
                p.markTarget = marks.TryGetValue(p, out mark) ? mark : null;
            }
        }

        // ------------------------------------------------------------------
        //  MARKING
        // ------------------------------------------------------------------
        public void ComputeMarking()
        {
            marks.Clear();
            if (inPossession) { return; }

            TeamController opp = GameRoot.I != null ? GameRoot.I.OpponentOf(this) : null;
            if (opp == null) return;

            GameTuning t = T;
            float markRadius = t != null ? t.defend.markRadius : 14f;
            BallController ball = BallController.I;
            PlayerEntity carrier = ball != null ? ball.owner : null;

            // threats: opponents that are dangerous (advanced, close to our goal)
            tmpOpponents.Clear();
            for (int i = 0; i < opp.players.Count; i++)
            {
                PlayerEntity o = opp.players[i];
                if (o == null || o == opp.goalkeeper) continue;
                if (o == carrier) continue;
                tmpOpponents.Add(o);
            }
            tmpOpponents.Sort(delegate (PlayerEntity a, PlayerEntity b)
            {
                return Threat(a).CompareTo(Threat(b));
            });

            List<PlayerEntity> freeDefenders = new List<PlayerEntity>(8);
            for (int i = 0; i < players.Count; i++)
            {
                PlayerEntity p = players[i];
                if (p == null || p == goalkeeper) continue;
                if (looseChasers.Contains(p)) continue;                  // he is pressing, not marking
                FormationSlot slot = SlotOf(p);
                if (slot == null) continue;
                bool defensiveRole = slot.role == Role.CB || slot.role == Role.LB || slot.role == Role.RB ||
                                     slot.role == Role.DM || slot.role == Role.CM;
                if (!defensiveRole) continue;
                freeDefenders.Add(p);
            }

            for (int i = 0; i < tmpOpponents.Count; i++)
            {
                PlayerEntity attacker = tmpOpponents[i];
                if (freeDefenders.Count == 0) break;

                // only mark players that are actually in our half / dangerous
                float progress = Pitch.AttackProgress(attacker.transform.position, opp.teamIndex);
                if (progress < 0.45f && !Pitch.InsidePenaltyArea(attacker.transform.position, teamIndex)) continue;

                int bestIdx = -1;
                float bestD = float.MaxValue;
                for (int j = 0; j < freeDefenders.Count; j++)
                {
                    float d = MathX.Dist2D(freeDefenders[j].transform.position, attacker.transform.position);
                    if (d < bestD && d < markRadius) { bestD = d; bestIdx = j; }
                }
                if (bestIdx < 0) continue;

                PlayerEntity marker = freeDefenders[bestIdx];
                freeDefenders.RemoveAt(bestIdx);
                marks[marker] = attacker;
            }
        }

        private float Threat(PlayerEntity o)
        {
            float goalDistance = MathX.Dist2D(o.transform.position, Pitch.OwnGoal(teamIndex));
            float advanced = Pitch.AttackProgress(o.transform.position, o.teamIndex);
            float speed = o.Attributes.pace / 99f;
            float finish = o.Attributes.finishing / 99f;
            return -(goalDistance * 0.4f) + advanced * 30f + speed * 8f + finish * 10f;
        }

        // ------------------------------------------------------------------
        //  HELPERS USED BY THE BRAIN
        // ------------------------------------------------------------------
        public bool HasChasePermit(PlayerEntity p)
        {
            if (p == null) return false;
            if (p == goalkeeper) return false;                       // keepers have their own logic
            if (p == presser || p == cover || p == firstChaser) return true;
            return looseChasers.Contains(p);
        }

        /// <summary>World position of a formation slot for the current ball situation.</summary>
        public Vector3 SlotWorldPosition(FormationSlot slot)
        {
            if (slot == null) return Vector3.zero;
            BallController ball = BallController.I;
            Vector3 ballPos = ball != null ? ball.transform.position : Vector3.zero;
            float dir = AttackDir;
            float ownGoalX = Pitch.OwnGoal(teamIndex).x;

            float x = ownGoalX + dir * slot.x * Pitch.Length + blockShiftX;
            float widthFactor = inPossession
                ? (tactics != null ? tactics.attackWidth : 1f)
                : (tactics != null ? tactics.defendWidth : 0.8f);

            float z = slot.z * Pitch.HalfWidth * widthFactor;

            // defending: the block slides towards the ball side (compactness)
            if (!inPossession)
            {
                float slide = Mathf.Clamp(ballPos.z - z, -12f, 12f) * (1f - slot.holdWidth) * 0.35f;
                z += slide;
            }

            // defenders must respect the defensive line
            if (!inPossession && (slot.role == Role.CB || slot.role == Role.LB || slot.role == Role.RB))
            {
                x = dir > 0f ? Mathf.Min(x, defensiveLineX) : Mathf.Max(x, defensiveLineX);
            }

            x = Mathf.Clamp(x, -Pitch.HalfLength + 0.5f, Pitch.HalfLength - 0.5f);
            z = Mathf.Clamp(z, -Pitch.HalfWidth + 0.4f, Pitch.HalfWidth - 0.4f);
            return new Vector3(x, 0f, z);
        }

        /// <summary>The team's overall "urgency" — used to decide sprinting without the ball.</summary>
        public float Urgency(PlayerEntity p)
        {
            if (p == goalkeeper) return 0.2f;
            if (HasChasePermit(p)) return 1f;
            if (inPossession) return 0.55f;
            return 0.75f;
        }
    }
}
