// -----------------------------------------------------------------------------
//  PlayerAttributes.cs — the football data sheet of one player.
//  Attributes are 1..99 like a real scouting report: technical, physical, mental
//  plus the goalkeeper set.  Everything else in the game (movement speed, pass
//  accuracy, decision quality, header power...) is derived here, so tweaking a
//  number in the career mode instantly changes how the player performs.
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Football
{
    public enum Role { GK, CB, LB, RB, DM, CM, AM, LW, RW, ST }

    public enum Foot { Right, Left, Both }

    [System.Serializable]
    public class PlayerAttributes
    {
        [Header("مشخصات")]
        public string fullName = "New Player";

        /// <summary>نام فارسی برای رابط فارسی</summary>
        public string persianName = "";
        [Range(15, 40)] public int age = 18;
        [Range(1.55f, 2.05f)] public float height = 1.80f;
        [Range(55f, 100f)] public float weight = 74f;
        public Foot preferredFoot = Foot.Right;
        public Role role = Role.CM;
        [Range(1, 99)] public int potential = 88;

        [Header("فنی / Technical")]
        [Range(1, 99)] public int passing = 62;
        [Range(1, 99)] public int vision = 60;
        [Range(1, 99)] public int dribbling = 63;
        [Range(1, 99)] public int ballControl = 64;
        [Range(1, 99)] public int finishing = 55;
        [Range(1, 99)] public int longShots = 52;
        [Range(1, 99)] public int crossing = 58;
        [Range(1, 99)] public int heading = 55;
        [Range(1, 99)] public int tackling = 50;
        [Range(1, 99)] public int marking = 48;
        [Range(1, 99)] public int freeKick = 45;
        [Range(1, 99)] public int weakFoot = 45;

        [Header("بدنی / Physical")]
        [Range(1, 99)] public int pace = 66;
        [Range(1, 99)] public int acceleration = 67;
        [Range(1, 99)] public int stamina = 68;
        [Range(1, 99)] public int strength = 60;
        [Range(1, 99)] public int agility = 64;
        [Range(1, 99)] public int jumping = 58;
        [Range(1, 99)] public int balance = 62;

        [Header("ذهنی / Mental")]
        [Range(1, 99)] public int decisions = 58;
        [Range(1, 99)] public int composure = 60;
        [Range(1, 99)] public int positioning = 58;
        [Range(1, 99)] public int aggression = 55;
        [Range(1, 99)] public int workRate = 65;
        [Range(1, 99)] public int teamwork = 66;
        [Range(1, 99)] public int concentration = 60;
        [Range(1, 99)] public int flair = 50;
        [Range(1, 99)] public int leadership = 45;

        [Header("دروازه‌بانی / Goalkeeping")]
        [Range(1, 99)] public int gkReflexes = 30;
        [Range(1, 99)] public int gkHandling = 30;
        [Range(1, 99)] public int gkDiving = 30;
        [Range(1, 99)] public int gkPositioning = 30;
        [Range(1, 99)] public int gkKicking = 40;

        [Header("وضعیت لحظه‌ای")]
        [Range(0f, 100f)] public float form = 70f;          // 0..100 morale / sharpness
        [Range(0f, 100f)] public float fatigue = 0f;        // 0 = fresh
        [Range(0f, 100f)] public float confidence = 65f;

        // ---- derived helpers -------------------------------------------------

        /// <summary>Top speed in m/s (pace 99 ≈ 8.6 m/s ≈ 31 km/h).</summary>
        public float SprintSpeed
        {
            get { return Mathf.Lerp(5.4f, 8.7f, (pace - 1) / 98f); }
        }

        public float JogSpeed
        {
            get { return Mathf.Lerp(3.6f, 5.2f, (pace - 1) / 98f); }
        }

        /// <summary>How quickly acceleration is reached (multiplier on tuning values).</summary>
        public float AccelFactor
        {
            get { return Mathf.Lerp(0.72f, 1.35f, (acceleration - 1) / 98f); }
        }

        /// <summary>1 = perfect, 0 = very sloppy. Used for passes / touches / shots.</summary>
        public float ControlQuality
        {
            get { return Mathf.Lerp(0.45f, 1f, (ballControl * 0.6f + dribbling * 0.4f - 1) / 98f); }
        }

        public float PassQuality
        {
            get { return Mathf.Lerp(0.42f, 1f, (passing * 0.7f + vision * 0.3f - 1) / 98f); }
        }

        public float ShotQuality
        {
            get { return Mathf.Lerp(0.40f, 1f, (finishing * 0.6f + longShots * 0.25f + composure * 0.15f - 1) / 98f); }
        }

        public float CrossQuality
        {
            get { return Mathf.Lerp(0.40f, 1f, (crossing * 0.75f + vision * 0.25f - 1) / 98f); }
        }

        public float HeaderQuality
        {
            get { return Mathf.Lerp(0.38f, 1f, (heading * 0.6f + jumping * 0.25f + strength * 0.15f - 1) / 98f); }
        }

        public float TackleQuality
        {
            get { return Mathf.Lerp(0.38f, 1f, (tackling * 0.65f + marking * 0.20f + strength * 0.15f - 1) / 98f); }
        }

        /// <summary>How fast the player reads the game (affects AI reaction delay).</summary>
        public float ReactionSpeed
        {
            get { return Mathf.Lerp(0.62f, 1.5f, (decisions * 0.5f + concentration * 0.3f + positioning * 0.2f - 1) / 98f); }
        }

        public float Aggression { get { return aggression / 99f; } }

        public float WorkRate { get { return workRate / 99f; } }

        public float Flair { get { return flair / 99f; } }

        /// <summary>Diving reach for goalkeepers.</summary>
        public float GkDiveReach
        {
            get { return Mathf.Lerp(2.1f, 3.1f, (gkDiving - 1) / 98f) * Mathf.Lerp(0.92f, 1.12f, (height - 1.6f) / 0.45f); }
        }

        public float GkQuality
        {
            get { return Mathf.Lerp(0.45f, 1f, (gkReflexes * 0.4f + gkHandling * 0.3f + gkDiving * 0.3f - 1) / 98f); }
        }

        /// <summary>Overall rating for the player's own role.</summary>
        public int OverallForRole(Role r)
        {
            float v;
            switch (r)
            {
                case Role.GK:
                    v = gkReflexes * 0.32f + gkHandling * 0.24f + gkDiving * 0.22f + gkPositioning * 0.22f; break;
                case Role.CB:
                    v = tackling * 0.24f + marking * 0.22f + strength * 0.16f + heading * 0.16f + positioning * 0.14f + pace * 0.08f; break;
                case Role.LB: case Role.RB:
                    v = pace * 0.20f + tackling * 0.20f + marking * 0.16f + crossing * 0.16f + stamina * 0.16f + positioning * 0.12f; break;
                case Role.DM:
                    v = tackling * 0.24f + marking * 0.18f + passing * 0.20f + positioning * 0.16f + strength * 0.12f + stamina * 0.10f; break;
                case Role.CM:
                    v = passing * 0.26f + vision * 0.18f + ballControl * 0.18f + stamina * 0.14f + decisions * 0.12f + tackling * 0.12f; break;
                case Role.AM:
                    v = passing * 0.22f + vision * 0.22f + ballControl * 0.18f + dribbling * 0.18f + finishing * 0.12f + flair * 0.08f; break;
                case Role.LW: case Role.RW:
                    v = pace * 0.22f + dribbling * 0.22f + ballControl * 0.16f + crossing * 0.18f + finishing * 0.12f + agility * 0.10f; break;
                default: // ST
                    v = finishing * 0.30f + pace * 0.16f + ballControl * 0.14f + heading * 0.14f + composure * 0.14f + strength * 0.12f; break;
            }
            return Mathf.Clamp(Mathf.RoundToInt(v), 1, 99);
        }

        /// <summary>Rating shown in the HUD.</summary>
        public int Overall { get { return OverallForRole(role); } }

        /// <summary>Attribute ageing for the career mode (used from step "Aging").</summary>
        public void ApplySeasonalDevelopment(int yearsPassed)
        {
            if (yearsPassed <= 0) return;
            int growth = 0;
            if (age < 21) growth = 3 * yearsPassed;
            else if (age < 25) growth = 1 * yearsPassed;
            else if (age < 30) growth = 0;
            else growth = -2 * yearsPassed;

            int cap = Mathf.Max(1, potential - Overall);
            if (growth > 0) growth = Mathf.Min(growth, Mathf.Max(0, cap));

            pace = Mathf.Clamp(pace + (age >= 29 ? -2 * yearsPassed : growth), 1, 99);
            acceleration = Mathf.Clamp(acceleration + (age >= 29 ? -2 * yearsPassed : growth), 1, 99);
            strength = Mathf.Clamp(strength + (age < 24 ? growth : (age >= 32 ? -1 * yearsPassed : 0)), 1, 99);
            stamina = Mathf.Clamp(stamina + (age < 25 ? growth : -1 * yearsPassed), 1, 99);
            passing = Mathf.Clamp(passing + growth, 1, 99);
            vision = Mathf.Clamp(vision + growth, 1, 99);
            decisions = Mathf.Clamp(decisions + growth, 1, 99);
            composure = Mathf.Clamp(composure + growth, 1, 99);
            finishing = Mathf.Clamp(finishing + growth, 1, 99);
            age += yearsPassed;
        }

        public float HeightFactor { get { return Mathf.Lerp(0.9f, 1.08f, (height - 1.55f) / 0.5f); } }
    }
}
