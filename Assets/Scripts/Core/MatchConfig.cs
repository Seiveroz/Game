// -----------------------------------------------------------------------------
//  MatchConfig.cs — data that describes one match: the two clubs, the kits, the
//  formations and the tactical instructions.  The career mode (later steps) will
//  simply fill this structure, the match itself does not care where it came from.
// -----------------------------------------------------------------------------
using System;
using UnityEngine;

namespace FootballLife.Core
{
    [Serializable]
    public class TeamSetup
    {
        public string clubName = "Tehran FC";
        public string shortName = "TEH";
        [Tooltip("رنگ اصلی پیراهن")]
        public Color primary = new Color(0.85f, 0.12f, 0.16f);
        [Tooltip("رنگ دوم پیراهن")]
        public Color secondary = Color.white;
        public TexturedKitPattern kitPattern = TexturedKitPattern.VerticalStripes;
        [Tooltip("رنگ شورت")]
        public Color shorts = new Color(0.1f, 0.12f, 0.35f);
        [Tooltip("رنگ جوراب")]
        public Color socks = new Color(0.9f, 0.9f, 0.92f);
        [Tooltip("مهارت کلی تیم ۰..۱۰۰ (روی تمام بازیکنان اثر می‌گذارد)")]
        [Range(40f, 95f)] public float overall = 72f;
        [Tooltip("سیستم بازی")]
        public FormationType formation = FormationType.F433;
        [Tooltip("سبک بازی")]
        public TacticalStyle style = TacticalStyle.Balanced;
        [Tooltip("آیا تیم توسط بازیکن انسانی هدایت می‌شود؟")]
        public bool humanControlled = false;
    }

    public enum TexturedKitPattern { Plain, VerticalStripes, Hoops, Sash, Halves, Shoulders }

    public enum FormationType { F442, F433, F4231, F352, F4141, F532 }

    public enum TacticalStyle { Balanced, Possession, Counter, HighPress, Defensive, AllOutAttack }

    [Serializable]
    public class MatchConfig
    {
        public TeamSetup home = new TeamSetup();
        public TeamSetup away = new TeamSetup();
        public FormationType awayFormation = FormationType.F442;
        [Tooltip("نام استادیوم")]
        public string stadiumName = "Arena-e Azadi";
        [Tooltip("ظرفیت تماشاگران (تعداد مدل جمعیت ساخته شده)")]
        public int crowdCount = 24000;
        [Tooltip("ساعت مسابقه (۰..۲۴) - روی نور و آسمان اثر دارد")]
        [Range(0f, 24f)] public float kickOffHour = 18.5f;
        [Tooltip("پخش زنده: دوربین تلویزیونی یا دوربین سوم‌شخص")]
        public bool broadcastCamera = true;

        public TeamSetup Team(int index) { return index == 0 ? home : away; }
    }
}
