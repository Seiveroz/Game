// -----------------------------------------------------------------------------
//  GameBootstrap.cs — the entry point of the whole game.
//
//  Drop this component on one empty GameObject in an empty scene and press Play:
//  it generates every texture, builds the stadium, the pitch, the crowd, the
//  ball, both teams, the camera, the HUD and the match engine, and then runs the
//  match.  Nothing else has to be set up manually — no prefabs, no references to
//  drag, nothing that can break.
//
//  Global keys:  V camera   F1 AI debug   P pause   R restart   X slow motion
//                L language  Space/E/C/F/Q controls (see PlayerInputController)
// -----------------------------------------------------------------------------
using System.Collections;
using UnityEngine;
using FootballLife.AI;
using FootballLife.Football;
using FootballLife.Match;
using FootballLife.Stadium;
using FootballLife.UI;
using FootballLife.Util;

namespace FootballLife.Core
{
    public class GameBootstrap : MonoBehaviour
    {
        [Header("تنظیمات شروع")]
        public MatchConfig config = new MatchConfig();
        [Tooltip("اگر بخواهی بازیکن انسانی تیم میزبان را کنترل کند")]
        public bool controlHomeTeam = true;
        [Tooltip("کیفیت بافت‌ها (۰ سریع، ۲ بالا)")]
        [Range(0, 2)] public int textureQuality = 1;
        [Tooltip("نمایش صفحه شروع قبل از مسابقه")]
        public bool showStartMenu = true;

        public GameRoot root;
        public GameMenuUI menu;
        public MatchCamera matchCamera;
        public PlayerInputController input;
        public CrowdSystem crowd;
        public Light sun;

        public bool IsLoading { get { return loading; } }
        private bool loading = true;
        private bool matchStarted;
        private string loadMessage = "";
        private Transform worldRoot;
        private MatchEngine pendingEngine;

        private static GameBootstrap instance;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadowDistance = 140f;
            Time.fixedDeltaTime = 0.02f;

            // the game is a single scene: every object is created here
            GameObject rootGo = new GameObject("GameRoot");
            rootGo.transform.SetParent(transform, false);
            root = rootGo.AddComponent<GameRoot>();
            GameTuning tuning = rootGo.AddComponent<GameTuning>();
            root.tuning = tuning;
            root.config = config;
            GameRoot.I = root;

            // camera
            GameObject camGo = new GameObject("Match Camera");
            camGo.transform.SetParent(transform, false);
            matchCamera = camGo.AddComponent<MatchCamera>();
            camGo.transform.position = new Vector3(0f, 26f, -70f);
            camGo.transform.rotation = Quaternion.Euler(14f, 0f, 0f);

            // menu
            GameObject menuGo = new GameObject("Menu");
            menuGo.transform.SetParent(transform, false);
            menu = menuGo.AddComponent<GameMenuUI>();
            menu.bootstrap = this;

            StartCoroutine(BuildWorld());
        }

        private IEnumerator BuildWorld()
        {
            loadMessage = "ساخت چمن و بافت‌ها...";
            yield return null;
            int tex = textureQuality == 0 ? 256 : (textureQuality == 1 ? 512 : 1024);
            Texture2D grass = TexKit.Grass(tex);
            yield return null;
            Texture2D grassNormal = TexKit.GrassNormal(Mathf.Min(512, tex), 1.4f);
            yield return null;

            loadMessage = "ساخت زمین و استادیوم...";
            yield return null;
            GameObject world = new GameObject("World");
            world.transform.SetParent(transform, false);

            sun = EnvironmentBuilder.Build(world.transform, config.kickOffHour, out Cubemap sky);
            PitchBuilder.Build(world.transform, grass, grassNormal);
            StadiumBuilder.Build(world.transform, config.home.primary, config.away.primary);
            yield return null;

            loadMessage = "ساخت تماشاگران...";
            yield return null;
            GameObject crowdGo = new GameObject("Crowd");
            crowdGo.transform.SetParent(world.transform, false);
            crowd = crowdGo.AddComponent<CrowdSystem>();
            crowd.Build(crowdGo.transform, config.home.primary, config.away.primary, Mathf.Clamp(config.crowdCount, 2000, 60000));
            yield return null;

            loadMessage = "آماده‌سازی توپ و بازیکنان...";
            yield return null;
            BuildBall(world.transform);

            // match engine (the teams are created when the match starts)
            GameObject matchGo = new GameObject("Match");
            matchGo.transform.SetParent(transform, false);
            MatchRules rules = matchGo.AddComponent<MatchRules>();
            MatchEngine engine = matchGo.AddComponent<MatchEngine>();
            engine.rules = rules;
            engine.config = config;
            root.match = engine;
            yield return null;

            pendingEngine = engine;
            worldRoot = world.transform;

            loading = false;
            menu.Show(showStartMenu);
        }

        /// <summary>Called by the start menu (or automatically when the menu is disabled).</summary>
        public void BeginMatch()
        {
            if (matchStarted) return;
            matchStarted = true;
            config.home.humanControlled = controlHomeTeam;
            config.away.humanControlled = !controlHomeTeam;

            MatchEngine engine = pendingEngine;
            if (engine == null)
            {
                GameObject matchGo = new GameObject("Match");
                matchGo.transform.SetParent(transform, false);
                MatchRules rules2 = matchGo.AddComponent<MatchRules>();
                engine = matchGo.AddComponent<MatchEngine>();
                engine.rules = rules2;
                root.match = engine;
            }

            engine.Setup(config, root);
            matchCamera.ball = BallController.I;

            GameObject hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(transform, false);
            root.hud = hudGo.AddComponent<HudController>();
            root.hud.Build();

            GameObject inputGo = new GameObject("Input");
            inputGo.transform.SetParent(transform, false);
            input = inputGo.AddComponent<PlayerInputController>();
            input.cam = matchCamera;
            input.controlled = root.humanPlayer;
        }

        /// <summary>Rebuilds the sun / sky / fog after the kick-off hour changed in the menu.</summary>
        public void ApplyEnvironment()
        {
            if (worldRoot == null) return;
            Transform old = worldRoot.Find("Sun");
            if (old != null) Destroy(old.gameObject);
            Cubemap sky;
            sun = EnvironmentBuilder.Build(worldRoot, config.kickOffHour, out sky);
        }

        /// <summary>Rebuilds the crowd when the capacity changes in the menu.</summary>
        public void ApplyCrowdCapacity()
        {
            if (crowd == null) return;
            Transform t = crowd.transform;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
            crowd.Build(t, config.home.primary, config.away.primary, Mathf.Clamp(config.crowdCount, 2000, 60000));
        }

        private void BuildBall(Transform parent)
        {
            GameObject ballGo = new GameObject("Ball");
            ballGo.transform.SetParent(parent, false);
            ballGo.transform.position = new Vector3(0f, Pitch.BallRadius, 0f);

            SphereCollider sc = ballGo.AddComponent<SphereCollider>();
            sc.radius = Pitch.BallRadius;
            sc.material = Rb.MakeMaterial(0.32f, 0.4f, 0.62f);

            Rigidbody rb = ballGo.AddComponent<Rigidbody>();
            rb.mass = root.tuning.ball.mass;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Rb.SetDrag(rb, 0f);
            Rb.SetAngularDrag(rb, 0.06f);

            Material ballMat = ShaderKit.LitTex(TexKit.Ball(512), Color.white, 0.35f);
            GameObject visual = MeshKit.Object("BallVisual", SphereMesh(), ballMat, ballGo.transform, true);
            visual.transform.localScale = Vector3.one * (Pitch.BallRadius * 2f);

            BallController bc = ballGo.AddComponent<BallController>();
            bc.body = rb;
            bc.sphere = sc;
            bc.visual = visual.transform;
            BallController.I = bc;

            // a soft shadow blob under the ball helps judge its height
            GameObject shadow = new GameObject("BallShadow");
            shadow.transform.SetParent(parent, false);
            MeshFilter mf = shadow.AddComponent<MeshFilter>();
            mf.sharedMesh = QuadMesh();
            MeshRenderer mr = shadow.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ShaderKit.Transparent(new Color(0f, 0f, 0f, 0.34f));
            ShaderKit.SetShadows(mr, false, false);
            shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            shadow.AddComponent<BallShadowFollower>().target = ballGo.transform;
        }

        private static Mesh sphereMesh, quadMesh;
        private static Mesh SphereMesh()
        {
            if (sphereMesh == null) sphereMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere).GetComponent<MeshFilter>().sharedMesh;
            return sphereMesh;
        }
        private static Mesh QuadMesh()
        {
            if (quadMesh == null) quadMesh = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<MeshFilter>().sharedMesh;
            return quadMesh;
        }

        private void Update()
        {
            if (loading) return;

            if (Inp.CameraTogglePressed) matchCamera.Toggle();
            if (Inp.DebugTogglePressed && root.hud != null) root.hud.SetDebug(!root.hud.showDebug);
            if (Inp.SlowMotionPressed) root.tuning.globalSpeed = Mathf.Approximately(root.tuning.globalSpeed, 1f) ? 0.35f : 1f;
            if (Inp.PausePressed) TogglePause();
            if (Input.GetKeyDown(KeyCode.R)) RestartMatch();
            if (Input.GetKeyDown(KeyCode.L))
            {
                Loc.Toggle();
                if (root.hud != null) root.hud.RefreshHints();
            }

            // the crowd jumps after a goal
            if (crowd != null)
            {
                bool excited = root.match != null && root.match.state == MatchState.GoalCelebration;
                crowd.SetExcited(excited);
            }

            // the ball's shadow follows it
            if (input != null && input.controlled != null && root.humanPlayer != input.controlled)
                root.humanPlayer = input.controlled;
        }

        public bool paused;
        public void TogglePause()
        {
            paused = !paused;
            Time.timeScale = paused ? 0f : 1f;
            if (root.hud != null) root.hud.TogglePause(paused);
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        private void OnGUI()
        {
            if (!loading) return;
            int w = 520, h = 90;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.62f, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 20;
            style.normal.textColor = new Color(0.9f, 0.95f, 1f);
            GUI.Label(r, Loc.T("در حال ساخت بازی...\n", "Building the game...\n") + Loc.T(loadMessage, ReverseMap(loadMessage)), style);
        }

        /// <summary>The loading text is stored in Persian; this gives the English side.</summary>
        private static string ReverseMap(string persian)
        {
            switch (persian)
            {
                case "ساخت چمن و بافت‌ها...": return "Generating pitch textures...";
                case "ساخت زمین و استادیوم...": return "Building the stadium...";
                case "ساخت تماشاگران...": return "Filling the stands...";
                case "آماده‌سازی توپ و بازیکنان...": return "Creating the ball and the players...";
                case "چیدن تیم‌ها...": return "Setting up both teams...";
                default: return persian;
            }
        }
    }

    /// <summary>Keeps the ball's shadow blob on the grass below the ball.</summary>
    public class BallShadowFollower : MonoBehaviour
    {
        public Transform target;
        private void LateUpdate()
        {
            if (target == null) return;
            transform.position = new Vector3(target.position.x, 0.02f, target.position.z);
            float h = Mathf.Clamp01(target.position.y / 4f);
            float s = Mathf.Lerp(0.42f, 0.22f, h);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
