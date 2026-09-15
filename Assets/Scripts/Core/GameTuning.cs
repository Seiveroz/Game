// -----------------------------------------------------------------------------
//  GameTuning.cs — every number that shapes the simulation lives here, grouped the
//  way the systems use them: ball, movement, dribbling, kicking, heading,
//  defending, AI, team shape and match rules.
//
//  These values are the ones the browser twin (Preview/sim.js) was tuned with and
//  checked against real football statistics by tools/simtest.js.
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Core
{
    [System.Serializable]
    public class BallTuning
    {
        [Tooltip("جرم توپ (کیلوگرم) - توپ استاندارد فیفا ۰.۴۳ کیلوگرم است")]
        public float mass = 0.43f;
        public float radius = 0.11f;
        [Tooltip("ضریب درگ هوا: هرچه بیشتر، توپ زودتر در هوا کند می‌شود")]
        public float airDrag = 0.0135f;
        [Tooltip("ضریب مگنوس (پیچ توپ)")]
        public float magnus = 0.0032f;
        [Tooltip("مقاومت غلتیدن روی چمن")]
        public float rollFriction = 0.12f;
        [Tooltip("ضریب جهش توپ روی چمن")]
        public float bounce = 0.62f;
        [Range(0.5f, 2f)] public float visualSpinFactor = 1f;
        [Tooltip("مدت زمان کنترل اول (First touch) - بازیکن با کنترل بهتر سریع‌تر توپ را مهار می‌کند")]
        public float firstTouchTime = 0.16f;
        [Tooltip("اختلاف زمانی کنترل اول بین بازیکن ضعیف و بازیکن خوب (ثانیه)")]
        public float firstTouchSpread = 0.30f;
    }

    [System.Serializable]
    public class MovementTuning
    {
        public float walkSpeed = 2.6f;
        public float jogSpeed = 4.8f;
        public float sprintSpeed = 7.9f;
        public float acceleration = 9.5f;
        public float deceleration = 13f;
        [Tooltip("درجه بر ثانیه - چرخش بازیکن")]
        public float turnRate = 520f;
        public float sprintTurnRate = 300f;
        public float maxStamina = 100f;
        public float sprintDrain = 8.5f;
        public float recovery = 4.2f;
        [Tooltip("زیر این مقدار استقامت، اسپرینت ممکن نیست")]
        public float sprintGate = 18f;
        [Tooltip("حداقل فاصله بین دو بازیکن (متر)")]
        public float separation = 1.25f;
    }

    [System.Serializable]
    public class DribbleTuning
    {
        [Tooltip("فاصله هدف توپ از بازیکن هنگام دریبل (متر)")]
        public float touchDistance = 1.15f;
        public float sprintTouchDistance = 2.6f;
        [Tooltip("فاصله زمانی بین ضربه‌های دریبل")]
        public float touchInterval = 0.34f;
        [Tooltip("شعاع مالکیت و کنترل توپ")]
        public float controlRadius = 1.15f;
        [Tooltip("شعاع تکل در دفاع")]
        public float tackleRadius = 1.05f;
        public float touchCooldown = 0.26f;
        [Tooltip("خطای کنترل پایه (۰ = بدون خطا)")]
        public float baseError = 0.16f;
        [Tooltip("میزان انتقال سرعت بازیکن به توپ")]
        public float carryTransfer = 0.92f;
    }

    [System.Serializable]
    public class PassTuning
    {
        public float shortPass = 15f;
        public float mediumPass = 19f;
        public float longPass = 25f;
        public float through = 17f;
        public float leadFactor = 0.85f;
        [Tooltip("خطای پایه پاس (۰.۰۹ ≈ ۹٪)")]
        public float baseError = 0.09f;
        public float minDistance = 3.5f;
        public float maxDistance = 45f;
    }

    [System.Serializable]
    public class ShotTuning
    {
        public float maxSpeed = 32f;
        public float minSpeed = 17f;
        public float baseError = 0.14f;
        [Tooltip("هدف‌گیری ارتفاع: ۰ = روی زمین، ۱ = زیر سقف دروازه")]
        public float targetHeight = 0.35f;
        public float maxDistance = 30f;
        [Tooltip("حداقل زاویه دید به دروازه (درجه) برای اینکه شوت منطقی باشد")]
        public float minAngle = 12f;
    }

    [System.Serializable]
    public class CrossTuning
    {
        [Tooltip("فاصله از خط کناری که ناحیه سانتر حساب می‌شود")]
        public float wide = 17f;
        public float minSpeed = 16f;
        public float maxSpeed = 24f;
        public float leadAhead = 1.6f;
        public float curl = 0.55f;
        public int minTargets = 1;
    }

    [System.Serializable]
    public class HeaderTuning
    {
        [Tooltip("قدرت پرش (متر)")]
        public float jumpHeight = 0.62f;
        public float minBallHeight = 1.5f;
        public float contactRadius = 0.62f;
        public float headerPower = 15f;
        public float clearancePower = 22f;
        [Tooltip("حداکثر تعداد بازیکنی که برای یک ضربه سر سر می‌زنند")]
        public int maxChallengers = 4;
    }

    [System.Serializable]
    public class DefendTuning
    {
        public float pressRadius = 11f;
        public float coverDistance = 6.5f;
        public float coverDepth = 4.5f;
        [Tooltip("ارتفاع خط دفاع (۰ = دروازه خودی، ۱ = دروازه حریف)")]
        public float lineHeight = 0.36f;
        public float compactness = 0.72f;
        public float markRadius = 14f;
        public float tackleBaseSuccess = 0.55f;
        public float foulChance = 0.16f;
        [Tooltip("در ضدحمله بعد از از دست دادن توپ چند ثانیه فشار ادامه دارد")]
        public float counterPressTime = 3.2f;
    }

    [System.Serializable]
    public class AiTuning
    {
        public float thinkInterval = 0.08f;
        public float reactionTime = 0.28f;
        [Tooltip("حداکثر بازیکنی که در حالت توپ آزاد به سمت توپ می‌رود")]
        public int maxChasersLoose = 3;
        public float riskBias = 0.45f;
        public float dribbleBias = 0.8f;
        public float crossBias = 1.15f;
        public float shootBias = 1f;
        public float holdBias = 0.9f;
        public float supportDistance = 13f;
        public float supportRadius = 22f;
        public float offBallSpeedRatio = 0.92f;
        [Tooltip("فاصله‌ای که مهاجم برای پیدا کردن فضا بررسی می‌کند")]
        public float findSpaceDepth = 34f;
    }

    [System.Serializable]
    public class MatchTuning
    {
        public int minutesPerHalf = 45;
        [Tooltip("هر ثانیه واقعی چند دقیقه بازی جلو برود (۰.۵ = نیمه در ۹۰ ثانیه)")]
        public float timeScaleMinutesPerSecond = 0.5f;
        public float restartDelay = 1.1f;
        public bool offside = true;
        [Tooltip("زمان جشن گل")]
        public float goalCelebrationTime = 3.2f;
        public float offsideMargin = 0.35f;
    }

    /// <summary>Root tuning container — one instance lives on the GameRoot object.</summary>
    public class GameTuning : MonoBehaviour
    {
        public static GameTuning I { get; private set; }

        public BallTuning ball = new BallTuning();
        public MovementTuning move = new MovementTuning();
        public DribbleTuning dribble = new DribbleTuning();
        public PassTuning pass = new PassTuning();
        public ShotTuning shot = new ShotTuning();
        public CrossTuning cross = new CrossTuning();
        public HeaderTuning header = new HeaderTuning();
        public DefendTuning defend = new DefendTuning();
        public AiTuning ai = new AiTuning();
        public MatchTuning match = new MatchTuning();

        [Tooltip("سرعت کلی بازی (۱ = عادی)")]
        [Range(0.25f, 4f)] public float globalSpeed = 1f;

        private void Awake() { I = this; }

        /// <summary>One place to look up the tuning from anywhere.</summary>
        public static GameTuning Get()
        {
            if (I == null) I = FindObjectOfType<GameTuning>();
            return I;
        }
    }
}
