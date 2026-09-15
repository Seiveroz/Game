// -----------------------------------------------------------------------------
//  TexKit.cs — every texture in the game is generated procedurally at startup:
//  grass, mowing stripes, ball, goal nets, kits, advertising boards and the sky
//  cubemap.  No binary art files are needed, so the project always opens clean.
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Util
{
    /// <summary>A simple CPU pixel canvas used to paint procedural textures.</summary>
    public class PixelCanvas
    {
        public readonly int W, H;
        public readonly Color[] Px;

        public PixelCanvas(int w, int h)
        {
            W = w; H = h;
            Px = new Color[w * h];
        }

        public void Fill(Color c)
        {
            for (int i = 0; i < Px.Length; i++) Px[i] = c;
        }

        public void Set(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            Px[y * W + x] = c;
        }

        public Color Get(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return Color.clear;
            return Px[y * W + x];
        }

        public void Blend(int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = y * W + x;
            Px[i] = Color.Lerp(Px[i], c, Mathf.Clamp01(a));
        }

        public void Rect(int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) Set(x, y, c);
        }

        public void RectBlend(int x0, int y0, int w, int h, Color c, float a)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) Blend(x, y, c, a);
        }

        public void Circle(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.FloorToInt(cx - r), x1 = Mathf.CeilToInt(cx + r);
            int y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r2) Set(x, y, c);
                }
        }

        public void Ring(float cx, float cy, float r, float thickness, Color c)
        {
            float ri = r - thickness * 0.5f, ro = r + thickness * 0.5f;
            int x0 = Mathf.FloorToInt(cx - ro), x1 = Mathf.CeilToInt(cx + ro);
            int y0 = Mathf.FloorToInt(cy - ro), y1 = Mathf.CeilToInt(cy + ro);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d >= ri && d <= ro) Set(x, y, c);
                }
        }

        /// <summary>Solid regular polygon (pentagons / hexagons for the ball).</summary>
        public void Polygon(float cx, float cy, float radius, int sides, float rotationDeg, Color c)
        {
            if (sides < 3) sides = 3;
            float[] xs = new float[sides], ys = new float[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (rotationDeg + i * 360f / sides) * Mathf.Deg2Rad;
                xs[i] = cx + Mathf.Cos(a) * radius;
                ys[i] = cy + Mathf.Sin(a) * radius;
            }
            float minX = Mathf.Min(xs), maxX = Mathf.Max(xs), minY = Mathf.Min(ys), maxY = Mathf.Max(ys);
            for (int y = Mathf.FloorToInt(minY); y <= Mathf.CeilToInt(maxY); y++)
                for (int x = Mathf.FloorToInt(minX); x <= Mathf.CeilToInt(maxX); x++)
                {
                    if (PointInPoly(x + 0.5f, y + 0.5f, xs, ys)) Set(x, y, c);
                }
        }

        private static bool PointInPoly(float px, float py, float[] xs, float[] ys)
        {
            bool inside = false;
            int n = xs.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if (((ys[i] > py) != (ys[j] > py)) &&
                    (px < (xs[j] - xs[i]) * (py - ys[i]) / (ys[j] - ys[i]) + xs[i]))
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Draw a digit 0-9 using a compact seven segment style font.</summary>
        public void Digit(int d, float x, float y, float w, float h, float thickness, Color c)
        {
            // segments: a top, b top-right, c bottom-right, d bottom, e bottom-left, f top-left, g middle
            bool[] s = DigitSegments(d);
            float t = thickness;
            if (s[0]) RectBlend(Mathf.RoundToInt(x), Mathf.RoundToInt(y + h - t), Mathf.RoundToInt(w), Mathf.RoundToInt(t), c, 1f);
            if (s[3]) RectBlend(Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(t), c, 1f);
            if (s[6]) RectBlend(Mathf.RoundToInt(x), Mathf.RoundToInt(y + h * 0.5f - t * 0.5f), Mathf.RoundToInt(w), Mathf.RoundToInt(t), c, 1f);
            if (s[5]) RectBlend(Mathf.RoundToInt(x), Mathf.RoundToInt(y + h * 0.5f), Mathf.RoundToInt(t), Mathf.RoundToInt(h * 0.5f), c, 1f);
            if (s[1]) RectBlend(Mathf.RoundToInt(x + w - t), Mathf.RoundToInt(y + h * 0.5f), Mathf.RoundToInt(t), Mathf.RoundToInt(h * 0.5f), c, 1f);
            if (s[4]) RectBlend(Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(t), Mathf.RoundToInt(h * 0.5f), c, 1f);
            if (s[2]) RectBlend(Mathf.RoundToInt(x + w - t), Mathf.RoundToInt(y), Mathf.RoundToInt(t), Mathf.RoundToInt(h * 0.5f), c, 1f);
        }

        private static bool[] DigitSegments(int d)
        {
            switch (d)
            {
                case 0: return new[] { true, true, true, true, true, true, false };
                case 1: return new[] { false, true, true, false, false, false, false };
                case 2: return new[] { true, true, false, true, true, false, true };
                case 3: return new[] { true, true, true, true, false, false, true };
                case 4: return new[] { false, true, true, false, false, true, true };
                case 5: return new[] { true, false, true, true, false, true, true };
                case 6: return new[] { true, false, true, true, true, true, true };
                case 7: return new[] { true, true, true, false, false, false, false };
                case 8: return new[] { true, true, true, true, true, true, true };
                default: return new[] { true, true, true, true, false, true, true };
            }
        }

        public void Number(int value, float x, float y, float w, float h, float thickness, Color c, float spacing = 0.35f)
        {
            string s = Mathf.Abs(value).ToString();
            float cw = w * (1f + spacing);
            for (int i = 0; i < s.Length; i++)
            {
                int d = s[i] - '0';
                Digit(d, x + i * cw, y, w, h, thickness, c);
            }
        }

        /// <summary>Smooth value noise sampled in tileable space (used everywhere).</summary>
        public static float Noise(float x, float y, float scale)
        {
            return Mathf.PerlinNoise(x / scale, y / scale);
        }

        public static float Fbm(float x, float y, float scale, int octaves, float persistence = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f, s = scale;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x / s, y / s) * amp;
                norm += amp;
                amp *= persistence;
                s *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        public Texture2D ToTexture(string name, bool mipmaps = true, FilterMode filter = FilterMode.Bilinear)
        {
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, mipmaps);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = filter;
            t.SetPixels(Px);
            t.Apply(mipmaps);
            return t;
        }
    }

    public static class TexKit
    {
        /// <summary>Detailed grass (blade level noise). Tiles seamlessly thanks to Perlin wrap.</summary>
        public static Texture2D Grass(int size = 1024, float hueShift = 0f)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            Color dark = Color.HSVToRGB(0.28f + hueShift, 0.55f, 0.20f);
            Color mid = Color.HSVToRGB(0.27f + hueShift, 0.62f, 0.31f);
            Color light = Color.HSVToRGB(0.25f + hueShift, 0.55f, 0.44f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = PixelCanvas.Fbm(x, y, 26f, 3, 0.55f);
                    float blades = Mathf.PerlinNoise(x * 0.9f, y * 0.28f);
                    float m = Mathf.Clamp01(n * 0.75f + blades * 0.25f);
                    Color col = m < 0.45f ? Color.Lerp(dark, mid, m / 0.45f)
                                          : Color.Lerp(mid, light, (m - 0.45f) / 0.55f);
                    float wear = PixelCanvas.Fbm(x + 500f, y + 900f, 60f, 2);
                    if (wear < 0.35f) col = Color.Lerp(col, new Color(0.32f, 0.30f, 0.16f), (0.35f - wear) * 1.4f);
                    c.Set(x, y, col);
                }
            }
            return c.ToTexture("Grass_Albedo", true);
        }

        /// <summary>Normal map derived from the same noise so the grass catches the sun.</summary>
        public static Texture2D GrassNormal(int size = 512, float strength = 1.6f)
        {
            float[] h = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    h[y * size + x] = PixelCanvas.Fbm(x, y, 9f, 4) * 0.7f + Mathf.PerlinNoise(x * 0.7f, y * 0.2f) * 0.3f;

            PixelCanvas c = new PixelCanvas(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float hl = h[y * size + ((x - 1 + size) % size)];
                    float hr = h[y * size + ((x + 1) % size)];
                    float hd = h[((y - 1 + size) % size) * size + x];
                    float hu = h[((y + 1) % size) * size + x];
                    Vector3 n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                    c.Set(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            return c.ToTexture("Grass_Normal", true);
        }

        /// <summary>Classic 32 panel football look.</summary>
        public static Texture2D Ball(int size = 512)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float v = y / (float)size;
                    float shade = 1f - Mathf.Abs(v - 0.5f) * 0.25f;
                    float n = Mathf.PerlinNoise(x * 0.4f, y * 0.4f) * 0.06f;
                    c.Set(x, y, new Color(shade - n, shade - n, shade - n, 1f));
                }

            // black pentagons: one at the pole, five around it, five at the bottom band
            float r = size * 0.085f;
            c.Polygon(size * 0.5f, size * 0.97f, r * 1.15f, 5, 90f, Color.black);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f + 18f;
                float px = size * 0.5f + Mathf.Cos(a * Mathf.Deg2Rad) * size * 0.32f;
                float py = size * 0.19f + Mathf.Sin(a * Mathf.Deg2Rad) * size * 0.055f;
                c.Polygon(px, py, r, 5, a + 180f, Color.black);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f + 54f;
                float px = size * 0.5f + Mathf.Cos(a * Mathf.Deg2Rad) * size * 0.32f;
                float py = size * 0.78f + Mathf.Sin(a * Mathf.Deg2Rad) * size * 0.05f;
                c.Polygon(px, py, r, 5, a, Color.black);
            }
            c.Polygon(size * 0.5f, size * 0.5f, r * 0.9f, 6, 0f, Color.black);

            // seams
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color p = c.Get(x, y);
                    if (p.r < 0.25f) continue;
                    float seam = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    if (seam > 0.72f) c.Set(x, y, Color.Lerp(p, new Color(0.55f, 0.55f, 0.55f), (seam - 0.72f) * 2.2f));
                }
            return c.ToTexture("Ball_Albedo", true);
        }

        /// <summary>Diamond pattern goal net with alpha (used with a cutout material).</summary>
        public static Texture2D Net(int size = 256, float cellPx = 16f, float linePx = 2.2f)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            c.Fill(new Color(1f, 1f, 1f, 0f));
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / cellPx) % 1f;
                    float v = (y / cellPx) % 1f;
                    float d1 = Mathf.Abs(u - v);
                    float d2 = Mathf.Abs(u + v - 1f);
                    float w = linePx / cellPx;
                    if (d1 < w * 0.5f || d2 < w * 0.5f) c.Set(x, y, new Color(1f, 1f, 1f, 1f));
                }
            }
            return c.ToTexture("Goal_Net", false);
        }

        public enum KitPattern { Plain, VerticalStripes, Hoops, Sash, Halves, Shoulders }

        /// <summary>Club shirt texture.</summary>
        public static Texture2D Kit(int number, Color primary, Color secondary, KitPattern pattern, int size = 256)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            c.Fill(primary);
            switch (pattern)
            {
                case KitPattern.VerticalStripes:
                    for (int x = 0; x < size; x++)
                        if (((int)(x / (size / 8f))) % 2 == 1) c.Rect(x, 0, 1, size, secondary);
                    break;
                case KitPattern.Hoops:
                    for (int y = 0; y < size; y++)
                        if (((int)(y / (size / 7f))) % 2 == 1) c.Rect(0, y, size, 1, secondary);
                    break;
                case KitPattern.Sash:
                    for (int y = 0; y < size; y++)
                    {
                        int cx = Mathf.RoundToInt(size * 0.5f + (y - size * 0.5f) * 0.8f);
                        c.Rect(cx - size / 12, y, size / 6, 1, secondary);
                    }
                    break;
                case KitPattern.Halves:
                    c.Rect(0, 0, size / 2, size, secondary);
                    break;
                case KitPattern.Shoulders:
                    c.Rect(0, Mathf.RoundToInt(size * 0.78f), size, Mathf.RoundToInt(size * 0.22f), secondary);
                    break;
            }
            // fabric noise
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = (Mathf.PerlinNoise(x * 1.7f, y * 1.7f) - 0.5f) * 0.10f;
                    Color p = c.Get(x, y);
                    c.Set(x, y, new Color(Mathf.Clamp01(p.r + n), Mathf.Clamp01(p.g + n), Mathf.Clamp01(p.b + n), 1f));
                }
            // shirt number on the back (upper middle)
            if (number > 0)
            {
                float dw = size * 0.13f, dh = size * 0.20f, dt = size * 0.028f;
                string s = number.ToString();
                float totalW = s.Length * dw * 1.35f;
                float x0 = size * 0.5f - totalW * 0.5f;
                Color numCol = (secondary.grayscale > 0.6f) ? Color.black : Color.white;
                c.Number(number, x0, size * 0.55f, dw, dh, dt, numCol);
            }
            return c.ToTexture("Kit_" + number, true);
        }

        /// <summary>Advertising boards placed around the pitch.</summary>
        public static Texture2D AdBoard(string text, Color bg, Color fg, int w = 512, int h = 128)
        {
            PixelCanvas c = new PixelCanvas(w, h);
            c.Fill(bg);
            // border
            c.Rect(0, 0, w, 4, fg);
            c.Rect(0, h - 4, w, 4, fg);
            // fake "text": blocks of dots, cheap and readable from a distance
            int seed = text != null ? text.GetHashCode() : 12345;
            System.Random rnd = new System.Random(seed);
            int cursor = 20;
            while (cursor < w - 40)
            {
                int wordLen = rnd.Next(3, 8) * 12;
                c.RectBlend(cursor, h / 2 - 18, Mathf.Min(wordLen, w - 40 - cursor), 36, fg, 1f);
                cursor += wordLen + 18;
            }
            return c.ToTexture("Ad_" + text, false);
        }

        /// <summary>Sky cubemap with sun glow and soft clouds. Works in every pipeline.</summary>
        public static Cubemap Sky(int size, Vector3 sunDir, float dayAmount, int cloudSeed = 7)
        {
            Cubemap cube = new Cubemap(size, TextureFormat.RGBA32, true);
            cube.name = "Sky_Cubemap";
            Color zenith = Color.Lerp(new Color(0.03f, 0.05f, 0.12f), new Color(0.20f, 0.42f, 0.78f), dayAmount);
            Color horizon = Color.Lerp(new Color(0.06f, 0.07f, 0.14f), new Color(0.72f, 0.80f, 0.90f), dayAmount);
            Color ground = Color.Lerp(new Color(0.02f, 0.02f, 0.04f), new Color(0.25f, 0.28f, 0.26f), dayAmount);
            Vector3 sun = sunDir.normalized;

            for (int face = 0; face < 6; face++)
            {
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Vector3 dir = FaceDirection((CubemapFace)face, (x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                        float up = dir.y;
                        Color col;
                        if (up >= 0f)
                        {
                            float t = Mathf.Pow(Mathf.Clamp01(up), 0.55f);
                            col = Color.Lerp(horizon, zenith, t);
                            // sun
                            float sd = Vector3.Dot(dir, sun);
                            float sunGlow = Mathf.Pow(Mathf.Clamp01(sd), 22f);
                            col += new Color(1f, 0.95f, 0.82f) * sunGlow * 1.35f * dayAmount;
                            col += new Color(1f, 0.85f, 0.6f) * Mathf.Pow(Mathf.Clamp01(sd), 4f) * 0.16f * dayAmount;
                            // clouds (fbm in a plane at the sky dome distance)
                            Vector2 sp = new Vector2(dir.x, dir.z) / Mathf.Max(0.14f, up + 0.12f) * 0.6f;
                            float cloud = PixelCanvas.Fbm(sp.x * 90f + cloudSeed * 31f, sp.y * 90f + cloudSeed * 17f, 7f, 4, 0.55f);
                            cloud = Mathf.Clamp01((cloud - 0.44f) * 2.6f) * Mathf.Clamp01(up * 2.2f) * dayAmount;
                            col = Color.Lerp(col, Color.white * 0.93f, cloud * 0.85f);
                        }
                        else
                        {
                            col = Color.Lerp(horizon, ground, Mathf.Clamp01(-up * 2.2f));
                        }
                        px[y * size + x] = col;
                    }
                }
                cube.SetPixels(px, (CubemapFace)face);
            }
            cube.Apply(true);
            return cube;
        }

        public static Vector3 FaceDirection(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -v, -u).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1f, -v, u).normalized;
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v).normalized;
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v).normalized;
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f).normalized;
                default: return new Vector3(-u, -v, -1f).normalized;
            }
        }

        /// <summary>Skybox material that works with Built-in and URP.</summary>
        public static Material SkyMaterial(Cubemap cube)
        {
            Shader s = Shader.Find("Skybox/Cubemap");
            if (s == null) s = Shader.Find("Skybox/6 Sided");
            if (s == null) return null;
            Material m = new Material(s);
            m.SetTexture("_Tex", cube);
            m.SetFloat("_Exposure", 1f);
            return m;
        }

        /// <summary>Soft blob texture used for shadows and pitch decals.</summary>
        public static Texture2D Blob(int size = 128)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) / r;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    c.Set(x, y, new Color(0f, 0f, 0f, a));
                }
            return c.ToTexture("Blob_Shadow", false);
        }

        /// <summary>Concrete / seat texture for the stands.</summary>
        public static Texture2D Concrete(int size = 256)
        {
            PixelCanvas c = new PixelCanvas(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = PixelCanvas.Fbm(x, y, 12f, 4) * 0.7f + PixelCanvas.Fbm(x, y, 3f, 2) * 0.3f;
                    float g = Mathf.Lerp(0.42f, 0.62f, n);
                    c.Set(x, y, new Color(g, g, g * 0.99f));
                }
            return c.ToTexture("Concrete", true);
        }
    }
}
