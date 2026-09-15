// -----------------------------------------------------------------------------
//  PitchBuilder.cs — builds the pitch: grass with real mowing stripes, every
//  line of a regulation 105x68 m pitch, the goals with nets and the corner flags.
//  Everything is generated geometry, no imported models needed.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Stadium
{
    public static class PitchBuilder
    {
        public static GameObject Build(Transform parent, Texture2D grassTex, Texture2D grassNormal, bool shadows = true)
        {
            GameObject root = new GameObject("Pitch");
            root.transform.SetParent(parent, false);

            Material grassMat = ShaderKit.LitTex(grassTex, new Color(0.85f, 0.95f, 0.85f), 0.05f, new Vector2(11f, 7f));
            if (grassNormal != null && grassMat.HasProperty("_BumpMap"))
            {
                grassMat.SetTexture("_BumpMap", grassNormal);
                grassMat.EnableKeyword("_NORMALMAP");
                ShaderKit.SetFloat(grassMat, "_BumpScale", 0.6f);
            }
            Material lineMat = ShaderKit.Lit(Color.white, 0.25f);
            Material postMat = ShaderKit.Lit(new Color(0.95f, 0.96f, 0.98f), 0.6f);
            Material netMat = ShaderKit.Cutout(TexKit.Net(256, 12f, 1.6f), new Color(1f, 1f, 1f, 0.85f));

            // ---- grass with mowing stripes ------------------------------------
            float gx = Pitch.Length + Pitch.GrassMarginX * 2f;
            float gz = Pitch.Width + Pitch.GrassMarginZ * 2f;
            MeshBuilder grass = new MeshBuilder();
            int stripes = 20;
            float stripeW = gx / stripes;
            Color light = new Color(0.44f, 0.72f, 0.34f);
            Color dark = new Color(0.36f, 0.63f, 0.28f);
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -gx * 0.5f + i * stripeW;
                float x1 = x0 + stripeW;
                Color c = (i % 2 == 0) ? light : dark;
                grass.AddGroundRectColored(new Vector3((x0 + x1) * 0.5f, 0f, 0f), stripeW, gz, c, c, c, c, 1f);
            }
            Mesh grassMesh = grass.Build("PitchGrass");
            GameObject grassGo = MeshKit.Object("Grass", grassMesh, grassMat, root.transform, false);
            BoxCollider col = grassGo.AddComponent<BoxCollider>();
            col.size = new Vector3(gx, 0.04f, gz);
            col.center = new Vector3(0f, -0.02f, 0f);
            col.material = Rb.MakeMaterial(0.55f, 0.6f, 0.45f);

            // ---- lines ---------------------------------------------------------
            MeshBuilder lines = new MeshBuilder();
            float w = Pitch.LineWidth;
            float hl = Pitch.HalfLength, hw = Pitch.HalfWidth;
            lines.AddGroundLine(new Vector3(-hl, 0f, -hw), new Vector3(-hl, 0f, hw), w, Color.white);
            lines.AddGroundLine(new Vector3(hl, 0f, -hw), new Vector3(hl, 0f, hw), w, Color.white);
            lines.AddGroundLine(new Vector3(-hl, 0f, -hw), new Vector3(hl, 0f, -hw), w, Color.white);
            lines.AddGroundLine(new Vector3(-hl, 0f, hw), new Vector3(hl, 0f, hw), w, Color.white);
            lines.AddGroundLine(new Vector3(0f, 0f, -hw), new Vector3(0f, 0f, hw), w, Color.white);
            lines.AddGroundArc(Vector3.zero, Pitch.CentreCircleRadius, w, 0f, 360f, 72, Color.white);
            lines.AddGroundRectColored(Vector3.zero + new Vector3(0f, 0f, 0f), 0.45f, 0.45f, Color.white, Color.white, Color.white, Color.white);

            for (int s = -1; s <= 1; s += 2)
            {
                float goalX = s * hl;
                float dir = -s;    // inward
                // penalty area
                float paX0 = goalX, paX1 = goalX + dir * Pitch.PenaltyAreaDepth;
                float paZ = Pitch.PenaltyAreaWidth * 0.5f;
                lines.AddGroundLine(new Vector3(paX1, 0f, -paZ), new Vector3(paX1, 0f, paZ), w, Color.white);
                lines.AddGroundLine(new Vector3(paX0, 0f, -paZ), new Vector3(paX1, 0f, -paZ), w, Color.white);
                lines.AddGroundLine(new Vector3(paX0, 0f, paZ), new Vector3(paX1, 0f, paZ), w, Color.white);
                // goal area
                float gaX1 = goalX + dir * Pitch.GoalAreaDepth;
                float gaZ = Pitch.GoalAreaWidth * 0.5f;
                lines.AddGroundLine(new Vector3(gaX1, 0f, -gaZ), new Vector3(gaX1, 0f, gaZ), w, Color.white);
                lines.AddGroundLine(new Vector3(gaX0Safe(goalX), 0f, -gaZ), new Vector3(gaX1, 0f, -gaZ), w, Color.white);
                lines.AddGroundLine(new Vector3(gaX0Safe(goalX), 0f, gaZ), new Vector3(gaX1, 0f, gaZ), w, Color.white);
                // penalty spot
                Vector3 spot = new Vector3(goalX + dir * Pitch.PenaltySpot, 0f, 0f);
                lines.AddGroundRectColored(spot, 0.42f, 0.42f, Color.white, Color.white, Color.white, Color.white);
                // the D arc
                float arcStart = dir > 0f ? -53f : 127f;
                float arcEnd = dir > 0f ? 53f : 233f;
                lines.AddGroundArc(spot, Pitch.CentreCircleRadius, w, arcStart, arcEnd, 40, Color.white);
            }
            // corner arcs
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = new Vector3(sx * hl, 0f, sz * hw);
                    float baseAng = sx > 0 ? (sz > 0 ? 180f : 90f) : (sz > 0 ? 270f : 0f);
                    lines.AddGroundArc(corner, Pitch.CornerArcRadius, w, baseAng - 90f, baseAng + 0f, 16, Color.white);
                }

            Mesh linesMesh = lines.Build("PitchLines");
            MeshKit.Object("Lines", linesMesh, lineMat, root.transform, false);

            // ---- goals -----------------------------------------------------------
            for (int s = -1; s <= 1; s += 2) BuildGoal(root.transform, s, postMat, netMat);

            // ---- corner flags ------------------------------------------------------
            Material flagMat = ShaderKit.Lit(new Color(0.95f, 0.85f, 0.2f), 0.1f);
            MeshBuilder flags = new MeshBuilder();
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 basePos = new Vector3(sx * hl, 0f, sz * hw);
                    flags.AddCylinder(basePos, 0.03f, 1.5f, 6, new Color(0.9f, 0.9f, 0.9f));
                    flags.AddQuad(basePos + new Vector3(0f, 1.5f, 0f),
                                  basePos + new Vector3(0f, 1.22f, 0f),
                                  basePos + new Vector3(-sx * 0.45f, 1.32f, 0f),
                                  basePos + new Vector3(-sx * 0.45f, 1.5f, 0f),
                                  new Color(0.95f, 0.8f, 0.15f));
                }
            MeshKit.Object("CornerFlags", flags.Build("Flags"), flagMat, root.transform, false);
            if (flagMat == null) { }

            return root;
        }

        private static float gaX0Safe(float goalX) { return goalX; }

        private static void BuildGoal(Transform parent, int side, Material postMat, Material netMat)
        {
            float x = side * Pitch.HalfLength;
            float inward = -side;
            float halfW = Pitch.GoalWidth * 0.5f;
            float h = Pitch.GoalHeight;

            GameObject goal = new GameObject("Goal_" + (side < 0 ? "MinusX" : "PlusX"));
            goal.transform.SetParent(parent, false);

            MeshBuilder frame = new MeshBuilder();
            // posts
            frame.AddCylinder(new Vector3(x, 0f, -halfW), Pitch.GoalPostRadius, h, 10, Color.white);
            frame.AddCylinder(new Vector3(x, 0f, halfW), Pitch.GoalPostRadius, h, 10, Color.white);
            // crossbar
            Vector3 a = new Vector3(x, h, -halfW), b = new Vector3(x, h, halfW);
            frame.AddCapsule(a, b, Pitch.GoalPostRadius, 10, 4, Color.white);
            // back frame
            Vector3 backA = new Vector3(x + inward * Pitch.GoalDepth, 0f, -halfW);
            Vector3 backB = new Vector3(x + inward * Pitch.GoalDepth, 0f, halfW);
            frame.AddCapsule(backA, new Vector3(backA.x, h * 0.55f, backA.z), 0.04f, 6, 3, Color.white);
            frame.AddCapsule(backB, new Vector3(backB.x, h * 0.55f, backB.z), 0.04f, 6, 3, Color.white);
            frame.AddCapsule(new Vector3(backA.x, h * 0.55f, backA.z), new Vector3(backB.x, h * 0.55f, backB.z), 0.04f, 6, 3, Color.white);
            Mesh frameMesh = frame.Build("GoalFrame");
            GameObject frameGo = MeshKit.Object("Frame", frameMesh, postMat, goal.transform, true);
            BoxCollider postL = frameGo.AddComponent<BoxCollider>();
            postL.center = new Vector3(0f, 0f, 0f);
            postL.enabled = false;   // physics is added below with dedicated colliders
            if (postL != null) { }

            // physical colliders: two posts + crossbar
            AddPostCollider(goal.transform, new Vector3(x, h * 0.5f, -halfW), new Vector3(0.12f, h, 0.12f));
            AddPostCollider(goal.transform, new Vector3(x, h * 0.5f, halfW), new Vector3(0.12f, h, 0.12f));
            AddPostCollider(goal.transform, new Vector3(x, h, 0f), new Vector3(0.12f, 0.12f, Pitch.GoalWidth));

            // ---- net -------------------------------------------------------------
            float depth = Pitch.GoalDepth;
            MeshBuilder net = new MeshBuilder();
            float nh = h * 0.98f;
            // back
            net.AddQuad(new Vector3(x + inward * depth, 0f, -halfW),
                        new Vector3(x + inward * depth, 0f, halfW),
                        new Vector3(x + inward * depth, nh, halfW),
                        new Vector3(x + inward * depth, nh, -halfW),
                        new Vector2(0f, 0f), new Vector2(1.8f, 0f), new Vector2(1.8f, 0.9f), new Vector2(0f, 0.9f),
                        Color.white);
            // sides
            net.AddQuad(new Vector3(x + inward * depth, 0f, -halfW), new Vector3(x, 0f, -halfW),
                        new Vector3(x, nh, -halfW), new Vector3(x + inward * depth, nh, -halfW),
                        new Vector2(0f, 0f), new Vector2(0.35f, 0f), new Vector2(0.35f, 0.9f), new Vector2(0f, 0.9f), Color.white);
            net.AddQuad(new Vector3(x + inward * depth, 0f, halfW), new Vector3(x, 0f, halfW),
                        new Vector3(x, nh, halfW), new Vector3(x + inward * depth, nh, halfW),
                        new Vector2(0f, 0f), new Vector2(0.35f, 0f), new Vector2(0.35f, 0.9f), new Vector2(0f, 0.9f), Color.white);
            // top
            net.AddQuad(new Vector3(x, h, -halfW), new Vector3(x + inward * depth, h * 0.98f, -halfW),
                        new Vector3(x + inward * depth, h * 0.98f, halfW), new Vector3(x, h, halfW),
                        new Vector2(0f, 0f), new Vector2(0.35f, 0f), new Vector2(0.35f, 1.8f), new Vector2(0f, 1.8f), Color.white);
            Mesh netMesh = net.Build("GoalNet");
            GameObject netGo = MeshKit.Object("Net", netMesh, netMat, goal.transform, false);
            netGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // net colliders keep the ball inside
            AddPostCollider(goal.transform, new Vector3(x + inward * (depth + 0.05f), 0.9f, 0f), new Vector3(0.1f, 1.8f, Pitch.GoalWidth), 0.05f);
            AddPostCollider(goal.transform, new Vector3(x + inward * depth * 0.5f, 0.9f, -halfW - 0.05f), new Vector3(depth, 1.8f, 0.1f), 0.05f);
            AddPostCollider(goal.transform, new Vector3(x + inward * depth * 0.5f, 0.9f, halfW + 0.05f), new Vector3(depth, 1.8f, 0.1f), 0.05f);
        }

        private static void AddPostCollider(Transform parent, Vector3 center, Vector3 size, float bounce = 0.55f)
        {
            GameObject go = new GameObject("Col");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.size = size;
            c.material = Rb.MakeMaterial(0.4f, 0.45f, bounce);
        }
    }
}
