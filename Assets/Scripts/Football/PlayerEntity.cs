// -----------------------------------------------------------------------------
//  PlayerEntity.cs — one footballer.  It ties together his data sheet
//  (PlayerAttributes), his body + animation (PlayerRig), his movement
//  (PlayerMotor) and his brain (PlayerBrain for AI players, PlayerInputController
//  for the human one).  All systems (dribbling, passing, headers, tackles)
//  talk to players through this class.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;
using FootballLife.AI;

namespace FootballLife.Football
{
    public class PlayerEntity : MonoBehaviour
    {
        public static readonly List<PlayerEntity> All = new List<PlayerEntity>(32);

        [Header("هویت")]
        public int teamIndex;
        public int shirtNumber = 10;
        public PlayerAttributes attributes = new PlayerAttributes();
        public bool isHuman;

        [Header("اجزا")]
        public PlayerMotor motor;
        public PlayerRig rig;

        [Header("وضعیت")]
        [Tooltip("زمانی که بازیکن زمین‌خورده یا متوقف است")]
        public float downTimer;
        [System.NonSerialized] public float controlTimer;   // first touch: no kick until this runs out
        [System.NonSerialized] public float commitTimer;    // how long the current action is committed to
        [System.NonSerialized] public int commitChoice;     // 1 = dribble, 2 = shield
        public float touchCooldown;
        [Tooltip("زمان انتظار بعد از هر تکل (تا بازیکن دوباره تلاش نکند)")]
        public float tackleCooldown;
        [Tooltip("شماره جایگاه در آرایش تیمی")]
        public int slotIndex;
        [Tooltip("نقشه تاکتیکی - توسط TeamController پر می‌شود")]
        public TeamController team;

        // brain is assigned at runtime (PlayerBrain) — the human player leaves it null
        [System.NonSerialized] public PlayerBrain brain;

        [Tooltip("جهتی که بازیکن می‌خواهد با توپ حرکت کند (ورودی انسان یا تصمیم هوش مصنوعی)")]
        public Vector3 carryDirection = Vector3.forward;
        [Tooltip("زمان باقی‌مانده برای دوئل هوایی (سرزنی/سانتر)")]
        public float aerialChallengeTimer;
        [Tooltip("نقطه‌ای که بازیکن برای ضربه سر باید به آن برسد")]
        public Vector3 aerialTargetPoint;
        [Tooltip("اجازه دویدن به سمت توپ (فقط از سوی TeamController صادر می‌شود)")]
        public bool chasePermit;
        [Tooltip("این بازیکن پرس‌کننده اصلی تیم است")]
        public bool isPresser;
        [Tooltip("این بازیکن پوشش پشت پرس‌کننده است")]
        public bool isCover;
        [Tooltip("بازیکن حریفی که این بازیکن باید مارک کند")]
        public PlayerEntity markTarget;

        [Tooltip("آخرین باری که یک دفاع موفق انجام داده (برای ضدحمله)")]
        public float timeSinceLoss;

        public float MatchTimePlayed;
        public int GoalsThisMatch;
        public int AssistsThisMatch;

        public PlayerAttributes Attributes { get { return attributes; } }
        public bool IsGoalkeeper { get { return attributes.role == Role.GK; } }
        public bool IsDown { get { return downTimer > 0f; } }
        public float TouchCooldown { get { return touchCooldown; } set { touchCooldown = value; } }
        public float TackleCooldown { get { return tackleCooldown; } set { tackleCooldown = value; } }
        public Vector3 Position { get { return transform.position; } }
        public Vector3 Facing { get { return motor != null ? motor.Facing : transform.forward; } }
        public float Speed { get { return motor != null ? motor.Speed : 0f; } }
        public float MaxSpeed { get { return motor != null ? motor.MaxSpeed : 6f; } }
        public float HeadHeight { get { return Position.y + attributes.height * 0.94f + (motor != null ? motor.VerticalOffset : 0f); } }
        public bool IsSprinting { get { return motor != null && motor.IsSprinting; } }

        public float DistanceToBall
        {
            get
            {
                BallController b = BallController.I;
                if (b == null) return 999f;
                return MathX.Dist2D(Position, b.transform.position);
            }
        }

        public float DistanceToBall3D
        {
            get
            {
                BallController b = BallController.I;
                if (b == null) return 999f;
                return Vector3.Distance(Position, b.transform.position);
            }
        }

        /// <summary>+1 when the player looks straight at the ball, -1 when he faces away.</summary>
        public float FacingBallDot
        {
            get
            {
                BallController b = BallController.I;
                if (b == null) return 1f;
                Vector3 to = b.transform.position - Position;
                to.y = 0f;
                if (to.sqrMagnitude < 1e-4f) return 1f;
                return Vector3.Dot(Facing, to.normalized);
            }
        }

        public bool HasBall
        {
            get
            {
                BallController b = BallController.I;
                return b != null && b.owner == this;
            }
        }

        public float Stamina01 { get { return motor != null ? motor.Stamina01 : 1f; } }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Awake()
        {
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (rig == null) rig = GetComponent<PlayerRig>();
        }

        private void Update()
        {
            if (touchCooldown > 0f) touchCooldown -= Time.deltaTime;
            if (tackleCooldown > 0f) tackleCooldown -= Time.deltaTime;
            if (aerialChallengeTimer > 0f) aerialChallengeTimer -= Time.deltaTime;
            if (timeSinceLoss < 100f) timeSinceLoss += Time.deltaTime;
            if (downTimer > 0f) downTimer -= Time.deltaTime;
            MatchTimePlayed += Time.deltaTime;
        }

        // ------------------------------------------------------------------
        //  Convenience wrappers used by every other system
        // ------------------------------------------------------------------

        /// <summary>Move towards a world point. 'intensity' 0..1 = stand / walk / run / sprint.</summary>
        public void MoveTo(Vector3 worldPoint, float intensity, float arriveRadius = 0f)
        {
            if (motor != null) motor.MoveTo(worldPoint, intensity, arriveRadius);
        }

        public void MoveDirection(Vector3 dir, float intensity)
        {
            if (motor != null) motor.MoveDirection(dir, intensity);
        }

        public void StandStill()
        {
            if (motor != null) motor.MoveDirection(Vector3.zero, 0f);
        }

        public void LookAt(Vector3 worldPoint)
        {
            if (motor != null) motor.LookTowards(worldPoint);
        }

        public void LookDirection(Vector3 dir)
        {
            if (motor != null) motor.LookDirection(dir);
        }

        public void Knock(Vector3 direction, float duration = 1.1f)
        {
            downTimer = duration;
            if (motor != null) motor.Knock(direction);
            if (rig != null) rig.TriggerStumble();
            if (BallController.I != null && BallController.I.owner == this) BallController.I.ClearOwner();
            if (brain != null) brain.OnKnocked();
        }

        public void Jump(float power = 1f)
        {
            if (motor != null) motor.Jump(power);
            if (rig != null) rig.TriggerJump();
        }

        /// <summary>Final place in the match stats — used by the career simulation later.</summary>
        public int MatchRating
        {
            get
            {
                float r = 6.0f + GoalsThisMatch * 1.1f + AssistsThisMatch * 0.7f;
                return Mathf.Clamp(Mathf.RoundToInt(r), 1, 10);
            }
        }
    }
}
