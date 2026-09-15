// -----------------------------------------------------------------------------
//  PlayerFactory.cs — creates footballers: names, attributes for their role and
//  the actual GameObject (body + kit + motor + brain).
//
//  In the career steps this is what the academy / youth intake / transfer market
//  will use to generate real players for your squad and for the whole world.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.AI;
using FootballLife.Util;

namespace FootballLife.Football
{
    public static class PlayerFactory
    {
        private static readonly string[] firstNames =
        {
            "Ali","Reza","Mehdi","Amir","Sardar","Alireza","Karim","Omid","Vahid","Saeed","Hossein","Milad",
            "Luca","Diego","Marco","Mateo","Joao","Pedro","Luis","Andres","Sergio","Kevin","Thomas","Lars",
            "Youssef","Omar","Karim","Ibrahim","Musa","Yasin","Noah","Elias","Jonas","Felix","Adam","Leo"
        };

        private static readonly string[] lastNames =
        {
            "Ahmadi","Karimi","Rezaei","Hosseini","Mohammadi","Sadeghi","Jafari","Nouri","Ansari","Sharifi",
            "Rossi","Ferrari","Silva","Santos","Garcia","Martinez","Lopez","Muller","Schmidt","Nowak",
            "Kovac","Novak","Petrov","Yilmaz","Demir","Hassan","Rahman","Diallo","Traore","Okafor","Nakamura","Kim"
        };

        public static string RandomName()
        {
            return firstNames[Random.Range(0, firstNames.Length)] + " " + lastNames[Random.Range(0, lastNames.Length)];
        }

        /// <summary>Build a believable attribute sheet for a role at a given quality level.</summary>
        public static PlayerAttributes CreateAttributes(Role role, float overall, int shirtNumber, string name = null)
        {
            PlayerAttributes a = new PlayerAttributes();
            a.fullName = string.IsNullOrEmpty(name) ? RandomName() : name;
            a.role = role;
            a.age = Random.Range(18, 34);
            a.height = role == Role.GK ? Random.Range(1.84f, 1.97f)
                    : (role == Role.CB ? Random.Range(1.80f, 1.94f)
                    : (role == Role.ST ? Random.Range(1.74f, 1.90f)
                    : Random.Range(1.66f, 1.85f)));
            a.weight = Mathf.Clamp(a.height * 42f + Random.Range(-5f, 6f), 58f, 98f);
            a.preferredFoot = Random.value < 0.22f ? Foot.Left : (Random.value < 0.05f ? Foot.Both : Foot.Right);
            a.potential = Mathf.Clamp(Mathf.RoundToInt(overall + Random.Range(2f, 12f)), 50, 96);

            float baseValue = overall;

            // role profile: how much each attribute differs from the player's overall
            float t, p, m;
            switch (role)
            {
                case Role.GK: t = -22f; p = -1f; m = -4f; break;
                case Role.CB: t = -4f; p = 1f; m = 0f; break;
                case Role.LB: case Role.RB: t = -2f; p = 2f; m = 0f; break;
                case Role.DM: t = 2f; p = 0f; m = 2f; break;
                case Role.CM: t = 6f; p = -2f; m = 3f; break;
                case Role.AM: t = 9f; p = -6f; m = 3f; break;
                case Role.LW: case Role.RW: t = 7f; p = -4f; m = 2f; break;
                default: t = 6f; p = 0f; m = 2f; break;   // ST
            }

            float V(float offset) { return Mathf.Clamp(baseValue + offset + Random.Range(-6f, 6f), 25f, 96f); }
            int I(float offset) { return Mathf.RoundToInt(V(offset)); }

            // technical
            a.passing = I(role == Role.CM || role == Role.AM ? t + 4f : t - 4f);
            a.vision = I(role == Role.CM || role == Role.AM ? t + 4f : t - 6f);
            a.dribbling = I(role == Role.LW || role == Role.RW || role == Role.AM ? t + 6f : t - 6f);
            a.ballControl = I(role == Role.ST || role == Role.AM || role == Role.CM ? t + 3f : t - 4f);
            a.finishing = I(role == Role.ST || role == Role.LW || role == Role.RW ? t + 7f : t - 10f);
            a.longShots = I(role == Role.CM || role == Role.AM || role == Role.ST ? t + 2f : t - 12f);
            a.crossing = I(role == Role.LW || role == Role.RW || role == Role.LB || role == Role.RB ? t + 7f : t - 8f);
            a.heading = I(role == Role.CB || role == Role.ST || role == Role.GK ? t + 6f : t - 6f);
            a.tackling = I(role == Role.CB || role == Role.DM || role == Role.LB || role == Role.RB ? t + 7f : t - 14f);
            a.marking = I(role == Role.CB || role == Role.DM || role == Role.LB || role == Role.RB ? t + 6f : t - 15f);
            a.freeKick = I(t - 2f);
            a.weakFoot = Mathf.RoundToInt(Random.Range(30f, 85f));

            // physical
            a.pace = I(role == Role.LW || role == Role.RW || role == Role.LB || role == Role.RB ? p + 8f : role == Role.GK ? p - 20f : p);
            a.acceleration = I(role == Role.LW || role == Role.RW || role == Role.ST ? p + 6f : role == Role.GK ? p - 20f : p);
            a.stamina = I(role == Role.CM || role == Role.DM || role == Role.LB || role == Role.RB ? p + 6f : p);
            a.strength = I(role == Role.CB || role == Role.ST || role == Role.GK ? p + 8f : p - 4f);
            a.agility = I(role == Role.LW || role == Role.RW || role == Role.AM ? p + 6f : p - 2f);
            a.jumping = I(role == Role.CB || role == Role.ST || role == Role.GK ? p + 7f : p - 4f);
            a.balance = I(p);

            // mental
            a.decisions = I(m + 2f);
            a.composure = I(role == Role.ST || role == Role.AM || role == Role.CB ? m + 4f : m);
            a.positioning = I(role == Role.CB || role == Role.DM || role == Role.GK ? m + 5f : m - 3f);
            a.aggression = Mathf.RoundToInt(Random.Range(Mathf.Max(20f, baseValue - 25f), Mathf.Min(99f, baseValue + 18f)));
            a.workRate = Mathf.RoundToInt(Random.Range(Mathf.Max(30f, baseValue - 18f), Mathf.Min(99f, baseValue + 18f)));
            a.teamwork = Mathf.RoundToInt(Random.Range(Mathf.Max(30f, baseValue - 15f), Mathf.Min(99f, baseValue + 15f)));
            a.concentration = I(m);
            a.flair = Mathf.RoundToInt(Random.Range(Mathf.Max(15f, baseValue - 25f), Mathf.Min(99f, baseValue + 20f)));
            a.leadership = Mathf.RoundToInt(Random.Range(20f, 90f));
            a.form = Random.Range(55f, 90f);

            // goalkeeping
            if (role == Role.GK)
            {
                a.gkReflexes = I(6f); a.gkHandling = I(4f); a.gkDiving = I(5f);
                a.gkPositioning = I(5f); a.gkKicking = I(-6f);
            }
            else
            {
                a.gkReflexes = 15; a.gkHandling = 12; a.gkDiving = 12; a.gkPositioning = 14; a.gkKicking = 30;
            }

            return a;
        }

        /// <summary>Create a player GameObject with body, kit, motor and brain.</summary>
        public static PlayerEntity Spawn(TeamController team, int slotIndex, TeamSetup setup, FormationSlot slot,
                                         bool human, Transform parent, out Goalkeeper keeperOut)
        {
            GameObject go = new GameObject((human ? "HUMAN_" : "") + setup.shortName + "_" + (slotIndex + 1) + "_" + slot.name);
            if (parent != null) go.transform.SetParent(parent, false);

            PlayerEntity p = go.AddComponent<PlayerEntity>();
            PlayerMotor motor = go.AddComponent<PlayerMotor>();
            PlayerRig rig = go.AddComponent<PlayerRig>();
            p.motor = motor;
            p.rig = rig;

            // shirt numbers: keepers 1, defenders 2-5, midfield 6-8, attack 9-11
            int number = slotIndex + 1;
            p.shirtNumber = number;
            p.teamIndex = team.teamIndex;
            p.isHuman = human;

            float overall = setup.overall + Random.Range(-6f, 6f) + (human ? 4f : 0f);
            bool isGk = slot.role == Role.GK;
            p.attributes = CreateAttributes(slot.role, overall, number);

            // kit materials
            Material shirt = ShaderKit.LitTex(
                TexKit.Kit(number, setup.primary, setup.secondary, (TexKit.KitPattern)(int)setup.kitPattern),
                Color.white, 0.12f);
            Material shorts = ShaderKit.Lit(setup.shorts, 0.1f);
            Material socks = ShaderKit.Lit(setup.socks, 0.1f);
            Material hair = ShaderKit.Lit(new Color(Random.Range(0.05f, 0.35f), Random.Range(0.03f, 0.2f), Random.Range(0.02f, 0.15f)), 0.1f);

            // goalkeepers wear a distinct kit
            if (isGk)
            {
                Color gkColor = new Color(Random.Range(0.1f, 0.9f), Random.Range(0.1f, 0.9f), Random.Range(0.1f, 0.9f));
                shirt = ShaderKit.LitTex(TexKit.Kit(number, gkColor, Color.black, TexKit.KitPattern.Shoulders), Color.white, 0.15f);
            }

            rig.Build(p, shirt, shorts, socks, hair, isGk);

            keeperOut = null;
            if (isGk)
            {
                Goalkeeper gk = go.AddComponent<Goalkeeper>();
                gk.Initialise(p);
                keeperOut = gk;
                team.keeper = gk;
            }

            // the human player is driven by the input controller, the others by the brain
            if (!human)
            {
                PlayerBrain brain = go.AddComponent<PlayerBrain>();
                brain.Initialise(p);
                p.brain = brain;
            }

            team.AddPlayer(p, slotIndex);

            // place him on his starting spot
            Vector3 start = team.SlotWorldPosition(slot);
            motor.ResetTo(start, new Vector3(Pitch.AttackDir(team.teamIndex), 0f, 0f));

            return p;
        }
    }
}
