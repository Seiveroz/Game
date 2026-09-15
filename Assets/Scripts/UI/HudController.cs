// -----------------------------------------------------------------------------
//  HudController.cs — the match interface, drawn entirely in code (IMGUI) so the
//  project needs no imported UI assets.
//
//  Everything on screen is live game data: the scoreboard, the clock, the
//  possession bar, the player card of the footballer you control (stamina, rating
//  and what he is doing right now), the commentary feed, the match statistics
//  panel, action feedback and the goal celebration.
//
//  The whole layout mirrors itself when the language is Persian (RTL).
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.Match;

namespace FootballLife.UI
{
    public class HudController : MonoBehaviour
    {
        public bool showDebug;
        public bool showStats = true;

        private GUIStyle panel, panelDark, title, big, normal, small, feed, hint, accentText;
        private Texture2D texPanel, texPanelDark, texAccent, texBarBg, texHomeKit, texAwayKit, texWhite, texBlack;
        private Font uiFont;
        private bool built;

        private string actionLabel = "";
        private float actionTimer;

        private string goalText = "";
        private float goalTimer;

        private string cameraLabel = "";
        private float cameraLabelTimer;

        private bool paused;
        private int lastScore0 = -1, lastScore1 = -1;

        private readonly List<string> feedLines = new List<string>(8);

        // ------------------------------------------------------------------ build
        public void Build()
        {
            if (built) return;
            built = true;

            texWhite = Solid(Color.white);
            texBlack = Solid(new Color(0f, 0f, 0f, 0.55f));
            texPanel = Rounded(0.82f, 0.86f, 0.92f, 0.90f, 0.72f, 0.94f);
            texPanelDark = Rounded(0.05f, 0.07f, 0.10f, 0.86f, 0.72f, 0.94f);
            texAccent = Solid(new Color(0.16f, 0.92f, 0.62f, 1f));
            texBarBg = Solid(new Color(1f, 1f, 1f, 0.16f));
            texHomeKit = Solid(KitColour(0));
            texAwayKit = Solid(KitColour(1));

            uiFont = FindUIFont();
            BuildStyles();
        }

        private Color KitColour(int team)
        {
            MatchConfig cfg = GameRoot.I != null ? GameRoot.I.config : null;
            if (cfg != null)
            {
                if (team == 0) return cfg.home.primary;
                return cfg.away.primary;
            }
            return team == 0 ? Color.red : Color.blue;
        }

        private void BuildStyles()
        {
            panel = new GUIStyle(GUI.skin.box);
            panel.normal.background = texPanelDark;
            panel.padding = new RectOffset(12, 12, 8, 8);
            if (uiFont != null) panel.font = uiFont;

            panelDark = new GUIStyle(panel);
            panelDark.normal.background = texPanel;

            title = new GUIStyle(GUI.skin.label);
            title.fontSize = 20;
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = Color.white;
            if (uiFont != null) title.font = uiFont;

            big = new GUIStyle(title);
            big.fontSize = 34;

            normal = new GUIStyle(GUI.skin.label);
            normal.fontSize = 15;
            normal.normal.textColor = new Color(0.92f, 0.95f, 1f);
            normal.wordWrap = true;
            if (uiFont != null) normal.font = uiFont;

            small = new GUIStyle(normal);
            small.fontSize = 12;
            small.normal.textColor = new Color(0.78f, 0.83f, 0.9f);

            feed = new GUIStyle(small);
            feed.fontSize = 13;

            hint = new GUIStyle(small);
            hint.fontSize = 12;
            hint.normal.textColor = new Color(0.75f, 0.95f, 0.85f);

            accentText = new GUIStyle(title);
            accentText.fontSize = 16;
            accentText.normal.textColor = new Color(0.16f, 0.92f, 0.62f);
        }

        private static Texture2D Solid(Color c)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            for (int y = 0; y < 2; y++) for (int x = 0; x < 2; x++) t.SetPixel(x, y, c);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        /// <summary>A 9-slice style panel: soft corners, subtle border.</summary>
        private static Texture2D Rounded(float r, float g, float b, float a, float border, float borderA)
        {
            const int S = 24;
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            Color fill = new Color(r, g, b, a);
            Color line = new Color(1f, 1f, 1f, borderA * 0.35f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Min(x, S - 1 - x);
                    float dy = Mathf.Min(y, S - 1 - y);
                    float d = Mathf.Min(dx, dy);
                    bool corner = dx < 6f && dy < 6f;
                    float dist = Mathf.Sqrt((6f - dx) * (6f - dx) + (6f - dy) * (6f - dy));
                    if (corner && dist > 6f) { t.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    Color c = (corner && dist > 5f) ? line : fill;
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        /// <summary>
        /// A font that can actually draw Persian.  Unity's built in font has no
        /// Arabic glyphs, so the system fonts are searched for one that does.
        /// Drop a .ttf into Assets/Fonts and it is used automatically.
        /// </summary>
        private static Font FindUIFont()
        {
            try
            {
                Font[] available = Font.GetOSInstalledFontNames() != null ? Resources.FindObjectsOfTypeAll<Font>() : null;
                if (available != null)
                {
                    for (int i = 0; i < available.Length; i++)
                    {
                        string n = available[i] != null ? available[i].name.ToLowerInvariant() : "";
                        if (n.Contains("vazir") || n.Contains("iran") || n.Contains("naskh") || n.Contains("arabic"))
                            return available[i];
                    }
                }
            }
            catch { /* the font search is best effort */ }

            string[] candidates =
            {
                "Vazirmatn", "Vazir", "IRANSans", "IRANYekan", "Sahel", "Shabnam",
                "Noto Naskh Arabic", "Noto Sans Arabic", "Tahoma", "Arial Unicode MS",
                "Geeza Pro", "Al Nile", "Baghdad", "Segoe UI", "Arial", "Helvetica"
            };
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(candidates, 18);
                if (f != null) return f;
            }
            catch { /* fall through to the built in font */ }
            return null;
        }

        // ------------------------------------------------------------------ api
        public void PulseAction(string label) { actionLabel = label; actionTimer = 1.1f; }
        public void SetDebug(bool on) { showDebug = on; }
        public void TogglePause(bool p) { paused = p; }
        public void SetCameraLabel(string label) { cameraLabel = label; cameraLabelTimer = 2.2f; }

        public void RefreshHints()
        {
            bool rtl = Loc.IsPersian;
            hints.Clear();
            if (rtl)
            {
                hints.Add("WASD حرکت • Shift دویدن");
                hints.Add("Space پاس • ماوس چپ شوت • ماوس راست سانتر");
                hints.Add("E تعویض بازیکن • C تکل");
                hints.Add("V دوربین • X حرکت آهسته • H آمار • F1 اشکال‌زدایی • P توقف");
            }
            else
            {
                hints.Add("WASD move  •  Shift sprint");
                hints.Add("Space pass  •  Left mouse shoot  •  Right mouse cross");
                hints.Add("E switch player  •  C tackle");
                hints.Add("V camera  •  X slow motion  •  H stats  •  F1 debug  •  P pause");
            }
        }

        private readonly List<string> hints = new List<string>(6);

        // ------------------------------------------------------------------ draw
        private void OnGUI()
        {
            if (!built) Build();
            if (GameRoot.I == null) return;

            float dt = Time.unscaledDeltaTime;
            if (actionTimer > 0f) actionTimer -= dt;
            if (goalTimer > 0f) goalTimer -= dt;
            if (cameraLabelTimer > 0f) cameraLabelTimer -= dt;

            if (uiFont != null && GUI.skin.font != uiFont)
            {
                GUI.skin.font = uiFont;
                BuildStyles();
            }

            MatchEngine me = MatchEngine.I;
            if (me == null) return;

            DetectGoal(me);
            RefreshFeed(me);

            float w = Screen.width, h = Screen.height;
            bool rtl = Loc.IsPersian;

            DrawScoreboard(me, w, h);
            DrawStats(me, w, h, rtl);
            DrawPlayerCard(me, w, h, rtl);
            DrawFeed(me, w, h, rtl);
            DrawAction(w, h);
            DrawGoalBanner(w, h);
            DrawCameraLabel(w, h);
            if (paused) DrawPause(w, h);
            if (showDebug) DrawDebug(me, h);
        }

        private void DetectGoal(MatchEngine me)
        {
            if (lastScore0 < 0) { lastScore0 = me.score[0]; lastScore1 = me.score[1]; return; }
            if (me.score[0] != lastScore0 || me.score[1] != lastScore1)
            {
                int scorerTeam = me.score[0] != lastScore0 ? 0 : 1;
                lastScore0 = me.score[0]; lastScore1 = me.score[1];
                goalText = Loc.T("گــل!  ", "G O A L !   ") + ClubName(scorerTeam);
                goalTimer = 3.4f;
            }
        }

        private string ClubName(int team)
        {
            MatchConfig cfg = GameRoot.I.config;
            if (cfg == null) return team == 0 ? "HOME" : "AWAY";
            return Loc.IsPersian ? cfg.Team(team).clubName : cfg.Team(team).shortName;
        }

        private void RefreshFeed(MatchEngine me)
        {
            feedLines.Clear();
            List<CommentaryLine> lines = me.commentary.lines;
            int start = Mathf.Max(0, lines.Count - 6);
            for (int i = lines.Count - 1; i >= start; i--)
            {
                CommentaryLine l = lines[i];
                feedLines.Add(Loc.IsPersian ? PersianText.Shape(l.fa) : l.en);
            }
        }

        private void DrawScoreboard(MatchEngine me, float w, float h)
        {
            float bw = Mathf.Min(430f, w * 0.5f);
            Rect r = new Rect((w - bw) * 0.5f, 10f, bw, 62f);
            GUI.Box(r, GUIContent.none, panel);

            // kit colour chips
            GUI.DrawTexture(new Rect(r.x + 10f, r.y + 12f, 8f, 38f), texHomeKit);
            GUI.DrawTexture(new Rect(r.xMax - 18f, r.y + 12f, 8f, 38f), texAwayKit);

            MatchConfig cfg = GameRoot.I.config;
            string home = cfg != null ? cfg.home.shortName : "HOM";
            string away = cfg != null ? cfg.away.shortName : "AWY";
            string score = me.score[0] + " - " + me.score[1];
            if (Loc.IsPersian) score = PersianText.Digits(score);

            GUI.Label(new Rect(r.x + 24f, r.y + 8f, 130f, 26f), home, title);
            GUI.Label(new Rect(r.xMax - 150f, r.y + 8f, 130f, 26f), away, title);
            GUIStyle centre = new GUIStyle(big);
            centre.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x + r.width * 0.5f - 70f, r.y + 4f, 140f, 30f), score, centre);

            string clockText = me.ClockText();
            if (Loc.IsPersian) clockText = PersianText.Digits(clockText);
            GUIStyle clockStyle = new GUIStyle(small);
            clockStyle.alignment = TextAnchor.MiddleCenter;
            clockStyle.normal.textColor = new Color(0.16f, 0.92f, 0.62f);
            GUI.Label(new Rect(r.x + r.width * 0.5f - 80f, r.y + 34f, 160f, 20f),
                clockText + "   " + Loc.T("نیمه ", "Half ") + PersianText.Digits(me.currentHalf.ToString()), clockStyle);

            // possession bar under the scoreboard
            float p = GameRoot.I.stats != null ? GameRoot.I.stats.PossessionPercent(0) : 0.5f;
            Rect bar = new Rect(r.x + 14f, r.yMax - 12f, r.width - 28f, 6f);
            GUI.DrawTexture(bar, texBarBg);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * p, bar.height), texHomeKit);
            GUI.DrawTexture(new Rect(bar.x + bar.width * p, bar.y, bar.width * (1f - p), bar.height), texAwayKit);
        }

        private void DrawStats(MatchEngine me, float w, float h, bool rtl)
        {
            if (!showStats || GameRoot.I.stats == null) return;
            float bw = 300f, bh = 168f;
            Rect r = new Rect(w - bw - 14f, 86f, bw, bh);
            GUI.Box(r, GUIContent.none, panel);

            TeamMatchStats a = GameRoot.I.stats.team[0];
            TeamMatchStats b = GameRoot.I.stats.team[1];
            MatchConfig cfg = GameRoot.I.config;
            string ha = cfg != null ? cfg.home.shortName : "HOM";
            string hb = cfg != null ? cfg.away.shortName : "AWY";

            GUI.Label(new Rect(r.x + 12f, r.y + 6f, bw - 24f, 22f),
                Loc.T("آمار مسابقه", "Match stats"), title);

            string[] labels = Loc.IsPersian
                ? new string[] { "مالکیت", "شوت", "شوت در چارچوب", "پاس", "دقت پاس", "سانتر", "تکل", "کرنر" }
                : new string[] { "Possession", "Shots", "On target", "Passes", "Pass accuracy", "Crosses", "Tackles", "Corners" };

            float total = Mathf.Max(1f, a.possessionSeconds + b.possessionSeconds);
            string[] left = new string[]
            {
                Mathf.RoundToInt(100f * a.possessionSeconds / total) + "%",
                a.shots.ToString(), a.shotsOnTarget.ToString(), a.passes.ToString(),
                Mathf.RoundToInt(a.PassAccuracy * 100f) + "%", a.crosses.ToString(), a.tackles.ToString(), a.corners.ToString()
            };
            string[] right = new string[]
            {
                Mathf.RoundToInt(100f * b.possessionSeconds / total) + "%",
                b.shots.ToString(), b.shotsOnTarget.ToString(), b.passes.ToString(),
                Mathf.RoundToInt(b.PassAccuracy * 100f) + "%", b.crosses.ToString(), b.tackles.ToString(), b.corners.ToString()
            };

            float y = r.y + 32f;
            for (int i = 0; i < labels.Length; i++)
            {
                GUIStyle mid = new GUIStyle(small);
                mid.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(r.x + 70f, y, bw - 140f, 16f), labels[i], mid);
                GUIStyle ls = new GUIStyle(small); ls.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(r.x + 12f, y, 56f, 16f), Loc.IsPersian ? PersianText.Digits(left[i]) : left[i], ls);
                GUIStyle rs = new GUIStyle(small); rs.alignment = TextAnchor.MiddleRight;
                GUI.Label(new Rect(r.xMax - 68f, y, 56f, 16f), Loc.IsPersian ? PersianText.Digits(right[i]) : right[i], rs);
                y += 16.5f;
            }
        }

        private void DrawPlayerCard(MatchEngine me, float w, float h, bool rtl)
        {
            PlayerEntity p = GameRoot.I.humanPlayer;
            if (p == null) return;
            float bw = 296f, bh = 104f;
            Rect r = new Rect(rtl ? w - bw - 14f : 14f, h - bh - 14f, bw, bh);
            GUI.Box(r, GUIContent.none, panel);

            GUI.DrawTexture(new Rect(r.x + 8f, r.y + 10f, 6f, 44f), texAccent);

            string name = p.Attributes.name;
            if (Loc.IsPersian && !string.IsNullOrEmpty(p.Attributes.persianName)) name = p.Attributes.persianName;
            GUI.Label(new Rect(r.x + 22f, r.y + 6f, bw - 60f, 22f), name + "  #" + p.shirtNumber.ToString(), title);

            string role = Loc.T(RoleFa(p.Attributes.role), p.Attributes.role.ToString());
            GUI.Label(new Rect(r.x + 22f, r.y + 28f, 160f, 18f), role + "   " + Loc.T("امتیاز ", "rating ") +
                Loc.T(RatingText(p), RatingText(p)), small);

            // stamina
            GUI.Label(new Rect(r.x + 22f, r.y + 50f, 60f, 16f), Loc.T("توان", "Stamina"), small);
            Rect bar = new Rect(r.x + 78f, r.y + 54f, bw - 100f, 8f);
            GUI.DrawTexture(bar, texBarBg);
            float s = Mathf.Clamp01(p.Stamina01);
            Color sc = s > 0.6f ? new Color(0.2f, 0.9f, 0.5f) : (s > 0.3f ? new Color(0.95f, 0.8f, 0.2f) : new Color(0.95f, 0.3f, 0.25f));
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * s, bar.height), Solid(sc));

            // what the player is doing right now
            string act = p.brain != null ? p.brain.decisionLabel : "";
            GUI.Label(new Rect(r.x + 22f, r.y + 70f, bw - 30f, 18f),
                Loc.T("وضعیت: ", "Action: ") + (string.IsNullOrEmpty(act) ? "-" : act), accentText);
            float speedNow = p.motor != null ? p.motor.Speed : 0f;
            GUI.Label(new Rect(r.x + 22f, r.y + 86f, bw - 30f, 16f),
                Loc.T("سرعت ", "Speed ") + speedNow.ToString("0.0") + Loc.T(" متر/ثانیه", " m/s"), small);
        }

        private static string RoleFa(FootballLife.Football.Role r)
        {
            switch (r)
            {
                case FootballLife.Football.Role.GK: return "دروازه‌بان";
                case FootballLife.Football.Role.CB: return "مدافع میانی";
                case FootballLife.Football.Role.LB: return "دفاع چپ";
                case FootballLife.Football.Role.RB: return "دفاع راست";
                case FootballLife.Football.Role.DM: return "هافبک دفاعی";
                case FootballLife.Football.Role.CM: return "هافبک میانی";
                case FootballLife.Football.Role.AM: return "هافبک هجومی";
                case FootballLife.Football.Role.LW: return "وینگر چپ";
                case FootballLife.Football.Role.RW: return "وینگر راست";
                default: return "مهاجم";
            }
        }

        private string RatingText(PlayerEntity p)
        {
            float r = 0f;
            if (GameRoot.I.stats != null) r = GameRoot.I.stats.For(p).Rating;
            return r.ToString("0.0");
        }

        private void DrawFeed(MatchEngine me, float w, float h, bool rtl)
        {
            float bw = 330f, bh = 116f;
            Rect r = new Rect(rtl ? 14f : w - bw - 14f, h - bh - 14f, bw, bh);
            GUI.Box(r, GUIContent.none, panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 4f, bw - 24f, 20f), Loc.T("گزارش زنده", "Live commentary"), title);
            float y = r.y + 26f;
            for (int i = 0; i < feedLines.Count; i++)
            {
                GUIStyle st = feed;
                if (i == 0) { st = new GUIStyle(feed); st.normal.textColor = Color.white; }
                GUI.Label(new Rect(r.x + 12f, y, bw - 24f, 17f), feedLines[i], st);
                y += 16f;
            }
        }

        private void DrawAction(float w, float h)
        {
            if (actionTimer <= 0f || string.IsNullOrEmpty(actionLabel)) return;
            float a = Mathf.Clamp01(actionTimer / 1.1f);
            GUIStyle st = new GUIStyle(title);
            st.alignment = TextAnchor.MiddleCenter;
            st.normal.textColor = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(w * 0.5f - 150f, h - 130f, 300f, 30f), actionLabel, st);
        }

        private void DrawGoalBanner(float w, float h)
        {
            if (goalTimer <= 0f) return;
            float t = 1f - goalTimer / 3.4f;
            float scale = Mathf.Clamp01(t * 6f);
            float alpha = goalTimer < 0.8f ? goalTimer / 0.8f : 1f;
            float bw = 520f * Mathf.Lerp(0.7f, 1f, scale), bh = 96f;
            Rect r = new Rect((w - bw) * 0.5f, h * 0.36f - bh * 0.5f, bw, bh);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Box(r, GUIContent.none, panel);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4f), texAccent);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 4f, r.width, 4f), texAccent);
            GUIStyle st = new GUIStyle(big);
            st.alignment = TextAnchor.MiddleCenter;
            st.normal.textColor = new Color(0.16f, 0.92f, 0.62f);
            GUI.Label(r, goalText, st);
            GUI.color = Color.white;
        }

        private void DrawCameraLabel(float w, float h)
        {
            if (cameraLabelTimer <= 0f) return;
            float a = Mathf.Clamp01(cameraLabelTimer / 2.2f);
            GUIStyle st = new GUIStyle(small);
            st.normal.textColor = new Color(1f, 1f, 1f, a);
            st.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(w * 0.5f - 150f, h * 0.5f - 60f, 300f, 24f), cameraLabel, st);
        }

        private void DrawPause(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), texBlack);
            Rect r = new Rect(w * 0.5f - 190f, h * 0.5f - 70f, 380f, 140f);
            GUI.Box(r, GUIContent.none, panel);
            GUIStyle st = new GUIStyle(title);
            st.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x, r.y + 16f, r.width, 30f), Loc.T("بازی متوقف شده", "Match paused"), st);
            GUIStyle st2 = new GUIStyle(normal);
            st2.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x + 10f, r.y + 54f, r.width - 20f, 24f), Loc.T("P ادامه بازی", "P to continue"), st2);
            GUI.Label(new Rect(r.x + 10f, r.y + 78f, r.width - 20f, 24f), Loc.T("V دوربین • H آمار", "V camera  •  H stats"), st2);
            GUI.Label(new Rect(r.x + 10f, r.y + 102f, r.width - 20f, 24f), Loc.T("F1 اطلاعات اشکال‌زدایی", "F1 debug info"), st2);
        }

        private void DrawHints()
        {
            if (hints.Count == 0) RefreshHints();
        }

        private void DrawDebug(MatchEngine me, float h)
        {
            if (GameRoot.I.teams == null) return;
            Rect r = new Rect(10f, 150f, 340f, 40f + 22f * 12f);
            GUI.Box(r, GUIContent.none, panel);
            float y = r.y + 6f;
            GUI.Label(new Rect(r.x + 10f, y, 320f, 20f), "DEBUG  (" + me.state + ")", title);
            y += 22f;

            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            BallController ball = BallController.I;
            sb.Append("ball  x ").Append(ball.transform.position.x.ToString("0.0"))
              .Append("  z ").Append(ball.transform.position.z.ToString("0.0"))
              .Append("  y ").Append(ball.transform.position.y.ToString("0.00"))
              .Append("  v ").Append(ball.Speed.ToString("0.0"));
            GUI.Label(new Rect(r.x + 10f, y, 320f, 18f), sb.ToString(), small); y += 18f;

            sb.Length = 0;
            sb.Append("possession ").Append(ball.possessionTeam)
              .Append("  owner ").Append(ball.owner != null ? ShortName(ball.owner) : "-")
              .Append("  intent ").Append(ball.intent);
            GUI.Label(new Rect(r.x + 10f, y, 320f, 18f), sb.ToString(), small); y += 18f;

            for (int t = 0; t < 2; t++)
            {
                TeamController team = GameRoot.I.teams[t];
                if (team == null) continue;
                sb.Length = 0;
                sb.Append("team ").Append(t).Append("  ").Append(team.phase).Append("  line ").Append(team.defensiveLineX.ToString("0.0"));
                GUI.Label(new Rect(r.x + 10f, y, 320f, 18f), sb.ToString(), small); y += 18f;
                for (int i = 0; i < team.players.Count && i < 11; i++)
                {
                    PlayerEntity p = team.players[i];
                    if (p == null) continue;
                    sb.Length = 0;
                    sb.Append(p.shirtNumber.ToString().PadLeft(2));
                    sb.Append(" ").Append(p.attributes.role.ToString().PadRight(3));
                    sb.Append(" ").Append(p.brain != null ? p.brain.decisionLabel : "-");
                    sb.Append("  chase:").Append(p.chasePermit ? "Y" : "n");
                    sb.Append(" press:").Append(p.isPresser ? "Y" : "n");
                    sb.Append(" cov:").Append(p.isCover ? "Y" : "n");
                    sb.Append(" st:").Append(p.Stamina01.ToString("0.00"));
                    GUI.Label(new Rect(r.x + 10f, y, 330f, 18f), sb.ToString(), small);
                    y += 18f;
                }
            }
        }

        private static string ShortName(PlayerEntity p)
        {
            string n = p.Attributes.name;
            if (string.IsNullOrEmpty(n)) return "#" + p.shirtNumber;
            int sp = n.IndexOf(' ');
            return sp > 0 ? n.Substring(0, sp) : n;
        }
    }
}
