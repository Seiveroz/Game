// -----------------------------------------------------------------------------
//  CrowdSystem.cs — the crowd.  Instead of thousands of GameObjects (which would
//  kill the frame rate) the whole crowd is ONE mesh of coloured quads, so even
//  40 000 spectators cost a single draw call.  Press 1 / 2 in play mode to make
//  them "jump" when something exciting happens (the mesh is swapped).
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Stadium
{
    public class CrowdSystem : MonoBehaviour
    {
        public int targetCount = 24000;
        public Color homeColor = Color.red;
        public Color awayColor = Color.white;
        public GameObject normalMesh;
        public GameObject excitedMesh;

        public void Build(Transform parent, Color home, Color away, int count)
        {
            homeColor = home;
            awayColor = away;
            targetCount = count;

            Mesh calm = BuildMesh(false);
            Mesh excited = BuildMesh(true);

            Material mat = ShaderKit.VertexColored(0.05f);
            normalMesh = MeshKit.Object("CrowdCalm", calm, mat, parent, false);
            excitedMesh = MeshKit.Object("CrowdExcited", excited, mat, parent, false);
            excitedMesh.SetActive(false);
            transform.SetParent(parent, false);
        }

        private Mesh BuildMesh(bool excited)
        {
            MeshBuilder mb = new MeshBuilder();
            int placed = 0;
            System.Random rnd = new System.Random(excited ? 1234 : 4321);

            float standOffset = 12f;
            float rowDepth = 0.85f;
            int rows = 34;
            float rowRise = 0.42f;
            float baseHeight = 1.2f;
            float seatSpacing = 0.62f;

            // how many seats per row
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                int sign = (side % 2 == 0) ? 1 : -1;
                float rowLength = (alongX ? Pitch.Length : Pitch.Width) + standOffset * 1.6f;

                for (int r = 0; r < rows; r++)
                {
                    float y = baseHeight + r * rowRise;
                    float d = standOffset + r * rowDepth;
                    float length = rowLength - r * 0.35f;
                    int seatsInRow = Mathf.FloorToInt(length / seatSpacing);
                    if (placed >= targetCount) break;

                    for (int s = 0; s < seatsInRow; s++)
                    {
                        if (placed >= targetCount) break;
                        // leave gaps (aisles) every 25 seats
                        if (s % 25 == 12) continue;

                        float t = (s / (float)seatsInRow) - 0.5f;
                        Vector3 pos = alongX
                            ? new Vector3(t * length, y, sign * d)
                            : new Vector3(sign * d, y, t * length);

                        bool homeHalf = alongX ? true : (side == 2);
                        Color c = homeHalf
                            ? Color.Lerp(homeColor, new Color(0.75f, 0.75f, 0.8f), (float)rnd.NextDouble() * 0.55f)
                            : Color.Lerp(awayColor, new Color(0.6f, 0.6f, 0.65f), (float)rnd.NextDouble() * 0.55f);
                        if (rnd.NextDouble() < 0.06) c = new Color(0.9f, 0.85f, 0.2f);      // a few scarves

                        float personH = 0.42f + (float)rnd.NextDouble() * 0.2f;
                        float personW = 0.34f + (float)rnd.NextDouble() * 0.12f;
                        float bob = excited ? (float)rnd.NextDouble() * 0.28f : 0f;

                        // a quad, always facing the pitch
                        Vector3 up = Vector3.up;
                        Vector3 right = alongX ? new Vector3(-sign, 0f, 0f) : new Vector3(0f, 0f, sign);
                        Vector3 baseP = pos;
                        Vector3 p0 = baseP - right * personW * 0.5f;
                        Vector3 p1 = baseP + right * personW * 0.5f;
                        Vector3 p2 = p1 + up * (personH + bob);
                        Vector3 p3 = p0 + up * (personH + bob);
                        mb.AddQuad(p0, p1, p2, p3, c);

                        // head
                        Vector3 headCenter = baseP + up * (personH + bob + 0.14f);
                        Vector3 h0 = headCenter - right * 0.11f;
                        Vector3 h1 = headCenter + right * 0.11f;
                        Vector3 h2 = h1 + up * 0.22f;
                        Vector3 h3 = h0 + up * 0.22f;
                        Color skin = Color.Lerp(new Color(0.85f, 0.7f, 0.55f), new Color(0.4f, 0.28f, 0.2f), (float)rnd.NextDouble());
                        mb.AddQuad(h0, h1, h2, h3, skin);

                        placed++;
                    }
                }
            }
            return mb.Build(excited ? "Crowd_Excited" : "Crowd_Calm");
        }

        /// <summary>Switch the whole crowd to the jumping mesh (goal celebrations).</summary>
        public void SetExcited(bool excited)
        {
            if (normalMesh != null) normalMesh.SetActive(!excited);
            if (excitedMesh != null) excitedMesh.SetActive(excited);
        }

        public int Count { get { return targetCount; } }
    }
}
