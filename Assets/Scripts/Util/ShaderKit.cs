// -----------------------------------------------------------------------------
//  ShaderKit.cs — creates materials that work in BOTH the Built-in pipeline and
//  URP.  The game never ships .mat assets: every material is created at runtime
//  so nothing can break when the project is opened on another machine.
// -----------------------------------------------------------------------------
using UnityEngine;
using UnityEngine.Rendering;

namespace FootballLife.Util
{
    public static class ShaderKit
    {
        private static Shader lit;
        private static Shader litTransparent;
        private static Shader unlit;
        private static Shader cutout;
        private static bool ready;

        public static bool UsingUrp { get; private set; }

        private static void EnsureInit()
        {
            if (ready) return;
            ready = true;
            UsingUrp = GraphicsSettings.currentRenderPipeline != null;

            if (UsingUrp)
            {
                lit = Shader.Find("Universal Render Pipeline/Lit");
                unlit = Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Legacy Shaders/Diffuse");
            if (lit == null) lit = Shader.Find("Mobile/Diffuse");

            unlit = unlit != null ? unlit : Shader.Find("Unlit/Color");
            if (unlit == null) unlit = Shader.Find("Legacy Shaders/Unlit/Color");

            litTransparent = Shader.Find("Legacy Shaders/Transparent/Diffuse");
            if (litTransparent == null) litTransparent = lit;

            cutout = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse");
            if (cutout == null) cutout = lit;

            if (lit == null)
            {
                Debug.LogWarning("[ShaderKit] No lit shader found — falling back to the default material.");
            }
        }

        public static void Reset() { ready = false; }

        /// <summary>Opaque lit material.</summary>
        public static Material Lit(Color color, float smoothness = 0.1f, float metallic = 0f)
        {
            EnsureInit();
            Material m = new Material(lit);
            SetColor(m, color);
            SetFloat(m, "_Glossiness", smoothness);
            SetFloat(m, "_Smoothness", smoothness);
            SetFloat(m, "_Metallic", metallic);
            SetFloat(m, "_SpecularHighlights", smoothness > 0.35f ? 1f : 0f);
            return m;
        }

        /// <summary>Opaque lit material with a main texture (tiling supported).</summary>
        public static Material LitTex(Texture tex, Color tint, float smoothness = 0.1f, Vector2 tiling = default(Vector2))
        {
            Material m = Lit(tint, smoothness);
            SetTexture(m, "_MainTex", tex);
            SetTexture(m, "_BaseMap", tex);
            if (tiling != default(Vector2)) m.mainTextureScale = tiling;
            return m;
        }

        /// <summary>Material that only reacts to vertex colors (crowds, details).</summary>
        public static Material VertexColored(float smoothness = 0.05f)
        {
            EnsureInit();
            Material m;
            Shader vs = Shader.Find("Sprites/Default");
            if (vs != null)
            {
                m = new Material(vs);                     // always uses vertex colour + texture
                SetTexture(m, "_MainTex", White);
            }
            else
            {
                m = Lit(Color.white, smoothness);
                m.EnableKeyword("_VERTEXCOLOR");
            }
            m.color = Color.white;
            return m;
        }

        public static Material Unlit(Color color)
        {
            EnsureInit();
            Material m = new Material(unlit);
            SetColor(m, color);
            return m;
        }

        /// <summary>Cutout material used for the goal nets.</summary>
        public static Material Cutout(Texture2D tex, Color tint)
        {
            EnsureInit();
            Material m = new Material(cutout);
            SetColor(m, tint);
            SetTexture(m, "_MainTex", tex);
            SetTexture(m, "_BaseMap", tex);
            m.renderQueue = 2450;
            SetFloat(m, "_Cutoff", 0.35f);
            SetFloat(m, "_Mode", 1f);
            m.EnableKeyword("_ALPHATEST_ON");
            SetFloat(m, "_Glossiness", 0.02f);
            return m;
        }

        /// <summary>Transparent material (shadows on the grass, glass, etc).</summary>
        public static Material Transparent(Color color)
        {
            EnsureInit();
            Material m = new Material(litTransparent);
            SetColor(m, color);
            SetFloat(m, "_Glossiness", 0.05f);
            m.renderQueue = 3000;
            return m;
        }

        private static Texture2D white;
        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    white.Apply();
                    white.name = "WhitePixel";
                    white.wrapMode = TextureWrapMode.Repeat;
                }
                return white;
            }
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
        }

        public static void SetFloat(Material m, string prop, float v)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        public static void SetTexture(Material m, string prop, Texture t)
        {
            if (m.HasProperty(prop)) m.SetTexture(prop, t);
        }

        /// <summary>Turn shadows on/off for a renderer in a pipeline agnostic way.</summary>
        public static void SetShadows(Renderer r, bool cast, bool receive)
        {
            if (r == null) return;
            r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receive;
        }

        /// <summary>Create a GameObject with a mesh renderer + filter in one line.</summary>
        public static GameObject Mesh(string name, Mesh mesh, Material mat, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }
    }
}
