// -----------------------------------------------------------------------------
//  MatchStats.cs — the live statistics of a match (possession, passes, shots,
//  xG, tackles, cards, distance covered...).  The HUD reads it, the commentary
//  reads it and the career mode will store it in the player's history.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Football;

namespace FootballLife.Match
{
    public class TeamMatchStats
    {
        public int goals, shots, shotsOnTarget, bigChances;
        public int passes, passesCompleted, keyPasses;
        public int crosses, crossesCompleted;
        public int dribbles, dribblesWon;
        public int tackles, tacklesWon, interceptions, fouls, cards;
        public int offsides, corners, throwIns, goalKicks, freeKicks;
        public int saves, clearances, headers, aerialsWon, losses;
        public float distanceCovered, xG, xGA;
        public float possessionSeconds;

        public float PassAccuracy { get { return passes > 0 ? passesCompleted / (float)passes : 0f; } }
        public float ShotAccuracy { get { return shots > 0 ? shotsOnTarget / (float)shots : 0f; } }
        public float CrossAccuracy { get { return crosses > 0 ? crossesCompleted / (float)crosses : 0f; } }
        public float TackleSuccess { get { return tackles > 0 ? tacklesWon / (float)tackles : 0f; } }
    }

    public class PlayerMatchStats
    {
        public PlayerEntity player;
        public int goals, assists, shots, shotsOnTarget, passes, passesCompleted, keyPasses;
        public int crosses, crossesCompleted, dribbles, dribblesWon, tackles, tacklesWon;
        public int interceptions, headers, headersWon, saves, shotsFaced, clearances, fouls, cards;
        public int touches, losses, distanceTravelled;
        public float distance, xG;
        public Vector3 lastPosition;

        public float PassAccuracy { get { return passes > 0 ? passesCompleted / (float)passes : 0f; } }

        /// <summary>Football-Manager style rating from 1.0 to 10.0.</summary>
        public float Rating
        {
            get
            {
                float r = 6.4f;
                r += goals * 1.15f;
                r += assists * 0.75f;
                r += keyPasses * 0.12f;
                r += headersWon * 0.05f;
                r += tacklesWon * 0.10f;
                r += interceptions * 0.08f;
                r += crossesCompleted * 0.10f;
                r += dribblesWon * 0.06f;
                r += saves * 0.22f;
                r += (passesCompleted - passes * 0.75f) * 0.012f;
                r -= losses * 0.05f;
                r -= fouls * 0.05f;
                r -= shots * 0.02f;
                r -= cards * 0.35f;
                return Mathf.Clamp(r, 3.0f, 10f);
            }
        }
    }

    public class MatchStats
    {
        public readonly TeamMatchStats[] team = { new TeamMatchStats(), new TeamMatchStats() };
        private readonly Dictionary<PlayerEntity, PlayerMatchStats> players = new Dictionary<PlayerEntity, PlayerMatchStats>(32);
        public readonly List<string> feed = new List<string>(64);

        public float totalPlaySeconds;

        public PlayerMatchStats For(PlayerEntity p)
        {
            if (p == null) return null;
            PlayerMatchStats s;
            if (!players.TryGetValue(p, out s))
            {
                s = new PlayerMatchStats();
                s.player = p;
                s.lastPosition = p.transform.position;
                players[p] = s;
            }
            return s;
        }

        public IEnumerable<PlayerMatchStats> AllPlayers { get { return players.Values; } }

        public void Reset()
        {
            team[0] = new TeamMatchStats();
            team[1] = new TeamMatchStats();
            players.Clear();
            feed.Clear();
            totalPlaySeconds = 0f;
        }

        public void TickDistance(float dt, bool ballInPlay)
        {
            if (!ballInPlay) return;
            totalPlaySeconds += dt;
            var all = PlayerEntity.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerEntity p = all[i];
                if (p == null) continue;
                PlayerMatchStats s = For(p);
                Vector3 pos = p.transform.position;
                float d = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(s.lastPosition.x, 0f, s.lastPosition.z));
                if (d < 1.5f)      // ignore teleports (restarts, kick offs)
                {
                    s.distance += d;
                    int ti = p.teamIndex;
                    if (ti == 0 || ti == 1) team[ti].distanceCovered += d;
                }
                s.lastPosition = pos;
            }
        }

        public void PossessionTick(float dt, int teamIndex)
        {
            if (teamIndex == 0 || teamIndex == 1) team[teamIndex].possessionSeconds += dt;
        }

        public float PossessionPercent(int teamIndex)
        {
            float a = team[0].possessionSeconds, b = team[1].possessionSeconds;
            float total = a + b;
            if (total < 0.01f) return 50f;
            return (teamIndex == 0 ? a : b) / total * 100f;
        }

        public void Feed(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            feed.Add(line);
            if (feed.Count > 40) feed.RemoveAt(0);
        }

        // ---- event recorders ------------------------------------------------
        public void PassAttempt(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) { s.passes++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1)) team[p.teamIndex].passes++;
        }

        public void PassComplete(PlayerEntity p, bool progressive)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.passesCompleted++; if (progressive) s.keyPasses++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].passesCompleted++;
                if (progressive) team[p.teamIndex].keyPasses++;
            }
        }

        public void Shot(PlayerEntity p, float xg, bool onTarget)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.shots++; if (onTarget) s.shotsOnTarget++; s.xG += xg; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].shots++;
                if (onTarget) team[p.teamIndex].shotsOnTarget++;
                team[p.teamIndex].xG += xg;
                if (xg > 0.35f) team[p.teamIndex].bigChances++;
            }
        }

        public void Dribble(PlayerEntity p, bool won)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.dribbles++; if (won) s.dribblesWon++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].dribbles++;
                if (won) team[p.teamIndex].dribblesWon++;
            }
        }

        public void Cross(PlayerEntity p, bool completed)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.crosses++; if (completed) s.crossesCompleted++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].crosses++;
                if (completed) team[p.teamIndex].crossesCompleted++;
            }
        }

        public void Tackle(PlayerEntity p, bool won)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.tackles++; if (won) s.tacklesWon++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].tackles++;
                if (won) team[p.teamIndex].tacklesWon++;
            }
        }

        public void Interception(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) s.interceptions++;
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1)) team[p.teamIndex].interceptions++;
        }

        public void Header(PlayerEntity p, bool won)
        {
            PlayerMatchStats s = For(p);
            if (s != null) { s.headers++; if (won) s.headersWon++; }
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1))
            {
                team[p.teamIndex].headers++;
                if (won) team[p.teamIndex].aerialsWon++;
            }
        }

        public void Save(PlayerEntity gk, bool caught)
        {
            PlayerMatchStats s = For(gk);
            if (s != null) s.saves++;
            if (gk != null && (gk.teamIndex == 0 || gk.teamIndex == 1)) team[gk.teamIndex].saves++;
        }

        public void Loss(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) s.losses++;
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1)) team[p.teamIndex].losses++;
        }

        public void Touches(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) s.touches++;
        }

        public void Foul(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) s.fouls++;
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1)) team[p.teamIndex].fouls++;
        }

        public void Clearance(PlayerEntity p)
        {
            PlayerMatchStats s = For(p); if (s != null) s.clearances++;
            if (p != null && (p.teamIndex == 0 || p.teamIndex == 1)) team[p.teamIndex].clearances++;
        }

        /// <summary>Pick the player of the match.</summary>
        public PlayerMatchStats BestPlayer()
        {
            PlayerMatchStats best = null;
            float bestRating = -1f;
            foreach (var kv in players)
            {
                float r = kv.Value.Rating;
                if (r > bestRating) { bestRating = r; best = kv.Value; }
            }
            return best;
        }
    }
}
