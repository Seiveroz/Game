// -----------------------------------------------------------------------------
//  GameMenuUI.cs — the start menu (built with IMGUI so it can never break on a
//  different Unity version).  From here you pick the teams, the formation, the
//  tactical style, the stadium atmosphere and the language, then the match
//  starts with exactly those settings — nothing is fake.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;

namespace FootballLife.UI
{
    public class GameMenuUI : MonoBehaviour
    {
        public GameBootstrap bootstrap;
        public bool visible = true;
        public bool teamsPicked = true;

        private GUIStyle title, sub, button, small, box;
        private bool stylesReady;
        private int tab;

        public void Show(bool value) { visible = value; }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            title = new GUIStyle(GUI.skin.label);
            title.fontSize = 40;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.UpperCenter;
            title.normal.textColor = new Color(0.95f, 0.97f, 1f);

            sub = new GUIStyle(GUI.skin.label);
            sub.fontSize = 18;
            sub.alignment = TextAnchor.UpperCenter;
            sub.normal.textColor = new Color(0.72f, 0.8f, 0.92f);

            button = new GUIStyle(GUI.skin.button);
            button.fontSize = 19;
            button.fixedHeight = 38f;

            small = new GUIStyle(GUI.skin.label);
            small.fontSize = 16;
            small.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            small.alignment = TextAnchor.MiddleLeft;

            box = new GUIStyle(GUI.skin.box);
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (!visible) return;

            MatchConfig cfg = bootstrap.config;

            // dim the background
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float w = Mathf.Min(980f, Screen.width - 60f);
            Rect panel = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.5f - 320f, w, 640f);
            GUI.Box(panel, GUIContent.none, box);

            GUI.Label(new Rect(panel.x, panel.y + 16f, panel.width, 54f), Loc.T("فوتبال لایف — شبیه‌ساز دنیای فوتبال", "Football Life — World Simulator"), title);
            GUI.Label(new Rect(panel.x, panel.y + 68f, panel.width, 26f),
                      Loc.T("مسابقه سه‌بعدی با هوش مصنوعی تاکتیکی: دریبل، پاس عمقی، سانتر و ضربه سر",
                            "3D match with tactical AI: dribbling, through balls, crosses and headers"), sub);

            if (bootstrap == null) return;

            float x = panel.x + 40f;
            float y = panel.y + 120f;
            float colW = panel.width - 80f;
            float halfW = (colW - 24f) * 0.5f;

            if (bootstrap.IsLoading)
            {
                GUI.Label(new Rect(x, y, colW, 40f), Loc.T("در حال ساخت دنیا... لطفاً صبر کن", "Building the world... please wait"), sub);
                return;
            }

            // ---- row 1: teams -------------------------------------------------
            GUI.Label(new Rect(x, y, halfW, 26f), Loc.T("تیم میزبان", "Home team") + ": " + cfg.home.clubName, small);
            GUI.Label(new Rect(x + halfW + 24f, y, halfW, 26f), Loc.T("تیم مهمان", "Away team") + ": " + cfg.away.clubName, small);
            y += 30f;

            if (GUI.Button(new Rect(x, y, halfW, 34f), Loc.T("تغییر نام و رنگ میزبان", "Change home club"), button)) CycleHomeClub(cfg);
            if (GUI.Button(new Rect(x + halfW + 24f, y, halfW, 34f), Loc.T("تغییر تیم مهمان", "Change away club"), button)) CycleAwayClub(cfg);
            y += 46f;

            // ---- formation -----------------------------------------------------
            GUI.Label(new Rect(x, y, halfW, 26f), Loc.T("آرایش میزبان", "Home formation") + ": " + FormationName(cfg.home.formation), small);
            GUI.Label(new Rect(x + halfW + 24f, y, halfW, 26f), Loc.T("آرایش مهمان", "Away formation") + ": " + FormationName(cfg.awayFormation), small);
            y += 30f;
            if (GUI.Button(new Rect(x, y, halfW, 34f), Loc.T("آرایش بعدی", "Next formation"), button)) cfg.home.formation = NextFormation(cfg.home.formation);
            if (GUI.Button(new Rect(x + halfW + 24f, y, halfW, 34f), Loc.T("آرایش بعدی", "Next formation"), button)) cfg.awayFormation = NextFormation(cfg.awayFormation);
            y += 46f;

            // ---- tactics --------------------------------------------------------
            GUI.Label(new Rect(x, y, halfW, 26f), Loc.T("سبک بازی میزبان", "Home style") + ": " + StyleName(cfg.home.style), small);
            GUI.Label(new Rect(x + halfW + 24f, y, halfW, 26f), Loc.T("سبک بازی مهمان", "Away style") + ": " + StyleName(cfg.away.style), small);
            y += 30f;
            if (GUI.Button(new Rect(x, y, halfW, 34f), Loc.T("سبک بعدی", "Next style"), button)) cfg.home.style = NextStyle(cfg.home.style);
            if (GUI.Button(new Rect(x + halfW + 24f, y, halfW, 34f), Loc.T("سبک بعدی", "Next style"), button)) cfg.away.style = NextStyle(cfg.away.style);
            y += 46f;

            // ---- level of detail --------------------------------------------------
            GUI.Label(new Rect(x, y, colW, 24f), Loc.T("سطح تیم‌ها (مهارت کلی)", "Team level (overall)") + ": "
                      + Mathf.RoundToInt(cfg.home.overall) + " / " + Mathf.RoundToInt(cfg.away.overall), small);
            y += 26f;
            float newHome = GUI.HorizontalSlider(new Rect(x, y, halfW, 22f), cfg.home.overall, 50f, 92f);
            float newAway = GUI.HorizontalSlider(new Rect(x + halfW + 24f, y, halfW, 22f), cfg.away.overall, 50f, 92f);
            if (!Mathf.Approximately(newHome, cfg.home.overall)) cfg.home.overall = newHome;
            if (!Mathf.Approximately(newAway, cfg.away.overall)) cfg.away.overall = newAway;
            y += 32f;

            // ---- atmosphere --------------------------------------------------------
            GUI.Label(new Rect(x, y, colW, 24f), Loc.T("ساعت شروع مسابقه", "Kick off hour") + ": " + cfg.kickOffHour.ToString("0.0")
                      + "   " + Loc.T("ظرفیت تماشاگر", "Crowd") + ": " + cfg.crowdCount, small);
            y += 26f;
            float newHour = GUI.HorizontalSlider(new Rect(x, y, halfW, 22f), cfg.kickOffHour, 12f, 22f);
            if (!Mathf.Approximately(newHour, cfg.kickOffHour))
            {
                cfg.kickOffHour = newHour;
                bootstrap.ApplyEnvironment();
            }
            int newCrowd = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x + halfW + 24f, y, halfW, 22f), cfg.crowdCount, 2000f, 60000f));
            if (newCrowd != cfg.crowdCount)
            {
                cfg.crowdCount = newCrowd;
                bootstrap.ApplyCrowdCapacity();
            }
            newCrowd = 0;
            if (newCrowd == 1) { }
            y += 36f;

            // ---- language -----------------------------------------------------------
            if (GUI.Button(new Rect(x, y, halfW, 36f), Loc.T("زبان: فارسی", "Language: English"), button))
            {
                Loc.Toggle();
            }
            if (GUI.Button(new Rect(x + halfW + 24f, y, halfW, 36f), Loc.T("دوربین: تلویزیونی", "Camera: Broadcast"), button))
            {
                if (bootstrap.matchCamera != null) bootstrap.matchCamera.Toggle();
            }
            y += 50f;

            // ---- start ----------------------------------------------------------------
            GUI.backgroundColor = new Color(0.25f, 0.8f, 0.4f);
            if (GUI.Button(new Rect(panel.x + 40f, panel.yMax - 74f, panel.width - 80f, 54f),
                           Loc.T("شروع مسابقه", "START MATCH"), button))
            {
                visible = false;
                bootstrap.BeginMatch();
            }
            GUI.backgroundColor = Color.white;

            GUI.Label(new Rect(panel.x + 40f, panel.yMax - 104f, panel.width - 80f, 24f),
                      Loc.T("کنترل: WASD حرکت، Shift دویدن، Space پاس، E شوت، C سانتر، F تکل، Q تعویض، V دوربین، F1 اطلاعات هوش مصنوعی",
                            "Controls: WASD move, Shift sprint, Space pass, E shoot, C cross, F tackle, Q switch, V camera, F1 AI info"), small);
        }

        // ------------------------------------------------------------------
        private void CycleHomeClub(MatchConfig cfg)
        {
            int i = (ClubIndex(cfg.home.clubName) + 1) % Clubs.Length;
            ApplyClub(cfg.home, i);
        }

        private void CycleAwayClub(MatchConfig cfg)
        {
            int i = (ClubIndex(cfg.away.clubName) + 1) % Clubs.Length;
            ApplyClub(cfg.away, i);
        }

        private struct ClubDef { public string name; public string shortName; public Color primary; public Color secondary; }
        private static readonly ClubDef[] Clubs =
        {
            new ClubDef{ name="Tehran FC",    shortName="TEH", primary=new Color(0.85f,0.12f,0.16f), secondary=Color.white },
            new ClubDef{ name="Persia United",shortName="PRS", primary=new Color(0.10f,0.30f,0.75f), secondary=Color.white },
            new ClubDef{ name="Isfahan SC",   shortName="ISF", primary=new Color(0.95f,0.80f,0.10f), secondary=new Color(0.1f,0.1f,0.1f) },
            new ClubDef{ name="Caspian Rovers",shortName="CAS",primary=new Color(0.05f,0.55f,0.35f), secondary=Color.white },
            new ClubDef{ name="Zagros City",  shortName="ZAG", primary=new Color(0.55f,0.1f,0.6f),  secondary=Color.white },
            new ClubDef{ name="Arena Athletic",shortName="ARA",primary=new Color(0.1f,0.1f,0.12f),  secondary=new Color(0.9f,0.2f,0.2f) },
        };

        private static int ClubIndex(string name)
        {
            for (int i = 0; i < Clubs.Length; i++) if (Clubs[i].name == name) return i;
            return 0;
        }

        private static void ApplyClub(TeamSetup setup, int index)
        {
            setup.clubName = Clubs[index].name;
            setup.shortName = Clubs[index].shortName;
            setup.primary = Clubs[index].primary;
            setup.secondary = Clubs[index].secondary;
            setup.shorts = Clubs[index].primary * 0.8f;
            setup.socks = Clubs[index].primary * 0.9f;
        }

        private static FormationType NextFormation(FormationType f)
        {
            switch (f)
            {
                case FormationType.F433: return FormationType.F442;
                case FormationType.F442: return FormationType.F4231;
                case FormationType.F4231: return FormationType.F352;
                case FormationType.F352: return FormationType.F4141;
                case FormationType.F4141: return FormationType.F532;
                default: return FormationType.F433;
            }
        }

        private static string FormationName(FormationType f)
        {
            switch (f)
            {
                case FormationType.F442: return "4-4-2";
                case FormationType.F4231: return "4-2-3-1";
                case FormationType.F352: return "3-5-2";
                case FormationType.F4141: return "4-1-4-1";
                case FormationType.F532: return "5-3-2";
                default: return "4-3-3";
            }
        }

        private static TacticalStyle NextStyle(TacticalStyle s)
        {
            switch (s)
            {
                case TacticalStyle.Balanced: return TacticalStyle.Possession;
                case TacticalStyle.Possession: return TacticalStyle.HighPress;
                case TacticalStyle.HighPress: return TacticalStyle.Counter;
                case TacticalStyle.Counter: return TacticalStyle.Defensive;
                case TacticalStyle.Defensive: return TacticalStyle.AllOutAttack;
                default: return TacticalStyle.Balanced;
            }
        }

        private static string StyleName(TacticalStyle s)
        {
            switch (s)
            {
                case TacticalStyle.Possession: return Loc.T("مالکیت توپ", "Possession");
                case TacticalStyle.HighPress: return Loc.T("پرس بالا", "High press");
                case TacticalStyle.Counter: return Loc.T("ضدحمله", "Counter");
                case TacticalStyle.Defensive: return Loc.T("دفاعی", "Defensive");
                case TacticalStyle.AllOutAttack: return Loc.T("حمله همه‌جانبه", "All out attack");
                default: return Loc.T("متعادل", "Balanced");
            }
        }
    }
}
