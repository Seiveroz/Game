// -----------------------------------------------------------------------------
//  GameRoot.cs — the single object every system can talk to.  It is created by
//  GameBootstrap and holds the references (ball, teams, camera, HUD, match).
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Football;
using FootballLife.AI;
using FootballLife.Match;
using FootballLife.UI;

namespace FootballLife.Core
{
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot I;

        [Header("تنظیمات بازی")]
        public GameTuning tuning;
        public MatchConfig config = new MatchConfig();

        [Header("ارجاعات سیستم‌ها (خودکار پر می‌شوند)")]
        public BallController ball;
        public MatchEngine match;
        public TeamController[] teams = new TeamController[2];
        public MatchCamera camera;
        public HudController hud;
        public MatchStats stats;

        [Header("بازیکن انسانی")]
        [Tooltip("بازیکنی که کاربر کنترل می‌کند (می‌تواند هر لحظه عوض شود)")]
        public PlayerEntity humanPlayer;

        public bool IsHumanControlled(PlayerEntity p)
        {
            return p != null && humanPlayer == p;
        }

        private void Awake()
        {
            I = this;
            if (tuning == null) tuning = GetComponent<GameTuning>();
            if (stats == null) stats = new MatchStats();
        }

        public TeamController TeamOf(PlayerEntity p)
        {
            if (p == null) return null;
            if (teams[0] != null && teams[0].Owns(p)) return teams[0];
            if (teams[1] != null && teams[1].Owns(p)) return teams[1];
            return null;
        }

        public int TeamIndexOf(PlayerEntity p)
        {
            if (p == null) return -1;
            if (teams[0] != null && teams[0].Owns(p)) return 0;
            if (teams[1] != null && teams[1].Owns(p)) return 1;
            return -1;
        }

        public TeamController OpponentOf(TeamController t)
        {
            if (teams[0] == t) return teams[1];
            if (teams[1] == t) return teams[0];
            return null;
        }
    }
}
