// -----------------------------------------------------------------------------
//  BallController.cs — the ball.  A real Rigidbody is used for collisions with
//  the pitch, goal frames and nets, but gravity, air drag, the Magnus effect
//  (curl) and rolling resistance are integrated manually so the flight of the
//  ball is fully predictable and tunable — this is what makes passes, crosses,
//  whipped free kicks and headed balls behave like a real football.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public enum KickIntent
    {
        None, DribbleTouch, Pass, ThroughBall, Cross, Shot, Clearance, GoalkeeperThrow, KickOff, FreeKick, ThrowIn, GoalKick
    }

    public class BallController : MonoBehaviour
    {
        public static BallController I;

        [Header("ارجاعات")]
        public Rigidbody body;
        public SphereCollider sphere;
        public Transform visual;

        [Header("وضعیت لحظه‌ای")]
        [Tooltip("بازیکنی که در حال دریبل دادن توپ است")]
        public PlayerEntity owner;
        [Tooltip("آخرین بازیکنی که توپ را لمس کرده")]
        public PlayerEntity lastTouch;
        public PlayerEntity lastKicker;
        public KickIntent intent = KickIntent.None;
        [Tooltip("بازیکنی که پاس/سانتر برای او فرستاده شده")]
        public PlayerEntity intendedReceiver;
        [Tooltip("تیمی که صاحب توپ است (۰/۱) - برای آمار مالکیت")]
        public int possessionTeam = -1;
        public float ownerTime;

        public float timeSinceKick;
        public float timeSinceTouch;

        private Vector3 spin;                 // rad/s, used for the Magnus force and the visual roll
        private Rigidbody rb;
        private bool frozen;
        private float radius = Pitch.BallRadius;
        private GameTuning T { get { return GameTuning.I; } }

        public Vector3 Velocity { get { return Rb.Velocity(rb); } }
        public Vector3 Position { get { return transform.position; } }
        public Vector3 Spin { get { return spin; } }
        public bool IsFrozen { get { return frozen; } }
        public float Speed { get { return Rb.Velocity(rb).magnitude; } }
        public float Height { get { return transform.position.y; } }
        public bool IsAirborne { get { return transform.position.y > radius * 1.6f; } }

        /// <summary>Human readable "who has the ball" for the HUD / commentary.</summary>
        public PlayerEntity ControllingPlayer { get { return owner; } }

        private void Awake()
        {
            I = this;
            rb = body;
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (sphere == null) sphere = GetComponent<SphereCollider>();
            if (T != null) radius = Pitch.BallRadius;
            rb.useGravity = false;
            rb.mass = T != null ? T.ball.mass : 0.43f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Rb.SetDrag(rb, 0f);
            Rb.SetAngularDrag(rb, 0.05f);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (frozen) return;

            timeSinceKick += dt;
            timeSinceTouch += dt;
            if (owner != null) ownerTime += dt; else ownerTime = 0f;

            Vector3 v = Rb.Velocity(rb);
            float speed = v.magnitude;

            // ---- gravity -----------------------------------------------------
            Vector3 acc = new Vector3(0f, -MathX.G * (T != null ? 1f : 1f), 0f);

            // ---- air drag (quadratic) ---------------------------------------
            if (speed > 0.01f)
            {
                // F = -k * |v| * v   ->   a = F / m   (k = 0.5*rho*Cd*A, tuned for a size 5 ball)
                float dragK = T != null ? T.ball.airDrag : 0.0135f;
                Vector3 dragA = -v * (speed * dragK / Mathf.Max(0.05f, rb.mass));
                acc += dragA;
            }

            // ---- Magnus (curl / dip) ----------------------------------------
            if (spin.sqrMagnitude > 0.01f && speed > 1f)
            {
                Vector3 magnusA = Vector3.Cross(spin, v) * (T != null ? T.ball.magnus : 0.0032f);
                acc += magnusA;
            }

            bool grounded = transform.position.y <= radius + 0.06f && Mathf.Abs(v.y) < 1.2f;

            // ---- rolling resistance on grass --------------------------------
            if (grounded)
            {
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                float fs = flat.magnitude;
                if (fs > 0.02f)
                {
                    float crr = T != null ? T.ball.rollFriction : 0.12f;
                    Vector3 decel = -flat.normalized * (crr * MathX.G);
                    if (decel.magnitude * dt > fs) decel = -flat / dt;
                    acc += decel;
                }
                else
                {
                    // kill the last bit of sliding so the ball truly stops
                    Rb.SetVelocity(rb, new Vector3(v.x * 0.5f, v.y, v.z * 0.5f));
                }
                // spin bleeds off on the ground
                spin = Vector3.Lerp(spin, Vector3.zero, dt * 0.9f);
            }
            else
            {
                spin = Vector3.Lerp(spin, spin * 0.999f, dt);
            }

            Rb.SetVelocity(rb, v + acc * dt);

            // ---- visual roll -------------------------------------------------
            rb.angularVelocity = spin * (T != null ? T.ball.visualSpinFactor : 1f);

            UpdatePossession(dt);
        }

        // ------------------------------------------------------------------
        //  Possession model
        // ------------------------------------------------------------------
        private void UpdatePossession(float dt)
        {
            if (owner != null)
            {
                // the dribbler keeps the ball until somebody takes it away or it runs away
                float d = MathX.Dist2D(owner.transform.position, transform.position);
                if (d > 3.0f || Mathf.Abs(transform.position.y) > 1.35f)
                {
                    owner = null;
                }
                return;
            }

            // find the best claim among nearby players
            PlayerEntity best = null;
            float bestScore = float.MaxValue;
            List<PlayerEntity> all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity p = all[i];
                if (p == null || p.IsDown) continue;
                if (p.TouchCooldown > 0f) continue;
                float d = MathX.Dist2D(p.transform.position, transform.position);
                float reach = T != null ? T.dribble.controlRadius : 1.15f;
                reach *= (p.IsGoalkeeper ? 1.6f : 1f);
                if (d > reach) continue;
                if (transform.position.y > 1.4f * p.Attributes.HeightFactor) continue;

                float score = d;
                if (intendedReceiver == p) score -= 0.45f;             // the pass was aimed at him
                if (lastTouch == p) score -= 0.1f;
                if (p.FacingBallDot < 0f) score += 0.35f;              // facing away = harder to control
                if (score < bestScore) { bestScore = score; best = p; }
            }

            if (best != null && timeSinceKick > 0.05f)
            {
                float speed = Speed;
                float quality = best.Attributes.ControlQuality * (best.IsGoalkeeper ? 1.25f : 1f);
                float difficulty = Mathf.Clamp01(speed / 26f) * 0.75f + Mathf.Clamp01(Height / 2.2f) * 0.25f;
                float chance = Mathf.Clamp01(quality * 1.35f - difficulty + 0.35f);
                if (Random.value < chance)
                {
                    SetOwner(best);
                }
                else
                {
                    // the ball bounces off him — a mistimed control
                    Vector3 away = (transform.position - best.transform.position).normalized;
                    Rb.SetVelocity(rb, away * Mathf.Max(2.5f, speed * 0.45f) + Vector3.up * 0.8f);
                    RegisterTouch(best);
                    spin = Vector3.zero;
                }
            }
        }

        public void SetOwner(PlayerEntity p)
        {
            owner = p;
            ownerTime = 0f;
            if (p != null)
            {
                bool wasLoose = owner != p;
                RegisterTouch(p);
                possessionTeam = p.teamIndex;
                intent = KickIntent.DribbleTouch;
                intendedReceiver = null;
                // ---- first touch: a player needs a moment to kill the ball ----
                // The better his control, the shorter it is.  While it lasts the
                // brain will not kick, so a pass is always visibly received before
                // it is played on again.
                GameTuning t = GameTuning.I;
                float baseTouch = t != null ? t.ball.firstTouchTime : 0.16f;
                float spread = t != null ? t.ball.firstTouchSpread : 0.30f;
                p.controlTimer = (wasLoose ? baseTouch : baseTouch * 0.4f) + spread * (1f - p.Attributes.ControlQuality);
                p.commitTimer = 0f;
                p.commitChoice = 0;
                // the player takes the pace off the ball when he receives it
                Rb.SetVelocity(rb, Rb.Velocity(rb) * 0.55f);
            }
        }

        public void ClearOwner()
        {
            owner = null;
        }

        public void RegisterTouch(PlayerEntity p)
        {
            lastTouch = p;
            timeSinceTouch = 0f;
            if (p != null) possessionTeam = p.teamIndex;
        }

        // ------------------------------------------------------------------
        //  Kicking
        // ------------------------------------------------------------------
        public void Kick(Vector3 velocity, Vector3 spinVector, PlayerEntity kicker, KickIntent kickIntent, PlayerEntity receiver = null)
        {
            if (frozen) return;
            KickInternal(velocity, spinVector, kicker, kickIntent, receiver);
        }

        private void KickInternal(Vector3 velocity, Vector3 spinVector, PlayerEntity kicker, KickIntent kickIntent, PlayerEntity receiver)
        {
            if (kicker != null)
            {
                kicker.TouchCooldown = T != null ? T.dribble.touchCooldown : 0.26f;
                RegisterTouch(kicker);
                lastKicker = kicker;
            }
            owner = null;
            intent = kickIntent;
            intendedReceiver = receiver;
            timeSinceKick = 0f;
            spin = spinVector;
            Rb.SetVelocity(rb, velocity);
            // lift the ball off the ground a touch so it does not scrape the pitch
            if (velocity.y > 0.2f) transform.position += new Vector3(0f, 0.02f, 0f);
        }

        /// <summary>Used by the AI and the human player to nudge the ball while dribbling.</summary>
        public void DribbleTouch(PlayerEntity player, Vector3 direction, float power)
        {
            float touchDist = power;                    // metres the ball should travel
            float time = Mathf.Max(0.1f, T != null ? T.dribble.touchInterval : 0.34f);
            Vector3 dir = direction;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-5f) dir = player.Facing;
            dir.Normalize();
            float speed = Mathf.Clamp(touchDist / time, 2.5f, 13f);
            float error = (1f - player.Attributes.ControlQuality) * (T != null ? T.dribble.baseError : 0.16f);
            float a = Random.Range(-1f, 1f) * error * 14f;                     // degrees
            dir = Quaternion.AngleAxis(a, Vector3.up) * dir;
            Vector3 vel = dir * speed;
            vel.y = 0.15f;
            KickInternal(vel, Vector3.Cross(Vector3.up, dir) * -6f, player, KickIntent.DribbleTouch, null);
            owner = player;                            // the ball stays "his" right after the touch
            ownerTime = 0f;
        }

        /// <summary>Ball position predicted 't' seconds into the future (used by the AI).</summary>
        public Vector3 Predict(float t)
        {
            Vector3 v = Rb.Velocity(rb);
            Vector3 p = transform.position;
            Vector3 p2 = p + v * t + new Vector3(0f, -0.5f * MathX.G * t * t, 0f);
            if (p2.y < radius) p2.y = radius;
            return p2;
        }

        /// <summary>Time until the ball reaches a given height on its way down (or up).</summary>
        public float TimeToHeight(float y)
        {
            Vector3 v = Rb.Velocity(rb);
            float dy = y - transform.position.y;
            float disc = v.y * v.y - 2f * MathX.G * dy;
            if (disc < 0f) return -1f;
            float sq = Mathf.Sqrt(disc);
            float t1 = (v.y + sq) / MathX.G;         // coming down through the height
            return t1 > 0f ? t1 : -1f;
        }

        // ------------------------------------------------------------------
        //  Freezing (restarts, goal celebrations, replays)
        // ------------------------------------------------------------------
        public void FreezeAt(Vector3 position)
        {
            frozen = true;
            rb.isKinematic = true;
            transform.position = position;
            spin = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            owner = null;
        }

        public void Release(Vector3 velocity)
        {
            frozen = false;
            rb.isKinematic = false;
            Rb.SetVelocity(rb, velocity);
            Rb.SetDrag(rb, 0f);
        }

        public void ResetToCentre()
        {
            FreezeAt(new Vector3(0f, radius, 0f));
            intent = KickIntent.None;
            owner = null;
            lastKicker = null;
            intendedReceiver = null;
            possessionTeam = -1;
        }

        /// <summary>A player's body deflects the ball (players have no physical colliders).</summary>
        public void DeflectOffPlayer(PlayerEntity p, float speed)
        {
            Vector3 away = transform.position - p.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = p.Facing;
            away.Normalize();
            Rb.SetVelocity(rb, away * Mathf.Max(1.5f, speed * 0.4f) + Vector3.up * 0.6f);
            spin = Vector3.zero;
            RegisterTouch(p);
            owner = null;
        }
    }
}
