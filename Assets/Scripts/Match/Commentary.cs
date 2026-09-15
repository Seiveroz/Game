// -----------------------------------------------------------------------------
//  Commentary.cs — the text feed of the match (Persian + English).  Every big
//  event produces one line; the HUD shows the last few and the career mode will
//  later use it for the news / social media system.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;

namespace FootballLife.Match
{
    public class CommentaryLine
    {
        public string fa;
        public string en;
        public float matchMinute;
        public int teamIndex;
        public bool highlight;

        public string Text(bool persian) { return persian ? fa : en; }
    }

    public class Commentary
    {
        public readonly List<CommentaryLine> lines = new List<CommentaryLine>(128);
        public int MaxLines = 200;

        private readonly string[] lastNames = new string[0];

        private static float Minute
        {
            get
            {
                MatchEngine me = MatchEngine.I;
                return me != null ? me.MatchMinute : 0f;
            }
        }

        public void Add(string fa, string en, int teamIndex = -1, bool highlight = false)
        {
            CommentaryLine l = new CommentaryLine();
            l.fa = fa;
            l.en = en;
            l.matchMinute = Minute;
            l.teamIndex = teamIndex;
            l.highlight = highlight;
            lines.Add(l);
            if (lines.Count > MaxLines) lines.RemoveAt(0);
        }

        public CommentaryLine Last
        {
            get { return lines.Count > 0 ? lines[lines.Count - 1] : null; }
        }

        // ------------------------------------------------------------------
        public void OnKickOff(int teamIndex)
        {
            Add("شروع بازی!", "Kick off!", teamIndex, true);
        }

        public void OnGoal(PlayerEntity scorer, PlayerEntity assist, int teamIndex)
        {
            string s = Name(scorer);
            if (assist != null && assist != scorer)
                Add("گل! " + s + " با پاس " + Name(assist) + " گل زد!", "GOAL! " + s + " scores, assisted by " + Name(assist) + "!", teamIndex, true);
            else
                Add("گل! " + s + " گل زد!", "GOAL! " + s + " scores!", teamIndex, true);
        }

        public void OnShot(PlayerEntity shooter, float distance)
        {
            string s = Name(shooter);
            if (distance > 22f)
                Add(s + " از راه دور شوت زد!", s + " tries his luck from distance!", shooter != null ? shooter.teamIndex : -1);
            else
                Add(s + " شوت زد!", s + " shoots!", shooter != null ? shooter.teamIndex : -1);
        }

        public void OnSave(PlayerEntity gk)
        {
            Add("مهار دروازه‌بان " + Name(gk) + "!", "Save by " + Name(gk) + "!", gk != null ? gk.teamIndex : -1);
        }

        public void OnCross(PlayerEntity p)
        {
            Add("سانتر " + Name(p) + " به داخل محوطه!", "Cross into the box from " + Name(p) + "!", p != null ? p.teamIndex : -1);
        }

        public void OnHeader(PlayerEntity p, bool attacking)
        {
            if (attacking) Add("ضربه سر " + Name(p) + "! نزدیک بود!", "Header by " + Name(p) + "! Close!", p != null ? p.teamIndex : -1);
            else Add(Name(p) + " با ضربه سر توپ را دور کرد.", Name(p) + " heads it clear.", p != null ? p.teamIndex : -1);
        }

        public void OnTackle(PlayerEntity defender, PlayerEntity carrier, bool won)
        {
            if (won) Add("تکل موفق " + Name(defender) + " و تصاحب توپ!", "Strong tackle by " + Name(defender) + "!", defender != null ? defender.teamIndex : -1);
            else Add(Name(defender) + " در تکل جا ماند.", Name(defender) + " is beaten.", defender != null ? defender.teamIndex : -1);
        }

        public void OnInterception(PlayerEntity p)
        {
            Add("توپ توسط " + Name(p) + " قطع شد.", "Intercepted by " + Name(p) + ".", p != null ? p.teamIndex : -1);
        }

        public void OnBlock(PlayerEntity p)
        {
            Add("شوت توسط " + Name(p) + " بلاک شد!", "Shot blocked by " + Name(p) + "!", p != null ? p.teamIndex : -1);
        }

        public void OnFoul(PlayerEntity fouler, PlayerEntity victim, Vector3 position)
        {
            bool inBox = Pitch.InsidePenaltyArea(position, 1 - fouler.teamIndex);
            if (inBox && Random.value < 0.55f)
                Add("پنالتی! خطای " + Name(fouler) + " در محوطه جریمه!", "PENALTY! Foul by " + Name(fouler) + "!", fouler != null ? fouler.teamIndex : -1, true);
            else
                Add("خطای " + Name(fouler) + " روی " + Name(victim) + ".", "Foul by " + Name(fouler) + " on " + Name(victim) + ".", fouler != null ? fouler.teamIndex : -1);
        }

        public void OnCard(PlayerEntity p, bool red)
        {
            if (red) Add("کارت قرمز! " + Name(p) + " اخراج شد!", "RED CARD! " + Name(p) + " is sent off!", p != null ? p.teamIndex : -1, true);
            else Add("کارت زرد برای " + Name(p) + ".", "Yellow card for " + Name(p) + ".", p != null ? p.teamIndex : -1);
        }

        public void OnCorner(int teamIndex)
        {
            Add("کرنر!", "Corner kick!", teamIndex);
        }

        public void OnThrowIn(int teamIndex)
        {
            Add("پرتاب اوت.", "Throw in.", teamIndex);
        }

        public void OnGoalKick(int teamIndex)
        {
            Add("ضربه دروازه.", "Goal kick.", teamIndex);
        }

        public void OnOffside(PlayerEntity p)
        {
            Add("آفساید " + Name(p) + "!", "Offside against " + Name(p) + "!", p != null ? p.teamIndex : -1);
        }

        public void OnHalfTime(int home, int away)
        {
            Add("پایان نیمه اول: " + home + " - " + away, "Half time: " + home + " - " + away, -1, true);
        }

        public void OnFullTime(int home, int away)
        {
            Add("پایان بازی: " + home + " - " + away, "Full time: " + home + " - " + away, -1, true);
        }

        private static string Name(PlayerEntity p)
        {
            if (p == null) return "?";
            // commentary uses the surname only, like a real commentator
            string full = p.attributes.fullName;
            if (string.IsNullOrEmpty(full)) return "Number " + p.shirtNumber;
            int idx = full.LastIndexOf(' ');
            return idx > 0 ? full.Substring(idx + 1) : full;
        }
    }
}
