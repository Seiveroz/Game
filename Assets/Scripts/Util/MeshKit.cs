// -----------------------------------------------------------------------------
//  MeshKit.cs — a tiny procedural geometry toolkit.  The whole stadium, the
//  players, the goals and the crowd are generated from these primitives, so the
//  project needs no imported 3D models to look like a football game.
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootballLife.Util
{
    /// <summary>Accumulates triangles and builds a Mesh in one go.</summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(1024);
        public readonly List<Vector3> Normals = new List<Vector3>(1024);
        public readonly List<Vector2> Uvs = new List<Vector2>(1024);
        public readonly List<Color> Colors = new List<Color>(1024);
        public readonly List<int> Triangles = new List<int>(2048);

        public int VertexCount { get { return Vertices.Count; } }

        public int AddVertex(Vector3 p, Vector3 n, Vector2 uv, Color c)
        {
            Vertices.Add(p);
            Normals.Add(n);
            Uvs.Add(uv);
            Colors.Add(c);
            return Vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
        }

        /// <summary>Quad from four points in counter clockwise order.</summary>
        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color color, float uvScale = 1f)
        {
            AddQuad(p0, p1, p2, p3,
                    new Vector2(0f, 0f), new Vector2(uvScale, 0f),
                    new Vector2(uvScale, uvScale), new Vector2(0f, uvScale), color);
        }

        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Color color)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
            int a = AddVertex(p0, n, uv0, color);
            int b = AddVertex(p1, n, uv1, color);
            int c = AddVertex(p2, n, uv2, color);
            int d = AddVertex(p3, n, uv3, color);
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        /// <summary>Quad with independent corner colours (used for striped grass).</summary>
        public void AddQuadColored(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                                   Color c0, Color c1, Color c2, Color c3, float uvScale = 1f)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
            int a = AddVertex(p0, n, new Vector2(0f, 0f), c0);
            int b = AddVertex(p1, n, new Vector2(uvScale, 0f), c1);
            int c = AddVertex(p2, n, new Vector2(uvScale, uvScale), c2);
            int d = AddVertex(p3, n, new Vector2(0f, uvScale), c3);
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        /// <summary>Axis aligned box (optionally rotated around its centre).</summary>
        public void AddBox(Vector3 center, Vector3 size, Color color, Quaternion rot = default(Quaternion), float uvScale = 1f)
        {
            if (rot == default(Quaternion)) rot = Quaternion.identity;
            Vector3 h = size * 0.5f;
            Vector3[] c = new Vector3[8];
            int i = 0;
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    for (int x = -1; x <= 1; x += 2)
                        c[i++] = center + rot * new Vector3(h.x * x, h.y * y, h.z * z);

            // index bits: 1=x, 2=z, 4=y
            Vector3 p000 = c[0], p100 = c[1], p001 = c[2], p101 = c[3];
            Vector3 p010 = c[4], p110 = c[5], p011 = c[6], p111 = c[7];

            AddQuad(p001, p101, p111, p011, color, uvScale); // +z
            AddQuad(p100, p000, p010, p110, color, uvScale); // -z
            AddQuad(p101, p100, p110, p111, color, uvScale); // +x
            AddQuad(p000, p001, p011, p010, color, uvScale); // -x
            AddQuad(p010, p011, p111, p110, color, uvScale); // +y
            AddQuad(p000, p100, p101, p001, color, uvScale); // -y
        }

        /// <summary>Cylinder along +Y starting at 'bottom'.</summary>
        public void AddCylinder(Vector3 bottom, float radius, float height, int segments, Color color, bool caps = true)
        {
            segments = Mathf.Max(3, segments);
            Vector3 top = bottom + Vector3.up * height;
            for (int s = 0; s < segments; s++)
            {
                float a0 = (s / (float)segments) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = bottom + d0 * radius, b1 = bottom + d1 * radius;
                Vector3 t0 = top + d0 * radius, t1 = top + d1 * radius;
                AddQuad(b0, b1, t1, t0, color,
                        new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
                if (caps)
                {
                    // top cap
                    AddTriangle(AddVertex(top, Vector3.up, new Vector2(0.5f, 0.5f), color),
                                AddVertex(t0, Vector3.up, new Vector2(0.5f + d0.x * 0.5f, 0.5f + d0.z * 0.5f), color),
                                AddVertex(t1, Vector3.up, new Vector2(0.5f + d1.x * 0.5f, 0.5f + d1.z * 0.5f), color));
                    // bottom cap
                    AddTriangle(AddVertex(bottom, Vector3.down, new Vector2(0.5f, 0.5f), color),
                                AddVertex(b1, Vector3.down, new Vector2(0.5f + d1.x * 0.5f, 0.5f + d1.z * 0.5f), color),
                                AddVertex(b0, Vector3.down, new Vector2(0.5f + d0.x * 0.5f, 0.5f + d0.z * 0.5f), color));
                }
            }
        }

        /// <summary>Capsule between two points (used for arms, legs, bodies, the pitch fence).</summary>
        public void AddCapsule(Vector3 a, Vector3 b, float radius, int segments, int rings, Color color)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-4f) { AddSphere(a, radius, segments, rings, color); return; }
            Vector3 dir = axis / len;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

            int ringsHalf = Mathf.Max(2, rings / 2);
            // body
            for (int s = 0; s < segments; s++)
            {
                float a0 = (s / (float)segments) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;
                Vector3 d0 = rot * new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 d1 = rot * new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                AddQuad(a + d0, a + d1, b + d1, b + d0, color);
            }
            // caps (hemispheres)
            for (int r = 0; r < ringsHalf; r++)
            {
                float t0 = (r / (float)ringsHalf) * Mathf.PI * 0.5f;
                float t1 = ((r + 1) / (float)ringsHalf) * Mathf.PI * 0.5f;
                float y0 = Mathf.Cos(t0) * radius, rad0 = Mathf.Sin(t0) * radius;
                float y1 = Mathf.Cos(t1) * radius, rad1 = Mathf.Sin(t1) * radius;
                for (int s = 0; s < segments; s++)
                {
                    float a0 = (s / (float)segments) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    // top cap (+dir)
                    AddQuad(b + rot * (d0 * rad0 + Vector3.up * y0),
                            b + rot * (d1 * rad0 + Vector3.up * y0),
                            b + rot * (d1 * rad1 + Vector3.up * y1),
                            b + rot * (d0 * rad1 + Vector3.up * y1), color);
                    // bottom cap (-dir)
                    AddQuad(a + rot * (d1 * rad0 - Vector3.up * y0),
                            a + rot * (d0 * rad0 - Vector3.up * y0),
                            a + rot * (d0 * rad1 - Vector3.up * y1),
                            a + rot * (d1 * rad1 - Vector3.up * y1), color);
                }
            }
        }

        /// <summary>UV sphere (the ball, heads, shoulder pads...).</summary>
        public void AddSphere(Vector3 center, float radius, int segments, int rings, Color color, float uvOffsetU = 0f)
        {
            segments = Mathf.Max(4, segments);
            rings = Mathf.Max(2, rings);
            for (int r = 0; r < rings; r++)
            {
                float v0 = r / (float)rings, v1 = (r + 1) / (float)rings;
                float p0 = v0 * Mathf.PI, p1 = v1 * Mathf.PI;
                for (int s = 0; s < segments; s++)
                {
                    float u0 = s / (float)segments, u1 = (s + 1) / (float)segments;
                    float a0 = u0 * Mathf.PI * 2f, a1 = u1 * Mathf.PI * 2f;
                    Vector3 n00 = new Vector3(Mathf.Sin(p0) * Mathf.Cos(a0), Mathf.Cos(p0), Mathf.Sin(p0) * Mathf.Sin(a0));
                    Vector3 n10 = new Vector3(Mathf.Sin(p0) * Mathf.Cos(a1), Mathf.Cos(p0), Mathf.Sin(p0) * Mathf.Sin(a1));
                    Vector3 n11 = new Vector3(Mathf.Sin(p1) * Mathf.Cos(a1), Mathf.Cos(p1), Mathf.Sin(p1) * Mathf.Sin(a1));
                    Vector3 n01 = new Vector3(Mathf.Sin(p1) * Mathf.Cos(a0), Mathf.Cos(p1), Mathf.Sin(p1) * Mathf.Sin(a0));
                    AddQuad(center + n00 * radius, center + n10 * radius, center + n11 * radius, center + n01 * radius,
                            new Vector2(u0 + uvOffsetU, 1f - v0), new Vector2(u1 + uvOffsetU, 1f - v0),
                            new Vector2(u1 + uvOffsetU, 1f - v1), new Vector2(u0 + uvOffsetU, 1f - v1), color);
                }
            }
        }

        /// <summary>Horizontal quad facing up — pitch surface, shadows, water, sand...</summary>
        public void AddGroundRect(Vector3 center, float sizeX, float sizeZ, Color color, float uvScale = 1f)
        {
            Vector3 h = new Vector3(sizeX * 0.5f, 0f, sizeZ * 0.5f);
            AddQuad(center + new Vector3(-h.x, 0f, -h.z),
                    center + new Vector3(-h.x, 0f, h.z),
                    center + new Vector3(h.x, 0f, h.z),
                    center + new Vector3(h.x, 0f, -h.z), color, uvScale);
        }

        /// <summary>A ground rectangle whose corners can have different colours (mowing stripes, penalty areas).</summary>
        public void AddGroundRectColored(Vector3 center, float sizeX, float sizeZ,
                                         Color c0, Color c1, Color c2, Color c3, float uvScale = 1f)
        {
            Vector3 h = new Vector3(sizeX * 0.5f, 0f, sizeZ * 0.5f);
            AddQuadColored(center + new Vector3(-h.x, 0f, -h.z),
                           center + new Vector3(-h.x, 0f, h.z),
                           center + new Vector3(h.x, 0f, h.z),
                           center + new Vector3(h.x, 0f, -h.z),
                           c0, c1, c2, c3, uvScale);
        }

        /// <summary>A flat line on the grass. 'a' and 'b' are the two ends, in metres.</summary>
        public void AddGroundLine(Vector3 a, Vector3 b, float width, Color color, float y = 0.012f)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            if (len < 1e-4f) return;
            dir /= len;
            Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * (width * 0.5f);
            Vector3 up = new Vector3(0f, y, 0f);
            a += up; b += up;
            AddQuad(a - side, a + side, b + side, b - side, color);
        }

        /// <summary>Circle outline on the grass (centre circle, corner arcs).</summary>
        public void AddGroundArc(Vector3 center, float radius, float width, float startDeg, float endDeg, int segments, Color color, float y = 0.012f)
        {
            segments = Mathf.Max(2, segments);
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float ang = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
                Vector3 p = center + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                if (i > 0) AddGroundLine(prev, p, width, color, y);
                prev = p;
            }
        }

        public Mesh Build(string name, bool recalculateNormals = false, bool recalculateBounds = true)
        {
            Mesh m = new Mesh();
            m.name = name;
            if (Vertices.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(Vertices);
            if (recalculateNormals) m.RecalculateNormals();
            else m.SetNormals(Normals);
            m.SetUVs(0, Uvs);
            if (Colors.Count == Vertices.Count) m.SetColors(Colors);
            m.SetTriangles(Triangles, 0);
            if (recalculateBounds) m.RecalculateBounds();
            return m;
        }

        public void Clear()
        {
            Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Colors.Clear(); Triangles.Clear();
        }
    }

    public static class MeshKit
    {
        /// <summary>Convenience: quickly build a standalone mesh from a builder action.</summary>
        public static Mesh Build(string name, System.Action<MeshBuilder> fill, bool smooth = false)
        {
            MeshBuilder b = new MeshBuilder();
            fill(b);
            return b.Build(name, smooth);
        }

        public static GameObject Object(string name, Mesh mesh, Material mat, Transform parent, bool shadows = true)
        {
            GameObject go = ShaderKit.Mesh(name, mesh, mat, parent);
            Renderer r = go.GetComponent<Renderer>();
            ShaderKit.SetShadows(r, shadows, true);
            return go;
        }
    }
}
