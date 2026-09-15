// -----------------------------------------------------------------------------
//  TacticsData.cs — how a team plays (STEP 20 of the roadmap: tactical system).
//  A style is just a bundle of numbers that the team AI reads every frame, so
//  switching from "High Press" to "Counter" instantly changes the whole shape,
//  the pressing distance, the risk in the passes and the runs of the attackers.
// -----------------------------------------------------------------------------
using System;
using UnityEngine;
using FootballLife.Core;

namespace FootballLife.AI
{
    [Serializable]
    public class TacticsData
    {
        public TacticalStyle style = TacticalStyle.Balanced;

        [Header("شکل تیمی")]
        [Tooltip("ارتفاع خط دفاع ۰..۱ (بالا = دفاع جلوتر)")]
        [Range(0f, 1f)] public float lineHeight = 0.4f;
        [Tooltip("عرض تیم هنگام حمله")]
        [Range(0.7f, 1.35f)] public float attackWidth = 1.0f;
        [Tooltip("عرض تیم هنگام دفاع (کمتر = فشرده‌تر)")]
        [Range(0.5f, 1.1f)] public float defendWidth = 0.78f;
        [Tooltip("فشردگی طولی هنگام دفاع")]
        [Range(0.5f, 1.2f)] public float defendDepth = 0.85f;

        [Header("پرس")]
        [Tooltip("۰ = بدون پرس، ۱ = پرس از دروازه حریف")]
        [Range(0f, 1f)] public float pressIntensity = 0.5f;
        [Tooltip("چند بازیکن اجازه دارند همزمان پرس کنند")]
        [Range(1, 3)] public int maxPressers = 2;

        [Header("سبک بازی با توپ")]
        [Tooltip("سرعت گردش توپ")]
        [Range(0.5f, 1.5f)] public float tempo = 1f;
        [Tooltip("تمایل به پاس رو به جلو و بلند (کم = حفظ مالکیت)")]
        [Range(0f, 1f)] public float directness = 0.45f;
        [Tooltip("تمایل به ریسک در پاس و دریبل")]
        [Range(0f, 1f)] public float risk = 0.45f;
        [Tooltip("تمایل به شوت از راه دور")]
        [Range(0f, 1f)] public float shotRange = 0.4f;
        [Tooltip("تمایل به سانتر")]
        [Range(0f, 1f)] public float crossTendency = 0.55f;
        [Tooltip("تمایل به دریبل انفرادی")]
        [Range(0f, 1f)] public float dribbleTendency = 0.5f;

        [Header("ضدحمله و آفساید")]
        [Tooltip("پس از تصاحب توپ، چند بازیکن سریع به حمله می‌روند")]
        [Range(0f, 1f)] public float counterAttack = 0.4f;
        [Tooltip("استفاده از خط آفساید (فشرده نگه داشتن خط دفاع)")]
        [Range(0f, 1f)] public float offsideTrap = 0.4f;

        public static TacticsData For(TacticalStyle style)
        {
            TacticsData t = new TacticsData();
            t.style = style;
            switch (style)
            {
                case TacticalStyle.Possession:
                    t.lineHeight = 0.5f; t.attackWidth = 1.12f; t.defendWidth = 0.85f; t.defendDepth = 0.8f;
                    t.pressIntensity = 0.6f; t.maxPressers = 2; t.tempo = 0.85f; t.directness = 0.22f;
                    t.risk = 0.35f; t.shotRange = 0.28f; t.crossTendency = 0.35f; t.dribbleTendency = 0.45f;
                    t.counterAttack = 0.3f; t.offsideTrap = 0.45f;
                    break;
                case TacticalStyle.Counter:
                    t.lineHeight = 0.32f; t.attackWidth = 0.95f; t.defendWidth = 0.72f; t.defendDepth = 0.95f;
                    t.pressIntensity = 0.35f; t.maxPressers = 1; t.tempo = 1.2f; t.directness = 0.8f;
                    t.risk = 0.55f; t.shotRange = 0.5f; t.crossTendency = 0.6f; t.dribbleTendency = 0.6f;
                    t.counterAttack = 0.9f; t.offsideTrap = 0.25f;
                    break;
                case TacticalStyle.HighPress:
                    t.lineHeight = 0.62f; t.attackWidth = 1.05f; t.defendWidth = 0.8f; t.defendDepth = 0.72f;
                    t.pressIntensity = 0.95f; t.maxPressers = 3; t.tempo = 1.15f; t.directness = 0.5f;
                    t.risk = 0.6f; t.shotRange = 0.5f; t.crossTendency = 0.55f; t.dribbleTendency = 0.5f;
                    t.counterAttack = 0.6f; t.offsideTrap = 0.8f;
                    break;
                case TacticalStyle.Defensive:
                    t.lineHeight = 0.24f; t.attackWidth = 0.9f; t.defendWidth = 0.66f; t.defendDepth = 1.0f;
                    t.pressIntensity = 0.2f; t.maxPressers = 1; t.tempo = 0.9f; t.directness = 0.62f;
                    t.risk = 0.22f; t.shotRange = 0.3f; t.crossTendency = 0.4f; t.dribbleTendency = 0.3f;
                    t.counterAttack = 0.75f; t.offsideTrap = 0.15f;
                    break;
                case TacticalStyle.AllOutAttack:
                    t.lineHeight = 0.7f; t.attackWidth = 1.2f; t.defendWidth = 0.85f; t.defendDepth = 0.7f;
                    t.pressIntensity = 0.85f; t.maxPressers = 3; t.tempo = 1.3f; t.directness = 0.6f;
                    t.risk = 0.8f; t.shotRange = 0.75f; t.crossTendency = 0.8f; t.dribbleTendency = 0.7f;
                    t.counterAttack = 0.5f; t.offsideTrap = 0.6f;
                    break;
                default: // Balanced
                    t.lineHeight = 0.42f; t.attackWidth = 1.0f; t.defendWidth = 0.78f; t.defendDepth = 0.85f;
                    t.pressIntensity = 0.55f; t.maxPressers = 2; t.tempo = 1f; t.directness = 0.45f;
                    t.risk = 0.45f; t.shotRange = 0.4f; t.crossTendency = 0.55f; t.dribbleTendency = 0.5f;
                    t.counterAttack = 0.45f; t.offsideTrap = 0.4f;
                    break;
            }
            return t;
        }

        /// <summary>Late in a match, a losing team pushes up; a winning team drops deep.</summary>
        public void AdaptToScore(int myGoals, int opponentGoals, float matchMinute)
        {
            if (matchMinute < 60f) return;
            int diff = myGoals - opponentGoals;
            float urgency = Mathf.Clamp01((matchMinute - 60f) / 30f);
            if (diff < 0)
            {
                lineHeight = Mathf.Lerp(lineHeight, 0.75f, urgency * 0.6f);
                pressIntensity = Mathf.Lerp(pressIntensity, 0.95f, urgency * 0.5f);
                risk = Mathf.Lerp(risk, 0.85f, urgency * 0.5f);
                shotRange = Mathf.Lerp(shotRange, 0.8f, urgency * 0.5f);
                crossTendency = Mathf.Lerp(crossTendency, 0.85f, urgency * 0.5f);
            }
            else if (diff > 0)
            {
                lineHeight = Mathf.Lerp(lineHeight, 0.25f, urgency * 0.5f);
                pressIntensity = Mathf.Lerp(pressIntensity, 0.25f, urgency * 0.4f);
                risk = Mathf.Lerp(risk, 0.2f, urgency * 0.4f);
            }
        }
    }
}
