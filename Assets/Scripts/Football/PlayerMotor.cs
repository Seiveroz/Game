// -----------------------------------------------------------------------------
//  PlayerMotor.cs — how a footballer moves.  A real football game cannot use
//  plain physics for the players (they slide and push each other around), so the
//  motor integrates the movement itself: acceleration, turn rate, sprinting,
//  stamina, soft collision avoidance with the other 21 players and the jump used
//  for headers.  The result is crisp, readable movement that always obeys the
//  player's attributes.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public class PlayerMotor : MonoBehaviour
    {
        [Header("وضعیت")]
        public Vector3 velocity;
        public Vector3 facing = Vector3.forward;
        public float stamina = 100f;
        public float verticalOffset;

        private Vector3 desiredDir;
        private float desiredIntensity;
        private float targetArriveRadius;
        private float jumpVelocity;
        private Vector3 knockVelocity;
        private float stunTimer;
        private PlayerEntity entity;
        private float sepAccumX, sepAccumZ;

        private GameTuning T { get { return GameTuning.I; } }

        public Vector3 Facing { get { return facing; } }
        public float Speed { get { return new Vector2(velocity.x, velocity.z).magnitude; } }
        public Vector3 Velocity { get { return velocity; } }
        public float VerticalOffset { get { return verticalOffset; } }
        public float Stamina01 { get { return Mathf.Clamp01(stamina / 100f); } }
        public bool IsSprinting { get { return desiredIntensity > 0.82f && Stamina01 > 0.2f; } }
        public float MaxSpeed { get { return entity != null ? entity.Attributes.SprintSpeed * MaxSpeedScale : 6f; } }
        public float MaxSpeedScale { get { return 1f; } }

        private void Awake()
        {
            entity = GetComponent<PlayerEntity>();
            if (entity != null && entity.attributes != null) facing = transform.forward;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            GameTuning t = T;
            MovementTuning M = t != null ? t.move : new MovementTuning();

            bool stunned = stunTimer > 0f;
            if (stunned)
            {
                stunTimer -= dt;
                desiredDir = Vector3.zero;
                desiredIntensity = 0f;
            }

            // ---- stamina -----------------------------------------------------
            float staminaEffect = Mathf.Lerp(0.72f, 1f, Stamina01);
            bool canSprint = stamina > (t != null ? t.move.sprintGate : 18f);
            float intensity = canSprint ? desiredIntensity : Mathf.Min(desiredIntensity, 0.72f);
            if (intensity > 0.82f)
                stamina -= M.sprintDrain * dt * Mathf.Clamp01(intensity);
            else
                stamina += M.recovery * dt * (1f - Mathf.Clamp01(Speed / 6f) * 0.6f);
            stamina = Mathf.Clamp(stamina, 0f, M.maxStamina);

            // ---- target velocity --------------------------------------------
            float topSpeed = entity != null ? entity.Attributes.SprintSpeed : 7f;
            float speedBase = Mathf.Lerp(entity != null ? entity.Attributes.JogSpeed : 4.6f, topSpeed, Mathf.Clamp01((intensity - 0.55f) / 0.45f));
            if (intensity <= 0.55f) speedBase = Mathf.Lerp(0f, entity != null ? entity.Attributes.JogSpeed : 4.6f, intensity / 0.55f);
            float wantedSpeed = speedBase * staminaEffect;

            Vector3 wanted = desiredDir.sqrMagnitude > 1e-5f ? desiredDir.normalized * wantedSpeed : Vector3.zero;

            // arrival damping so AI players stop exactly on their spot
            if (desiredDir.sqrMagnitude > 1e-5f && targetArriveRadius > 0f)
            {
                float d = MathX.Dist2D(transform.position, transform.position + desiredDir.normalized * targetArriveRadius);
                float ratio = Mathf.Clamp01(d / Mathf.Max(0.4f, targetArriveRadius));
                wanted *= Mathf.Lerp(0.25f, 1f, ratio);
            }

            // ---- soft collision avoidance (very light, keeps players from stacking)
            Vector3 sep = Separation();
            wanted += sep;

            // ---- acceleration / deceleration ---------------------------------
            float accel = M.acceleration * (entity != null ? entity.Attributes.AccelFactor : 1f);
            float decel = M.deceleration;
            Vector3 diff = wanted - velocity;
            Vector3 change = new Vector3(diff.x, 0f, diff.z);
            float maxChange = (wanted.sqrMagnitude < velocity.sqrMagnitude ? decel : accel) * dt;
            if (change.magnitude > maxChange) change = change.normalized * maxChange;
            velocity += change;
            velocity.y = 0f;

            // knock-back from tackles
            if (knockVelocity.sqrMagnitude > 0.01f)
            {
                velocity += knockVelocity;
                knockVelocity = Vector3.Lerp(knockVelocity, Vector3.zero, dt * 3.2f);
            }

            // ---- integrate -----------------------------------------------------
            Vector3 pos = transform.position + velocity * dt;

            // ---- turn ------------------------------------------------------------
            Vector3 wantedFacing = desiredDir.sqrMagnitude > 1e-5f ? desiredDir.normalized : facing;
            float turnRate = intensity > 0.82f ? M.sprintTurnRate : M.turnRate;
            facing = MathX.Steer(facing, wantedFacing, turnRate, dt);
            transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);

            // ---- jump (headers, celebrations) ------------------------------------
            if (jumpVelocity > 0f || verticalOffset > 0f)
            {
                verticalOffset += jumpVelocity * dt;
                jumpVelocity -= MathX.G * dt * 2.6f;      // games use a snappier jump than real gravity
                if (verticalOffset <= 0f)
                {
                    verticalOffset = 0f;
                    jumpVelocity = 0f;
                }
            }

            // ---- keep him on the pitch -------------------------------------------
            pos = Pitch.Clamp(pos, 7f);
            pos.y = verticalOffset;
            transform.position = pos;
        }

        /// <summary>Push away from very close team mates / opponents so bodies do not merge.</summary>
        private Vector3 Separation()
        {
            sepAccumX = 0f; sepAccumZ = 0f;
            Vector3 myPos = transform.position;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity o = all[i];
                if (o == null || o == entity) continue;
                Vector3 d = myPos - o.transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                const float personalSpace = 1.25f;
                if (dist < personalSpace && dist > 0.0001f)
                {
                    float push = (personalSpace - dist) / personalSpace;
                    sepAccumX += (d.x / dist) * push;
                    sepAccumZ += (d.z / dist) * push;
                }
            }
            if (sepAccumX == 0f && sepAccumZ == 0f) return Vector3.zero;
            Vector3 sep = new Vector3(sepAccumX, 0f, sepAccumZ);
            if (sep.sqrMagnitude > 1f) sep.Normalize();
            return sep * 2.4f;
        }

        // ------------------------------------------------------------------
        //  Movement API
        // ------------------------------------------------------------------
        public void MoveTo(Vector3 worldPoint, float intensity, float arriveRadius = 0f)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            desiredDir = d.sqrMagnitude > 1e-5f ? d.normalized : Vector3.zero;
            desiredIntensity = Mathf.Clamp01(intensity);
            targetArriveRadius = arriveRadius;
        }

        public void MoveDirection(Vector3 dir, float intensity)
        {
            dir.y = 0f;
            desiredDir = dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.zero;
            desiredIntensity = Mathf.Clamp01(intensity);
            targetArriveRadius = 0f;
        }

        public void LookTowards(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-5f)
            {
                desiredDir = desiredDir;      // looking does not change the movement request
                facing = MathX.Steer(facing, d.normalized, 720f, Time.deltaTime);
            }
        }

        public void LookDirection(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-5f) facing = MathX.Steer(facing, dir.normalized, 720f, Time.deltaTime);
        }

        public void Jump(float power)
        {
            if (verticalOffset > 0.02f) return;
            float h = (T != null ? T.header.jumpHeight : 0.62f) * (0.75f + 0.35f * (entity != null ? entity.Attributes.jumping / 99f : 0.5f));
            jumpVelocity = Mathf.Sqrt(2f * MathX.G * 2.6f * h * power);
        }

        public void Knock(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-4f) knockVelocity = direction.normalized * 2.6f;
            stunTimer = 0.55f;
            velocity *= 0.2f;
        }

        public void ResetTo(Vector3 position, Vector3 lookDir)
        {
            transform.position = position;
            velocity = Vector3.zero;
            knockVelocity = Vector3.zero;
            verticalOffset = 0f;
            jumpVelocity = 0f;
            stunTimer = 0f;
            desiredDir = Vector3.zero;
            desiredIntensity = 0f;
            stamina = 100f;
            if (lookDir.sqrMagnitude > 1e-4f)
            {
                facing = lookDir.normalized;
                transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            }
        }
    }
}
