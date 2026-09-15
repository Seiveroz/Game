// -----------------------------------------------------------------------------
//  FormationData.cs — the shapes a team can play (STEP 19 of the roadmap, used
//  by the match engine right away).
//
//  Every slot stores a normalised position:
//      x = 0   → on my own goal line
//          = 1   → on the opponent goal line
//      z = -1  → one touchline
//          = 1   → the other touchline
//  plus the role of the player in that slot, so the AI knows what kind of runs
//  and what kind of marking that player should make.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;

namespace FootballLife.AI
{
    [System.Serializable]
    public class FormationSlot
    {
        public string name;
        public Role role;
        [Range(0f, 1f)] public float x;
        [Range(-1f, 1f)] public float z;
        [Tooltip("۰ = فقط عقب بماند، ۱ = تا آخر حمله کند")]
        [Range(0f, 1f)] public float attackingFreedom = 0.5f;
        [Tooltip("تمایل به عرض گرفتن (بال‌ها بالا)")]
        [Range(0f, 1f)] public float holdWidth = 0.4f;
        [Tooltip("تمایل به حرکت به داخل محوطه هنگام سانتر")]
        [Range(0f, 1f)] public float boxRunner = 0.2f;

        public FormationSlot(string name, Role role, float x, float z, float attackingFreedom, float holdWidth, float boxRunner)
        {
            this.name = name; this.role = role; this.x = x; this.z = z;
            this.attackingFreedom = attackingFreedom; this.holdWidth = holdWidth; this.boxRunner = boxRunner;
        }
    }

    public class FormationData
    {
        public string name;
        public FormationType type;
        public FormationSlot[] slots;

        public int Count { get { return slots != null ? slots.Length : 0; } }

        public static FormationData Get(FormationType type)
        {
            switch (type)
            {
                case FormationType.F442: return F442();
                case FormationType.F4231: return F4231();
                case FormationType.F352: return F352();
                case FormationType.F4141: return F4141();
                case FormationType.F532: return F532();
                default: return F433();
            }
        }

        private static FormationSlot S(string n, Role r, float x, float z, float af, float hw, float br)
        { return new FormationSlot(n, r, x, z, af, hw, br); }

        public static FormationData F433()
        {
            FormationData f = new FormationData();
            f.name = "4-3-3"; f.type = FormationType.F433;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RB",  Role.RB, 0.24f, 0.72f, 0.35f, 0.75f, 0.05f),
                S("RCB", Role.CB, 0.18f, 0.24f, 0.10f, 0.20f, 0.55f),
                S("LCB", Role.CB, 0.18f,-0.24f, 0.10f, 0.20f, 0.55f),
                S("LB",  Role.LB, 0.24f,-0.72f, 0.35f, 0.75f, 0.05f),
                S("DM",  Role.DM, 0.36f, 0.00f, 0.25f, 0.20f, 0.15f),
                S("RCM", Role.CM, 0.50f, 0.28f, 0.55f, 0.35f, 0.45f),
                S("LCM", Role.CM, 0.50f,-0.28f, 0.55f, 0.35f, 0.45f),
                S("RW",  Role.RW, 0.72f, 0.78f, 0.85f, 0.90f, 0.35f),
                S("ST",  Role.ST, 0.82f, 0.00f, 0.90f, 0.15f, 0.95f),
                S("LW",  Role.LW, 0.72f,-0.78f, 0.85f, 0.90f, 0.35f),
            };
            return f;
        }

        public static FormationData F442()
        {
            FormationData f = new FormationData();
            f.name = "4-4-2"; f.type = FormationType.F442;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RB",  Role.RB, 0.23f, 0.70f, 0.30f, 0.70f, 0.05f),
                S("RCB", Role.CB, 0.17f, 0.24f, 0.08f, 0.20f, 0.55f),
                S("LCB", Role.CB, 0.17f,-0.24f, 0.08f, 0.20f, 0.55f),
                S("LB",  Role.LB, 0.23f,-0.70f, 0.30f, 0.70f, 0.05f),
                S("RM",  Role.RW, 0.52f, 0.82f, 0.60f, 0.95f, 0.30f),
                S("RCM", Role.CM, 0.44f, 0.26f, 0.40f, 0.30f, 0.40f),
                S("LCM", Role.CM, 0.44f,-0.26f, 0.40f, 0.30f, 0.40f),
                S("LM",  Role.LW, 0.52f,-0.82f, 0.60f, 0.95f, 0.30f),
                S("RST", Role.ST, 0.79f, 0.16f, 0.85f, 0.10f, 0.95f),
                S("LST", Role.ST, 0.79f,-0.16f, 0.85f, 0.10f, 0.95f),
            };
            return f;
        }

        public static FormationData F4231()
        {
            FormationData f = new FormationData();
            f.name = "4-2-3-1"; f.type = FormationType.F4231;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RB",  Role.RB, 0.24f, 0.72f, 0.35f, 0.75f, 0.05f),
                S("RCB", Role.CB, 0.18f, 0.24f, 0.08f, 0.20f, 0.55f),
                S("LCB", Role.CB, 0.18f,-0.24f, 0.08f, 0.20f, 0.55f),
                S("LB",  Role.LB, 0.24f,-0.72f, 0.35f, 0.75f, 0.05f),
                S("RDM", Role.DM, 0.36f, 0.20f, 0.20f, 0.25f, 0.10f),
                S("LDM", Role.DM, 0.36f,-0.20f, 0.20f, 0.25f, 0.10f),
                S("RW",  Role.RW, 0.60f, 0.82f, 0.80f, 0.90f, 0.30f),
                S("AM",  Role.AM, 0.62f, 0.00f, 0.80f, 0.25f, 0.70f),
                S("LW",  Role.LW, 0.60f,-0.82f, 0.80f, 0.90f, 0.30f),
                S("ST",  Role.ST, 0.83f, 0.00f, 0.90f, 0.15f, 0.95f),
            };
            return f;
        }

        public static FormationData F352()
        {
            FormationData f = new FormationData();
            f.name = "3-5-2"; f.type = FormationType.F352;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RCB", Role.CB, 0.18f, 0.30f, 0.10f, 0.25f, 0.55f),
                S("CB",  Role.CB, 0.16f, 0.00f, 0.08f, 0.15f, 0.55f),
                S("LCB", Role.CB, 0.18f,-0.30f, 0.10f, 0.25f, 0.55f),
                S("RWB", Role.RB, 0.50f, 0.88f, 0.65f, 0.95f, 0.15f),
                S("RCM", Role.CM, 0.44f, 0.30f, 0.45f, 0.30f, 0.40f),
                S("DM",  Role.DM, 0.36f, 0.00f, 0.20f, 0.15f, 0.10f),
                S("LCM", Role.CM, 0.44f,-0.30f, 0.45f, 0.30f, 0.40f),
                S("LWB", Role.LB, 0.50f,-0.88f, 0.65f, 0.95f, 0.15f),
                S("RST", Role.ST, 0.80f, 0.18f, 0.85f, 0.10f, 0.95f),
                S("LST", Role.ST, 0.80f,-0.18f, 0.85f, 0.10f, 0.95f),
            };
            return f;
        }

        public static FormationData F4141()
        {
            FormationData f = new FormationData();
            f.name = "4-1-4-1"; f.type = FormationType.F4141;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RB",  Role.RB, 0.23f, 0.70f, 0.30f, 0.70f, 0.05f),
                S("RCB", Role.CB, 0.17f, 0.24f, 0.08f, 0.20f, 0.55f),
                S("LCB", Role.CB, 0.17f,-0.24f, 0.08f, 0.20f, 0.55f),
                S("LB",  Role.LB, 0.23f,-0.70f, 0.30f, 0.70f, 0.05f),
                S("DM",  Role.DM, 0.34f, 0.00f, 0.18f, 0.15f, 0.10f),
                S("RM",  Role.RW, 0.56f, 0.84f, 0.55f, 0.95f, 0.25f),
                S("RCM", Role.CM, 0.50f, 0.24f, 0.45f, 0.30f, 0.40f),
                S("LCM", Role.CM, 0.50f,-0.24f, 0.45f, 0.30f, 0.40f),
                S("LM",  Role.LW, 0.56f,-0.84f, 0.55f, 0.95f, 0.25f),
                S("ST",  Role.ST, 0.82f, 0.00f, 0.90f, 0.15f, 0.95f),
            };
            return f;
        }

        public static FormationData F532()
        {
            FormationData f = new FormationData();
            f.name = "5-3-2"; f.type = FormationType.F532;
            f.slots = new[]
            {
                S("GK",  Role.GK, 0.035f, 0.00f, 0.00f, 0.00f, 0.00f),
                S("RB",  Role.RB, 0.25f, 0.80f, 0.25f, 0.80f, 0.02f),
                S("RCB", Role.CB, 0.16f, 0.34f, 0.06f, 0.25f, 0.55f),
                S("CB",  Role.CB, 0.14f, 0.00f, 0.05f, 0.15f, 0.55f),
                S("LCB", Role.CB, 0.16f,-0.34f, 0.06f, 0.25f, 0.55f),
                S("LB",  Role.LB, 0.25f,-0.80f, 0.25f, 0.80f, 0.02f),
                S("RCM", Role.CM, 0.45f, 0.32f, 0.40f, 0.30f, 0.45f),
                S("CM",  Role.CM, 0.42f, 0.00f, 0.45f, 0.20f, 0.55f),
                S("LCM", Role.CM, 0.45f,-0.32f, 0.40f, 0.30f, 0.45f),
                S("RST", Role.ST, 0.80f, 0.16f, 0.80f, 0.10f, 0.95f),
                S("LST", Role.ST, 0.80f,-0.16f, 0.80f, 0.10f, 0.95f),
            };
            return f;
        }
    }
}
