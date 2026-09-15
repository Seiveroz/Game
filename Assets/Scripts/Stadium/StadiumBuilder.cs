// -----------------------------------------------------------------------------
//  StadiumBuilder.cs — a full stadium around the pitch: raked stands on all four
//  sides, seat colours, a roof, floodlights, advertising boards, the players'
//  tunnel and the surrounding ground.  All generated geometry (STEP 6 of the
//  roadmap, upgraded here to look like a real ground).
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Stadium
{
    public static class StadiumBuilder
    {
        public static GameObject Build(Transform parent, Color homeColor, Color awayColor, bool floodlights = true)
        {
            GameObject root = new GameObject("Stadium");
            root.transform.SetParent(parent, false);

            Material concrete = ShaderKit.LitTex(TexKit.Concrete(256), Color.white, 0.05f, new Vector2(6f, 6f));
            Material seatMat = ShaderKit.Lit(Color.white, 0.15f);
            Material roofMat = ShaderKit.Lit(new Color(0.18f, 0.19f, 0.22f), 0.25f);
            Material steelMat = ShaderKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.6f);
            Material groundMat = ShaderKit.Lit(new Color(0.16f, 0.17f, 0.16f), 0.03f);

            // ---- surrounding ground -------------------------------------------
            MeshBuilder ground = new MeshBuilder();
            ground.AddGroundRect(Vector3.zero, 480f, 420f, Color.white, 40f);
            MeshKit.Object("OuterGround", ground.Build("OuterGround"), groundMat, root.transform, false);

            // ---- stands ---------------------------------------------------------
            float standOffset = 12f;              // distance from the pitch edge
            float rowDepth = 0.85f;
            int rows = 34;
            float rowRise = 0.42f;
            float baseHeight = 1.2f;

            MeshBuilder stands = new MeshBuilder();
            MeshBuilder seats = new MeshBuilder();

            // two long sides (along X) and two ends (along Z)
            BuildSide(stands, seats, true, +1, standOffset, rowDepth, rows, rowRise, baseHeight, homeColor, awayColor);
            if (floodlights) { }
            BuildSide(stands, seats, true, -1, standOffset, rowDepth, rows, rowRise, baseHeight, homeColor, awayColor);
            BuildSide(stands, seats, false, +1, standOffset, rowDepth, rows, rowRise, baseHeight, homeColor, awayColor);
            BuildSide(stands, seats, false, -1, standOffset, rowDepth, rows, rowRise, baseHeight, homeColor, awayColor);

            GameObject standGo = MeshKit.Object("Stands", stands.Build("Stands"), concrete, root.transform, true);
            GameObject seatGo = MeshKit.Object("SeatColors", seats.Build("Seats"), seatMat, root.transform, false);
            ShaderKit.SetShadows(seatGo.GetComponent<Renderer>(), false, false);

            // ---- roof -------------------------------------------------------------
            MeshBuilder roof = new MeshBuilder();
            float roofY = baseHeight + rows * rowRise + 7f;
            float halfL = Pitch.HalfLength + standOffset + rows * rowDepth * 0.8f;
            float halfW = Pitch.HalfWidth + standOffset + rows * rowDepth * 0.8f;
            roof.AddBox(new Vector3(0f, roofY, halfW + 1.5f), new Vector3(halfL * 2f, 0.55f, 16f), Color.white);
            roof.AddBox(new Vector3(0f, roofY, -(halfW + 1.5f)), new Vector3(halfL * 2f, 0.55f, 16f), Color.white);
            roof.AddBox(new Vector3(halfL + 1.5f, roofY, 0f), new Vector3(16f, 0.55f, halfW * 2f), Color.white);
            roof.AddBox(new Vector3(-(halfL + 1.5f), roofY, 0f), new Vector3(16f, 0.55f, halfW * 2f), Color.white);
            MeshKit.Object("Roof", roof.Build("Roof"), roofMat, root.transform, true);

            // ---- floodlights --------------------------------------------------------
            if (floodlights)
            {
                MeshBuilder towers = new MeshBuilder();
                float tx = halfL + 6f, tz = halfW + 6f;
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i % 2 == 0) ? 1f : -1f;
                    float sz = (i / 2 == 0) ? 1f : -1f;
                    Vector3 basePos = new Vector3(sx * tx, 0f, sz * tz);
                    towers.AddCylinder(basePos, 0.6f, 34f, 8, Color.white);
                    towers.AddBox(basePos + new Vector3(0f, 34f, 0f), new Vector3(8f, 3.2f, 2.2f), Color.white, Quaternion.Euler(0f, sz > 0f ? 180f : 0f, 0f));
                    GameObject lamp = new GameObject("Floodlight");
                    lamp.transform.SetParent(root.transform, false);
                    lamp.transform.position = basePos + new Vector3(0f, 33f, 0f);
                    Light l = lamp.AddComponent<Light>();
                    l.type = LightType.Spot;
                    l.range = 150f;
                    l.intensity = 4.6f;
                    l.spotAngle = 92f;
                    l.color = new Color(1f, 0.97f, 0.9f);
                    l.shadows = LightShadows.None;
                    lamp.transform.LookAt(Vector3.zero);
                }
                MeshKit.Object("FloodlightTowers", towers.Build("Towers"), steelMat, root.transform, true);
            }

            // ---- advertising boards ---------------------------------------------------
            MeshBuilder boards = new MeshBuilder();
            Texture2D adA = TexKit.AdBoard("Football Life", new Color(0.06f, 0.12f, 0.35f), Color.white);
            Texture2D adB = TexKit.AdBoard("Arena", new Color(0.75f, 0.1f, 0.12f), Color.white);
            Material boardMatA = ShaderKit.LitTex(adA, Color.white, 0.2f);
            Material boardMatB = ShaderKit.LitTex(adB, Color.white, 0.2f);
            float bx = Pitch.HalfLength + 7f, bz = Pitch.HalfWidth + 5.5f;
            for (int i = 0; i < 16; i++)
            {
                float x = -bx + 4f + i * (bx * 2f - 8f) / 15f;
                boards.AddBox(new Vector3(x, 0.5f, bz), new Vector3(7.5f, 1f, 0.2f), Color.white);
                boards.AddBox(new Vector3(x, 0.5f, -bz), new Vector3(7.5f, 1f, 0.2f), Color.white);
            }
            for (int i = 0; i < 10; i++)
            {
                float z = -bz + 4f + i * (bz * 2f - 8f) / 9f;
                boards.AddBox(new Vector3(bx, 0.5f, z), new Vector3(0.2f, 1f, 7.5f), Color.white);
                boards.AddBox(new Vector3(-bx, 0.5f, z), new Vector3(0.2f, 1f, 7.5f), Color.white);
            }
            Mesh boardsMesh = boards.Build("AdBoards");
            GameObject boardsA = MeshKit.Object("AdBoardsA", boardsMesh, boardMatA, root.transform, false);
            GameObject boardsB = MeshKit.Object("AdBoardsB", boardsMesh, boardMatB, root.transform, false);
            boardsB.transform.localPosition = new Vector3(0.002f, 0f, 0f);
            boardsB.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // invisible walls so the ball never leaves the stadium
            AddWall(root.transform, new Vector3(0f, 4f, bz + 0.6f), new Vector3(bx * 2f, 8f, 0.6f));
            AddWall(root.transform, new Vector3(0f, 4f, -(bz + 0.6f)), new Vector3(bx * 2f, 8f, 0.6f));
            AddWall(root.transform, new Vector3(bx + 0.6f, 4f, 0f), new Vector3(0.6f, 8f, bz * 2f));
            AddWall(root.transform, new Vector3(-(bx + 0.6f), 4f, 0f), new Vector3(0.6f, 8f, bz * 2f));

            // ---- tunnel ----------------------------------------------------------------
            MeshBuilder tunnel = new MeshBuilder();
            float tunZ = Pitch.HalfWidth + 8f;
            tunnel.AddBox(new Vector3(-18f, 1.6f, tunZ + 3f), new Vector3(9f, 3.2f, 6f), Color.white);
            MeshKit.Object("Tunnel", tunnel.Build("Tunnel"), concrete, root.transform, true);

            return root;
        }

        private static void BuildSide(MeshBuilder stands, MeshBuilder seats, bool alongX, int sign,
                                      float offset, float rowDepth, int rows, float rowRise, float baseHeight,
                                      Color homeColor, Color awayColor)
        {
            float rowLength = (alongX ? Pitch.Length : Pitch.Width) + offset * 1.6f;
            for (int r = 0; r < rows; r++)
            {
                float y = baseHeight + r * rowRise;
                float d = offset + r * rowDepth;
                float length = rowLength - r * 0.35f;
                Vector3 pos = alongX
                    ? new Vector3(0f, y, sign * d)
                    : new Vector3(sign * d, y, 0f);
                Vector3 size = alongX
                    ? new Vector3(length, rowRise + 0.16f, rowDepth + 0.05f)
                    : new Vector3(rowDepth + 0.05f, rowRise + 0.16f, length);
                stands.AddBox(pos, size, Color.white);

                // seat colours: the home half in the club colours, the rest neutral
                Color seat = Color.Lerp(new Color(0.55f, 0.56f, 0.6f), homeColor, 0.35f);
                if (r % 7 == 3) seat = Color.Lerp(seat, awayColor, 0.35f);
                if (r % 11 == 5) seat = new Color(0.85f, 0.86f, 0.9f);
                Vector3 seatPos = alongX
                    ? new Vector3(0f, y + rowRise * 0.5f, sign * (d - rowDepth * 0.45f))
                    : new Vector3(sign * (d - rowDepth * 0.45f), y + rowRise * 0.5f, 0f);
                Vector3 seatSize = alongX
                    ? new Vector3(length, 0.1f, rowDepth * 0.9f)
                    : new Vector3(rowDepth * 0.9f, 0.1f, length);
                seats.AddBox(seatPos, seatSize, seat);
            }
        }

        private static void AddWall(Transform parent, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject("BoundaryWall");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.size = size;
            c.material = Rb.MakeMaterial(0.2f, 0.25f, 0.35f);
        }
    }
}
