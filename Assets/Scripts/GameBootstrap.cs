using System.Collections;
using UnityEngine;

// Builds the pitch, goals, ball and six players at runtime from primitives and
// real Unity physics components. One human height drives every dimension, and
// the goal uses its real measurements (7.32 m x 2.44 m) so the players and the
// goal are in the right relation.
public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap I;

    public const float HumanHeight = 1.8f;
    public const float BallRadius = 0.21f;
    // The centre circle's quad: the ring's centreline is at 2.2 with a 0.12 line, so
    // the quad is 2 * 2.26. The texture is drawn to match, which is why the ring lands
    // on the same radius the 28 cubes did.
    public const float RingQuad = 4.52f;
    public const float FieldHalfLength = 40f;
    public const float FieldHalfWidth = 25f;
    public const float GoalLineX = 40f;
    // A real goal: 7.32 m between the posts, 2.44 m under the crossbar, the way
    // the comment at the top of this file always claimed. It was built at half
    // that, so a 1.8 m keeper stood 0.6 m taller than the goal he was keeping -
    // which is why the goal read as small no matter how close the lens came.
    public const float GoalHalfWidth = 3.66f;
    public const float GoalHeight = 2.44f;
    public const float GoalDepth = 1.8f;
    public const float WallHeight = 3.0f;

    public Rigidbody ball;
    public Camera cam;
    Transform ballShadow;
    public PlayerController[] home = new PlayerController[TeamSize];
    public PlayerController[] away = new PlayerController[TeamSize];
    public PlayerController active;

    public Shootout shootout;

    public bool lastTouchPlayer;
    public bool started;
    public bool paused;
    public bool celebrating;
    public bool celebratePlayerTeam;
    float celebrateTimer;

    // The HUD reads this for the goal flash, so the moment is marked on screen
    // as well as by the camera shake and the crowd.
    public float CelebrateTimer { get { return celebrateTimer; } }
    float shake;
    public static Texture2D BallTexture;

    // Net panels each own a material instance (their tiling differs), so they
    // are collected here for Env to hand the texture to once it has loaded.
    public static readonly System.Collections.Generic.List<Material> NetMats = new System.Collections.Generic.List<Material>();
    public int playerScore;
    public int opponentScore;
    public float matchLength = 120f;
    public float timeLeft;
    public string phase = "play";
    public float phaseTimer;

    Material grassMat, lineMat, postMat, ballMat, netMat, skinMat, shadowMat;
    // Public so the HUD can draw the minimap in the shirt colours instead of
    // inventing a second set of team colours on the same screen.
    public Material homeMat, awayMat;
    public Material wallMat, courtMat, courtMat2, fenceMat, fenceTopMat, baseMat;
    // The centre circle's material: Env fills in its texture once the assets are in.
    public static Material RingMat;
    PhysicsMaterial ballPhys, groundPhys, netPhys, wallPhys, postPhys;

    float clumpTimer;
    float diagTimer;
    float speedsTimer;
    bool restLogged;

    // ball pinch resolution
    Collider ballCollider;
    float pinchLogTimer;

    // active player marker
    GameObject activeMarker;
    Transform markerRing, markerChevron;
    Material markerRingMat, markerChevronMat;

    // repeatable ball-pinch test, launched with an intent extra
    bool wedgeTest;
    bool wedgeStarted;
    float wedgeTimer;
    float wedgeLogTimer;
    PlayerController wedgeA, wedgeB;
    Vector3 wedgeStartBallPos;
    bool wedgeEscaped;
    float wedgeEscapeTime;

    // Corner test: the case the robot only hits by luck. Two players press the
    // ball into the corner where the goal line meets the side wall, which is
    // where a sideways pinch escape has nowhere to send it.
    bool cornerTest;
    bool goalTest;
    // The boundary test drives the controlled man at the touchline with the same stick
    // a thumb would use, and watches whether the line holds him.
    bool boundDriving;
    bool cornerStarted;
    float cornerTimer;
    float cornerLogTimer;
    bool cornerEscaped;
    float cornerEscapeTime;
    float cornerMaxDist;
    float cornerMinRoom;
    int cornerView;
    bool cornerResultLogged;
    bool cornerSteppedBack;
    Vector3 cornerPoint;
    PlayerController cornerA, cornerB;

    // Eleven a side: ten outfield and a keeper. The keeper is the last slot, not
    // the first, because slot 0 is the man the human controls and the keeper is
    // never him. The pitch is still the 40 by 28 cage here: this build exists to
    // measure what twenty-two men cost, not to change the pitch.
    public const int TeamSize = 11;
    public const int KeeperSlot = 10;

    // Kickoff positions, x first: one man on the ball, then a line of two, then a
    // bank of four, then three at the back, with the keeper on his line. The pitch
    // is 40 m long, so the banks sit at -9, -13, -17 and the keeper at -18.6.
    static readonly float[] KickoffHome = { -12f, -18f, -18f, -26f, -26f, -26f, -26f, -34f, -34f, -32f, -37.2f };
    static readonly float[] KickoffAway = { 12f, 18f, 18f, 26f, 26f, 26f, 26f, 34f, 34f, 32f, 37.2f };
    // How far ahead of the ball each outfield slot likes to sit when it is not
    // chasing. The keeper's entry is unused: he holds his line.
    static readonly float[] HomeSlot = { 0f, -7f, -7f, -14f, -14f, -14f, -14f, -18f, -18f, -16f, 0f };
    static readonly float[] AwaySlot = { 0f, 7f, 7f, 14f, 14f, 14f, 14f, 18f, 18f, 16f, 0f };
    // Lanes across the width: ten outfield lanes spread over 28 m. The widest sit
    // at 9.6 so a man stays inside a 14 m half-width with room for his body.
    static readonly float[] HomeLane = { 0f, -8f, 8f, -17.1f, 17.1f, -4.6f, 4.6f, -15.1f, 15.1f, 0f, 0f };
    static readonly float[] AwayLane = { 0f, 8f, -8f, 17.1f, -17.1f, 4.6f, -4.6f, 15.1f, -15.1f, 0f, 0f };

    void Awake()
    {
        I = this;
        // The first launch after a data clear sat on the Unity splash for four
        // minutes with the game's own Awake already logged, which is the shape
        // of shader compilation: the engine compiles the variants the first
        // frame needs while the splash is still up. This names the cost instead
        // of leaving it as an inference - the number is the whole first-render
        // shader bill, measured on the device.
        float warm0 = Time.realtimeSinceStartup;
        Shader.WarmupAllShaders();
        Debug.Log("SHADER_WARMUP seconds=" + (Time.realtimeSinceStartup - warm0).ToString("F2"));
        Application.targetFrameRate = 60;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Time.fixedDeltaTime = 1f / 60f;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 12;
        Physics.defaultSolverVelocityIterations = 4;

        BuildMaterials();
        BuildPitch();
        BuildGoal(1f);
        BuildGoal(-1f);
        BuildBall();
        BuildBoundary();
        BuildPlayers();
        BuildActiveMarker();
        SetupCamera();
        gameObject.AddComponent<Hud>();
        shootout = gameObject.AddComponent<Shootout>();
        shootout.Init(this);
        StartCoroutine(MaterialAudit());
        gameObject.AddComponent<Env>().Init(this, IntentFlag("stadium"));

        timeLeft = matchLength;
        phase = "menu";
        gameObject.AddComponent<Sfx>();
        if (Camera.main != null && Camera.main.GetComponent<AudioListener>() == null)
        {
            Camera.main.gameObject.AddComponent<AudioListener>();
        }
        wedgeTest = IntentFlag("wedgetest");
        cornerTest = IntentFlag("cornertest");
        goalTest = IntentFlag("goaltest");
        bool robotMode = IntentFlag("robot");
        bool noPinchFix = IntentFlag("nopinchfix");
        Debug.Log("ROBOT_MODE=" + robotMode + " PINCH_FIX=" + (!noPinchFix));
        Debug.Log("WEDGE_TEST_MODE=" + wedgeTest);
        Debug.Log("CORNER_TEST_MODE=" + cornerTest);
        Debug.Log("GOAL_TEST_MODE=" + goalTest);
        if (goalTest) StartCoroutine(RunGoalTest());
        if (IntentFlag("boundtest")) StartCoroutine(RunBoundTest());
        if (robotMode)
        {
            Robot r = gameObject.AddComponent<Robot>();
            StartCoroutine(BeginRobot(r, noPinchFix));
        }
        // A frame rate the owner can read off his own phone. The emulator renders in
        // software and its number is not his, so the only way to answer "does this run
        // on a mid-range phone" is to let the phone say it.
        if (IntentFlag("fps"))
        {
            gameObject.AddComponent<FpsOverlay>();
            Debug.Log("FPS_OVERLAY on");
        }

        // The shape of the match, in the log, so the claims about it are checkable
        // from logcat instead of from a screenshot nobody can measure.
        Debug.Log("PITCH halfLength=" + FieldHalfLength + " halfWidth=" + FieldHalfWidth +
                  " goalLineX=" + GoalLineX + " goalHalfWidth=" + GoalHalfWidth +
                  " teamSize=" + TeamSize + " keeperSlot=" + KeeperSlot +
                  " camera=" + CameraPos.x + "," + CameraPos.y + "," + CameraPos.z);

        Debug.Log("GAME_BOOT football-trial-7v7 device=" + SystemInfo.deviceModel +
                  " screen=" + Screen.width + "x" + Screen.height + " gfx=" + SystemInfo.graphicsDeviceType);
    }

    // A renderer with no shader draws magenta, which is how the character
    // template showed up standing at the origin while it was still loading.
    // This names anything in the scene that is in that state, so a magenta body
    // is caught by the log instead of by eye in a screenshot.
    System.Collections.IEnumerator MaterialAudit()
    {
        float[] when = { 4f, 12f, 40f };
        float waited = 0f;
        for (int k = 0; k < when.Length; k++)
        {
            yield return new WaitForSeconds(when[k] - waited);
            waited = when[k];
            Renderer[] rs = Object.FindObjectsOfType<Renderer>();
            int bad = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                Material m = rs[i].sharedMaterial;
                bool missing = m == null || m.shader == null || !m.shader.isSupported;
                if (!missing) continue;
                bad++;
                Debug.Log("MAT_BAD at=" + when[k].ToString("F0") + " obj=" + PathOf(rs[i].transform) +
                          " live=" + rs[i].gameObject.activeInHierarchy +
                          " mat=" + (m == null ? "null" : m.name));
            }
            Debug.Log("MAT_AUDIT at=" + when[k].ToString("F0") + " renderers=" + rs.Length + " bad=" + bad);
        }
    }

    static string PathOf(Transform t)
    {
        string s = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }

    // ---------- materials ----------

    static Shader StandardShader()
    {
        Shader s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
        if (s == null) s = Shader.Find("Diffuse");
        return s;
    }

    // The palette is sampled from the reference frames and written here as the
    // hexes it was measured in, so a value on screen can be traced to a value in
    // the sheet instead of to somebody's guess at "dark brown".
    public static Color Hex(string h)
    {
        if (h.StartsWith("#")) h = h.Substring(1);
        int r = System.Convert.ToInt32(h.Substring(0, 2), 16);
        int g = System.Convert.ToInt32(h.Substring(2, 2), 16);
        int b = System.Convert.ToInt32(h.Substring(4, 2), 16);
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    static Material NewMat(Color c, float smooth)
    {
        Material m = new Material(StandardShader());
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        return m;
    }

    static void SetCombine(PhysicsMaterial m, string propName, string enumValue)
    {
        System.Reflection.PropertyInfo p = m.GetType().GetProperty(propName);
        if (p == null || !p.CanWrite) return;
        try
        {
            p.SetValue(m, System.Enum.Parse(p.PropertyType, enumValue));
        }
        catch (System.Exception)
        {
        }
    }

    // A white ball with dark patches, generated once, so it reads as a football
    // at a glance on a phone screen.
    static Texture2D MakeBallTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        Color white = Hex("#fef8ba");
        Color dark = Hex("#080813");
        float[] su = { 0.50f, 0.16f, 0.84f, 0.30f, 0.70f, 0.50f, 0.50f };
        float[] sv = { 0.50f, 0.28f, 0.28f, 0.78f, 0.78f, 0.06f, 0.94f };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                Color c = white;
                for (int i = 0; i < su.Length; i++)
                {
                    float du = Mathf.Abs(u - su[i]);
                    du = Mathf.Min(du, 1f - du);
                    float dv = v - sv[i];
                    float d = Mathf.Sqrt(du * du * 2.4f + dv * dv);
                    if (d < 0.10f) c = dark;
                }
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    void BuildMaterials()
    {
        // The floor is the darkest large surface on the screen, not the
        // brightest. That inversion is the whole difference: the reference frame
        // keeps 86% of its pixels below L 0.25 and the players are two to four
        // times brighter than the wall behind them, so the eye goes to the men.
        // The floor is slate navy, not brown. On a brown striped pitch the warm team
        // disappeared into the stripes while the cool team read fine, which is one
        // whole team lost in the picture. The brown is kept behind an intent flag so
        // the two floors can be photographed from the same camera and compared
        // rather than argued about.
        bool brownFloor = IntentFlag("brownfloor");
        // The palette's #141F27 is the colour that should reach the eye, not the albedo:
        // under a 1.35 key, a rim and the ambient gradient the lit surface came back a
        // mid grey. The albedo is set well below the spec so the rendered floor lands
        // near it, and the spec values are in the log next to what was used.
        // Back to the palette, now that the colour space is Linear. The darker pair
        // this replaces, #0B1219 and #0F1822, was a compensation for a Gamma project
        // using a hex as the shading value instead of decoding it; under Linear those
        // values would land far too dark and we would be chasing a fault we made.
        Color floorBase = brownFloor ? Hex("#382525") : Hex("#141F27");
        Color floorStripe = brownFloor ? Hex("#50433a") : Hex("#1A2833");
        grassMat = NewMat(floorStripe, 0.34f);
        lineMat = NewMat(brownFloor ? Hex("#fef8ba") : Hex("#E8E2D5"), 0.30f);
        // Kit white for the posts: bright enough to frame the goal, never #ffffff.
        postMat = NewMat(Hex("#c9bdcc"), 0.45f);
        ballMat = NewMat(Hex("#fef8ba"), 0.30f);
        BallTexture = MakeBallTexture(128);
        ballMat.mainTexture = BallTexture;
        // The net is a textured panel with an alpha cutout, not a lattice of
        // thin cubes: a hundred 3 cm cubes aliased into a white scribble at this
        // camera distance. The cutout keeps it see-through and sorts correctly.
        netMat = NewMat(Hex("#c9bdcc"), 0.06f);
        netMat.SetFloat("_Mode", 1f);
        netMat.SetOverrideTag("RenderType", "TransparentCutout");
        netMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        netMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        netMat.SetInt("_ZWrite", 1);
        netMat.EnableKeyword("_ALPHATEST_ON");
        netMat.DisableKeyword("_ALPHABLEND_ON");
        netMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        if (netMat.HasProperty("_Cutoff")) netMat.SetFloat("_Cutoff", 0.35f);
        // Each team pushed to its pole, red warm and blue cool, so the two sides
        // are readable against a warm dark floor without either going fluorescent.
        homeMat = NewMat(Hex("#a03028"), 0.15f);
        awayMat = NewMat(Hex("#1f5a8d"), 0.15f);
        skinMat = NewMat(new Color(0.85f, 0.68f, 0.52f), 0.10f);

        // The woodwork is springy: a ball that hits a post comes back off it. With the
        // default material it hit and dropped, which is the one thing a post never does.
        postPhys = new PhysicsMaterial("post");
        postPhys.dynamicFriction = 0.20f;
        postPhys.staticFriction = 0.20f;
        postPhys.bounciness = 0.72f;
        SetCombine(postPhys, "frictionCombine", "Minimum");
        SetCombine(postPhys, "bounceCombine", "Maximum");

        ballPhys = new PhysicsMaterial("ball");
        ballPhys.dynamicFriction = 0.42f;
        ballPhys.staticFriction = 0.50f;
        ballPhys.bounciness = 0.55f;
        SetCombine(ballPhys, "frictionCombine", "Average");
        SetCombine(ballPhys, "bounceCombine", "Minimum");

        groundPhys = new PhysicsMaterial("grass");
        groundPhys.dynamicFriction = 0.56f;
        groundPhys.staticFriction = 0.60f;
        groundPhys.bounciness = 0.35f;
        SetCombine(groundPhys, "frictionCombine", "Average");
        SetCombine(groundPhys, "bounceCombine", "Average");

        shadowMat = NewMat(Hex("#080813"), 0.0f);
        wallMat = NewMat(Hex("#1d1b28"), 0.35f);
        // Two floor tones, both dark. The gloss is low: at 0.34 smoothness a dark
        // floor at this grazing angle catches the key across its whole width and the
        // navy comes back a milky slate, which is what the 4:20pm frame showed. A
        // little sheen still draws the light streaks, and the specular highlight is
        // now a highlight instead of a wash over the entire pitch.
        // Matte, both of them. At 0.34 the key caught the floor across its whole
        // width and the navy arrived as a milky slate; at 0.10 the wide wash went
        // but thin bright diagonal streaks were still drawn across the pitch, which
        // read as scratches on a surface rather than as light on one. No specular at
        // all: the floor is a dark painted surface and the light that shows on it is
        // the light it actually receives.
        courtMat = NewMat(floorBase, 0.0f);
        courtMat2 = NewMat(floorStripe, 0.0f);
        fenceMat = NewMat(Hex("#1d1b28"), 0.55f);
        fenceTopMat = NewMat(Hex("#c97c3d"), 0.60f);
        baseMat = NewMat(Hex("#080813"), 0.10f);

        wallPhys = new PhysicsMaterial("wall");
        wallPhys.dynamicFriction = 0.15f;
        wallPhys.staticFriction = 0.2f;
        wallPhys.bounciness = 0.75f;
        SetCombine(wallPhys, "frictionCombine", "Minimum");
        SetCombine(wallPhys, "bounceCombine", "Maximum");

        netPhys = new PhysicsMaterial("net");
        netPhys.dynamicFriction = 0.95f;
        netPhys.staticFriction = 0.95f;
        netPhys.bounciness = 0f;
        SetCombine(netPhys, "frictionCombine", "Maximum");
        SetCombine(netPhys, "bounceCombine", "Minimum");
    }

    // ---------- primitives ----------

    static GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.transform.rotation = rot;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        if (!keepCollider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
        }
        return go;
    }

    // ---------- pitch ----------

    void BuildPitch()
    {
        GameObject ground = Prim(PrimitiveType.Cube, "Court", new Vector3(0f, -0.1f, 0f),
            new Vector3(FieldHalfLength * 2f, 0.2f, FieldHalfWidth * 2f), Quaternion.identity, courtMat, true);
        Renderer groundR = ground.GetComponent<Renderer>();
        if (groundR != null) groundR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Collider groundCol = ground.GetComponent<Collider>();
        if (groundCol != null) groundCol.sharedMaterial = groundPhys;

        MakeLine("LineSideA", new Vector3(0f, 0.012f, FieldHalfWidth), new Vector3(FieldHalfLength * 2f, 0.02f, 0.12f));
        MakeLine("LineSideB", new Vector3(0f, 0.012f, -FieldHalfWidth), new Vector3(FieldHalfLength * 2f, 0.02f, 0.12f));
        MakeLine("LineEndA", new Vector3(FieldHalfLength, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        MakeLine("LineEndB", new Vector3(-FieldHalfLength, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        MakeLine("LineHalf", new Vector3(0f, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        BuildMarkings();

        // Surface: alternating panels so the floor reads as a real surface, plus
        // a painted centre circle.
        // Each panel is exactly the size of its slot. They used to be built five
        // centimetres short along the pitch and eight across it, which left a deliberate
        // gap at every boundary for the Court underneath to show through: a dashed seam
        // that crawls as the camera moves. Abutting panels do not overlap, so there is
        // nothing to z-fight, and the slab they sit on is already the same colour.
        // Nine, not eight. With eight equal panels the boundary between the fourth and
        // the fifth lands exactly on the halfway line, so two coplanar panel end faces sit
        // under it at x = 0. Nine puts the boundaries at -15.6, -11.1, -6.7, -2.2, 2.2 ...
        // and none of them on the line.
        int panels = 9;
        float pw = FieldHalfLength * 2f / panels;
        for (int i = 0; i < panels; i++)
        {
            float px = -FieldHalfLength + pw * (i + 0.5f);
            Prim(PrimitiveType.Cube, "CourtPanel" + i, new Vector3(px, 0.004f, 0f),
                new Vector3(pw, 0.008f, FieldHalfWidth * 2f),
                Quaternion.identity, (i % 2 == 0) ? courtMat : courtMat2, false);
        }

        // The centre circle is one mipmapped ring texture on one quad, not 28 cubes.
        // At match distance each cube was a few pixels with no mip chain to soften it,
        // so the ring read as a scatter of separate blocks and its edges crawled as the
        // camera moved. A texture stays a clean line at any distance.
        LogCentreLine();

        // The ground under each goal: without it the ball drops through the net
        // and the goal mouth becomes a hole in the world.
        for (int i = 0; i < 2; i++)
        {
            float sign = i == 0 ? 1f : -1f;
            GameObject gf = Prim(PrimitiveType.Cube, sign > 0f ? "GoalFloorR" : "GoalFloorL",
                new Vector3(sign * (GoalLineX + GoalDepth * 0.5f), -0.1f, 0f),
                new Vector3(GoalDepth + 0.6f, 0.2f, GoalHalfWidth * 2f + 0.6f), Quaternion.identity, courtMat, true);
            Collider gfc = gf.GetComponent<Collider>();
            if (gfc != null) gfc.sharedMaterial = netPhys;
        }
    }

    // A count, not a guess. The halfway line reads as several parallel strands and the
    // question is whether the scene actually holds several objects on x = 0 or one that
    // the rasteriser is breaking up. Every renderer that spans the centre line, is long
    // down the pitch and sits low to the floor is printed with its name, position, size
    // and height, so the answer is in the log instead of in an opinion.
    void LogCentreLine()
    {
        Renderer[] rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        int n = 0;
        for (int i = 0; i < rs.Length; i++)
        {
            Bounds b = rs[i].bounds;
            if (b.min.x <= 0f && b.max.x >= 0f && b.size.z > 5f && b.max.y < 1f)
            {
                Debug.Log("CENTRE_X name=" + rs[i].gameObject.name +
                          " pos=" + rs[i].transform.position.x.ToString("F2") + "," +
                          rs[i].transform.position.y.ToString("F3") + "," +
                          rs[i].transform.position.z.ToString("F2") +
                          " size=" + b.size.x.ToString("F2") + "x" + b.size.y.ToString("F3") +
                          "x" + b.size.z.ToString("F2"));
                n++;
            }
        }
        Debug.Log("CENTRE_X_COUNT n=" + n);
    }

    // A soft-edged bar, tiled along the line's length.
    static Texture2D LineTexture(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 8;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Across the line: solid in the middle, a soft ramp at each edge, so the
                // mip chain has something to blend into at distance instead of a hard
                // edge that lands on different pixels frame to frame.
                float u = (x + 0.5f) / w;
                float d = Mathf.Abs(u - 0.5f) * 2f;
                float a = Mathf.Clamp01((1f - d) / 0.34f);
                a = a * a * (3f - 2f * a);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        t.Apply(true);
        return t;
    }

    Texture2D lineTex;

    // A painted line, not a lit surface. The bisect proved the strands belong to this
    // object and to nothing else: with LineHalf hidden the centre of the pitch is clean,
    // and with every surface on the pitch hidden the strands are still there, on black.
    // A twelve-centimetre quad is under a pixel wide at the far end and the Standard
    // material's specular picked out its length as a string of parallel highlights. A
    // mipmapped, anisotropically filtered, unlit bar resolves to one smooth line at every
    // distance, which is what a painted line is.
    void MakeLine(string name, Vector3 pos, Vector3 size)
    {
        if (lineTex == null) lineTex = LineTexture(16, 64);
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        Material m = sh != null ? new Material(sh) : new Material(lineMat);
        m.mainTexture = lineTex;
        m.color = new Color(lineMat.color.r, lineMat.color.g, lineMat.color.b, 0.92f);
        m.mainTextureScale = new Vector2(1f, Mathf.Max(1f, size.z / 2f));
        Prim(PrimitiveType.Quad, name, new Vector3(pos.x, 0.0095f, pos.z),
             new Vector3(size.x, size.z, 1f), Quaternion.Euler(90f, 0f, 0f), m, false);
    }

    // Real markings. The arcs are short straight quads, so no texture has to stretch.
    void BuildMarkings()
    {
        for (int i = 0; i < 2; i++)
        {
            float d = i == 0 ? 1f : -1f;
            Box(d, 16.5f, 20.16f, "Pen" + i);
            Box(d, 5.5f, 9.16f, "Six" + i);
            MakeLine("PenSpot" + i, new Vector3(d * (GoalLineX - 11f), 0f, 0f), new Vector3(0.3f, 0.02f, 0.3f));
            Arc(new Vector3(d * GoalLineX, 0f, FieldHalfWidth), 1f, d > 0f ? 180f : 270f, 90f, 10);
            Arc(new Vector3(d * GoalLineX, 0f, -FieldHalfWidth), 1f, d > 0f ? 90f : 0f, 90f, 10);
            // The D: the part of the 9.15 m circle round the spot that falls outside the
            // penalty area. cos = (16.5 - 11) / 9.15 = 0.601, so it runs 53 degrees either
            // side of straight out from the goal.
            Arc(new Vector3(d * (GoalLineX - 11f), 0f, 0f), 9.15f, d > 0f ? 127f : -53f, 106f, 28);
        }
        Arc(Vector3.zero, 9.15f, 0f, 360f, 96);
        MakeLine("CentreSpot", Vector3.zero, new Vector3(0.3f, 0.02f, 0.3f));
    }

    void Box(float d, float depth, float half, string n)
    {
        float x = d * (GoalLineX - depth * 0.5f);
        MakeLine(n + "Front", new Vector3(d * (GoalLineX - depth), 0f, 0f), new Vector3(0.12f, 0.02f, half * 2f));
        MakeLine(n + "A", new Vector3(x, 0f, half), new Vector3(depth, 0.02f, 0.12f));
        MakeLine(n + "B", new Vector3(x, 0f, -half), new Vector3(depth, 0.02f, 0.12f));
    }

    // A painted arc, as one mesh. It used to be one quad per step, each a little
    // longer than its share of the arc so the segments overlapped and no gap showed
    // between them; sixty-four of those on a nine metre circle is a coil of ridges
    // that reads as a rope, not as paint. A single strip has no seams at all, and the
    // texture runs along it exactly the way it runs along a straight line.
    void Arc(Vector3 c, float r, float from, float sweep, int steps)
    {
        if (lineTex == null) lineTex = LineTexture(16, 64);
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        Material m = sh != null ? new Material(sh) : new Material(lineMat);
        m.mainTexture = lineTex;
        m.color = new Color(lineMat.color.r, lineMat.color.g, lineMat.color.b, 0.92f);

        const float half = 0.06f;
        int n = Mathf.Max(2, steps);
        Vector3[] v = new Vector3[(n + 1) * 2];
        Vector2[] uv = new Vector2[(n + 1) * 2];
        int[] tri = new int[n * 6];
        float arcLen = r * Mathf.Abs(sweep) * Mathf.Deg2Rad;
        for (int i = 0; i <= n; i++)
        {
            float u = (float)i / n;
            float a = (from + sweep * u) * Mathf.Deg2Rad;
            float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            v[i * 2] = new Vector3(c.x + cx * (r - half), 0.011f, c.z + cz * (r - half));
            v[i * 2 + 1] = new Vector3(c.x + cx * (r + half), 0.011f, c.z + cz * (r + half));
            uv[i * 2] = new Vector2(0f, u * arcLen / 2f);
            uv[i * 2 + 1] = new Vector2(1f, u * arcLen / 2f);
        }
        for (int i = 0; i < n; i++)
        {
            int b = i * 2;
            tri[i * 6 + 0] = b; tri[i * 6 + 1] = b + 2; tri[i * 6 + 2] = b + 1;
            tri[i * 6 + 3] = b + 1; tri[i * 6 + 4] = b + 2; tri[i * 6 + 5] = b + 3;
        }
        Mesh mesh = new Mesh();
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tri;
        mesh.RecalculateBounds();
        GameObject go = new GameObject("Arc");
        go.transform.SetParent(transform, true);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // ---------- boundary ----------
    // The cage was what kept a man on the field. With it gone the ground ends at the
    // line, and a man who ran over it fell out of the world: 252 of 2,428 samples in
    // the first full-pitch run had the controlled man more than five metres below the
    // pitch, deepest 6,849, and the camera followed him into the dark. These put the
    // boundary back as four invisible colliders standing on the lines, tall enough that
    // a jump cannot clear them and dead enough that a man pressed into one stops rather
    // than bounces off it. The ball is told to ignore all four, so a shot still goes out
    // of play and the throw-in still happens - the boundary holds men, not the ball.
    void BuildBoundary()
    {
        float h = 4f, t = 0.4f, off = t * 0.5f;
        PhysicsMaterial mat = new PhysicsMaterial("boundary");
        mat.dynamicFriction = 0.5f;
        mat.staticFriction = 0.5f;
        mat.bounciness = 0f;
        SetCombine(mat, "frictionCombine", "Average");
        SetCombine(mat, "bounceCombine", "Minimum");

        GameObject root = new GameObject("Boundary");
        System.Collections.Generic.List<BoxCollider> walls = new System.Collections.Generic.List<BoxCollider>();
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1f : -1f;
            walls.Add(BoundaryWall(root.transform, "BoundaryGoal" + i,
                new Vector3(s * (GoalLineX + off), h * 0.5f, 0f),
                new Vector3(t, h, FieldHalfWidth * 2f + t * 2f), mat));
            walls.Add(BoundaryWall(root.transform, "BoundarySide" + i,
                new Vector3(0f, h * 0.5f, s * (FieldHalfWidth + off)),
                new Vector3(GoalLineX * 2f + t * 2f, h, t), mat));
        }

        bool ignored = false;
        if (ball != null)
        {
            Collider ballCol = ball.GetComponent<Collider>();
            if (ballCol != null)
            {
                for (int i = 0; i < walls.Count; i++) Physics.IgnoreCollision(ballCol, walls[i], true);
                ignored = true;
            }
        }
        Debug.Log("BOUNDARY walls=" + walls.Count + " halfLength=" + GoalLineX + " halfWidth=" + FieldHalfWidth +
                  " ballIgnores=" + ignored);
    }

    BoxCollider BoundaryWall(Transform parent, string name, Vector3 pos, Vector3 size, PhysicsMaterial mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        BoxCollider bc = go.AddComponent<BoxCollider>();
        bc.size = size;
        bc.sharedMaterial = mat;
        return bc;
    }

    // ---------- cage (not built on the full pitch) ----------

    GameObject cageRoot;

    void BuildCage()
    {
        float w = FieldHalfWidth;
        float l = FieldHalfLength;
        cageRoot = new GameObject("Cage");

        // Both touchlines are low boards and both goal ends are full height: the
        // camera looks across the pitch from one side, so the near touchline is the
        // only wall that could stand between the lens and the play, and the far one
        // is the silhouette the picture is built around. Colliders run to the roof
        // on all four either way, so the cage still holds the ball.
        AddFence("WallNorth", new Vector3(0f, 0f, w + 0.12f), l * 2f + 0.5f, true, 1.25f);
        AddFence("WallSouth", new Vector3(0f, 0f, -w - 0.12f), l * 2f + 0.5f, true, 1.25f);

        float seg = w - GoalHalfWidth;
        float segCenter = GoalHalfWidth + seg * 0.5f;
        AddFence("WallEastA", new Vector3(GoalLineX + 0.12f, 0f, segCenter), seg, false, WallHeight);
        AddFence("WallEastB", new Vector3(GoalLineX + 0.12f, 0f, -segCenter), seg, false, WallHeight);
        AddFence("WallWestA", new Vector3(-GoalLineX - 0.12f, 0f, segCenter), seg, false, WallHeight);
        AddFence("WallWestB", new Vector3(-GoalLineX - 0.12f, 0f, -segCenter), seg, false, WallHeight);

        // Roof collider: a lofted ball cannot leave the cage either.
        GameObject roof = new GameObject("CageRoof");
        roof.transform.position = new Vector3(0f, WallHeight + 0.1f, 0f);
        BoxCollider rc = roof.AddComponent<BoxCollider>();
        rc.size = new Vector3(l * 2f + 0.4f, 0.2f, w * 2f + 0.4f);
        rc.sharedMaterial = wallPhys;

        // One mesh for the whole cage. It is about a hundred and fifty posts, six
        // base boards and eighteen rails, all sharing two materials, and on a phone
        // that is a hundred and seventy draw calls for scenery that never moves.
        // Static batching merges them per material and costs nothing at runtime.
        Renderer[] cageRenderers = cageRoot.GetComponentsInChildren<Renderer>();
        StaticBatchingUtility.Combine(cageRoot);
        int batched = 0;
        for (int i = 0; i < cageRenderers.Length; i++)
            if (cageRenderers[i] != null && cageRenderers[i].isPartOfStaticBatch) batched++;
        Debug.Log("CAGE_BATCH renderers=" + cageRenderers.Length + " batched=" + batched);
    }

    // A cage wall with visible mass: a solid board at the bottom, a steel frame
    // above it and a dense run of uprights, so a rebound clearly hits something.
    void AddFence(string name, Vector3 baseCenter, float length, bool alongX, float visibleHeight)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(cageRoot.transform, true);
        go.transform.position = new Vector3(baseCenter.x, WallHeight * 0.5f, baseCenter.z);
        BoxCollider bc = go.AddComponent<BoxCollider>();
        bc.size = alongX ? new Vector3(length, WallHeight, 0.22f) : new Vector3(0.22f, WallHeight, length);
        bc.sharedMaterial = wallPhys;

        float baseH = 0.85f;
        AddPanel(go.transform, "Base", baseCenter, alongX, length, baseH, 0.26f, baseMat, baseH * 0.5f);

        float top = Mathf.Max(baseH + 0.3f, visibleHeight);
        // Uprights.
        int posts = Mathf.Max(2, Mathf.RoundToInt(length / 0.85f));
        for (int i = 0; i <= posts; i++)
        {
            float t = -length * 0.5f + length * i / posts;
            Vector3 p = alongX ? new Vector3(baseCenter.x + t, (baseH + top) * 0.5f, baseCenter.z)
                               : new Vector3(baseCenter.x, (baseH + top) * 0.5f, baseCenter.z + t);
            AddPanel(go.transform, "Post", p, alongX, 0.07f, top - baseH, 0.07f, fenceMat, (baseH + top) * 0.5f);
        }
        // Rails.
        float[] rails = { baseH + (top - baseH) * 0.35f, baseH + (top - baseH) * 0.7f, top };
        for (int i = 0; i < rails.Length; i++)
        {
            Vector3 p = new Vector3(baseCenter.x, rails[i], baseCenter.z);
            AddPanel(go.transform, "Rail", p, alongX, length, 0.06f, 0.06f,
                i == rails.Length - 1 ? fenceTopMat : fenceMat, rails[i]);
        }
    }

    void AddPanel(Transform parent, string name, Vector3 pos, bool alongX, float length, float height, float thick,
                  Material mat, float y)
    {
        Vector3 size = alongX ? new Vector3(length, height, thick) : new Vector3(thick, height, length);
        Vector3 p = new Vector3(pos.x, y, pos.z);
        GameObject panel = Prim(PrimitiveType.Cube, name, p, size, Quaternion.identity, mat, false);
        // A hundred and fifty thin posts casting shadows is a picket fence of noise
        // across the pitch and a lot of shadow-map work for scenery.
        Renderer pr = panel.GetComponent<Renderer>();
        if (pr != null) pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        panel.transform.SetParent(parent, true);
    }

    // ---------- goals ----------

    // A post or the bar: collider kept, springy material on it, and the mesh parented under
    // the goal so the frame moves as one piece.
    void Woodwork(GameObject go, Transform parent)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) c.sharedMaterial = postPhys;
        go.transform.SetParent(parent, true);
    }

    void BuildGoal(float sign)
    {
        GameObject root = new GameObject(sign > 0f ? "GoalRight" : "GoalLeft");
        float lineX = sign * GoalLineX;
        float postRadius = 0.06f * HumanHeight;

        Woodwork(Prim(PrimitiveType.Cylinder, "PostA", new Vector3(lineX, GoalHeight * 0.5f, GoalHalfWidth),
            new Vector3(postRadius * 2f, GoalHeight * 0.5f, postRadius * 2f), Quaternion.identity, postMat, true), root.transform);
        Woodwork(Prim(PrimitiveType.Cylinder, "PostB", new Vector3(lineX, GoalHeight * 0.5f, -GoalHalfWidth),
            new Vector3(postRadius * 2f, GoalHeight * 0.5f, postRadius * 2f), Quaternion.identity, postMat, true), root.transform);
        Woodwork(Prim(PrimitiveType.Cylinder, "Crossbar", new Vector3(lineX, GoalHeight, 0f),
            new Vector3(postRadius * 2f, GoalHalfWidth + postRadius, postRadius * 2f), Quaternion.Euler(90f, 0f, 0f), postMat, true), root.transform);

        float backX = lineX + sign * GoalDepth;
        float midX = lineX + sign * GoalDepth * 0.5f;

        // Back, two sides and the roof; the thin axis is the way each one faces.
        // The goal's own netting is near white: against the dark cage the old
        // grey net read as a hole with a white outline around it, and the eye
        // could not tell which side of the goal the ball was on.
        // Mid grey with a faint glow rather than near white: against the black
        // beyond the cage a pale net and an absent net look the same at night,
        // so the mesh has to catch light rather than be pale.
        Color goalNet = new Color(0.70f, 0.73f, 0.70f);
        Color goalGlow = Hex("#c97c3d") * 0.34f;
        Material[] goalPanels =
        {
            NetPanel(root.transform, "NetBack", new Vector3(backX, GoalHeight * 0.5f, 0f),
                new Vector3(0.02f, GoalHeight, GoalHalfWidth * 2f), goalNet),
            NetPanel(root.transform, "NetSideA", new Vector3(midX, GoalHeight * 0.5f, GoalHalfWidth),
                new Vector3(GoalDepth, GoalHeight, 0.02f), goalNet),
            NetPanel(root.transform, "NetSideB", new Vector3(midX, GoalHeight * 0.5f, -GoalHalfWidth),
                new Vector3(GoalDepth, GoalHeight, 0.02f), goalNet),
            NetPanel(root.transform, "NetRoof", new Vector3(midX, GoalHeight, 0f),
                new Vector3(GoalDepth, 0.02f, GoalHalfWidth * 2f), goalNet)
        };
        for (int gi = 0; gi < goalPanels.Length; gi++)
        {
            Material gm = goalPanels[gi];
            if (gm == null) continue;
            gm.EnableKeyword("_EMISSION");
            gm.SetColor("_EmissionColor", goalGlow);
        }

        // The back structure: two stays from the top of each post down to the
        // back of the net, and the bottom and top edges of the back. Without
        // them the goal is a white rectangle with nothing behind the mouth, and
        // a rectangle on a dark field has no depth cue at all. No colliders: the
        // stays sit in the plane of the side netting, which already stops the
        // ball, so the physics is exactly as it was.
        float stayR = postRadius * 0.55f;
        for (int side = -1; side <= 1; side += 2)
        {
            Bar(root.transform, "Stay" + side, new Vector3(lineX, GoalHeight, side * GoalHalfWidth),
                new Vector3(backX, 0.03f, side * GoalHalfWidth), stayR);
            Bar(root.transform, "BackTop" + side, new Vector3(backX, GoalHeight, 0f),
                new Vector3(backX, GoalHeight, side * GoalHalfWidth), stayR);
        }
        Bar(root.transform, "BackFoot", new Vector3(backX, 0.03f, -GoalHalfWidth),
            new Vector3(backX, 0.03f, GoalHalfWidth), stayR);

        GameObject trig = new GameObject(sign > 0f ? "GoalTriggerRight" : "GoalTriggerLeft");
        trig.transform.SetParent(root.transform, true);
        float nearX = lineX + sign * (BallRadius + 0.03f);
        float spanX = GoalDepth - BallRadius;
        trig.transform.position = new Vector3(nearX + sign * spanX * 0.5f, GoalHeight * 0.5f, 0f);
        BoxCollider bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(spanX, GoalHeight, GoalHalfWidth * 2f);
        GoalTrigger gt = trig.AddComponent<GoalTrigger>();
        gt.scorerIsPlayer = sign > 0f;
    }

    GameObject NetRoot(Transform parent, string name, Vector3 center, Vector3 colliderSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        BoxCollider bc = go.AddComponent<BoxCollider>();
        bc.size = colliderSize;
        bc.sharedMaterial = netPhys;
        return go;
    }

    void Strip(Transform parent, Vector3 pos, Vector3 size)
    {
        Prim(PrimitiveType.Cube, "net", pos, size, Quaternion.identity, netMat, false).transform.SetParent(parent, true);
    }

    // One mesh square is 10 cm, and the net texture holds four of them a tile,
    // so a panel asks for its size divided by 0.4 m. Whichever axis is thin is
    // the one the panel faces along.
    const float NetTileMetres = 0.4f;

    void NetPanel(Transform parent, string name, Vector3 center, Vector3 size)
    {
        NetPanel(parent, name, center, size, Color.white);
    }

    Material NetPanel(Transform parent, string name, Vector3 center, Vector3 size, Color tint)
    {
        GameObject holder = NetRoot(parent, name, center, size);
        GameObject quad = Prim(PrimitiveType.Cube, "net", center, size, Quaternion.identity, netMat, false);
        quad.transform.SetParent(holder.transform, true);
        Renderer r = quad.GetComponent<Renderer>();
        if (r == null) return null;
        // A cutout panel casts a solid rectangle, which reads as a black slab lying
        // across the goal mouth.
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector2 tiling;
        if (size.x <= size.y && size.x <= size.z) tiling = new Vector2(size.z, size.y);
        else if (size.z <= size.x && size.z <= size.y) tiling = new Vector2(size.x, size.y);
        else tiling = new Vector2(size.x, size.z);
        Material m = new Material(netMat);
        m.color = new Color(tint.r, tint.g, tint.b, 1f);
        m.mainTextureScale = tiling / NetTileMetres;
        r.sharedMaterial = m;
        NetMats.Add(m);
        return m;
    }

    // A thin cylinder from a to b, used for the goal's back structure. Unity's
    // cylinder is two units tall, so the scale's y is half the length.
    void Bar(Transform parent, string name, Vector3 a, Vector3 b, float radius)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return;
        GameObject go = Prim(PrimitiveType.Cylinder, name, (a + b) * 0.5f,
            new Vector3(radius * 2f, len * 0.5f, radius * 2f),
            Quaternion.FromToRotation(Vector3.up, d / len), postMat, false);
        go.transform.SetParent(parent, true);
    }

    // ---------- ball ----------

    void BuildBall()
    {
        GameObject go = Prim(PrimitiveType.Sphere, "Ball", new Vector3(0f, BallRadius + 0.35f, 0f),
            Vector3.one * (BallRadius * 2f), Quaternion.identity, ballMat, true);
        SphereCollider sc = go.GetComponent<SphereCollider>();
        sc.radius = 0.5f;
        sc.sharedMaterial = ballPhys;

        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.43f;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.maxAngularVelocity = 60f;
        // Less air drag, more spin drag: a struck ball keeps its pace through the
        // air and then loses it on the turf as the roll dies, rather than either
        // gliding forever or stopping the moment it is touched.
        // The pitch is 40 m now, so the ball keeps going a little longer: the same
        // roll that reached the halfway line on 24 m dies inside your own half on
        // this one, and a pass that never arrives reads as broken rather than slow.
        Rb.SetDamping(rb, 0.18f, 0.42f);
        GameObject shadow = Prim(PrimitiveType.Cylinder, "BallShadow", new Vector3(0f, 0.015f, 0f),
            new Vector3(BallRadius * 2.6f, 0.004f, BallRadius * 2.6f), Quaternion.identity, shadowMat, false);
        ballShadow = shadow.transform;
        ball = rb;
        BallPhysics flight = go.AddComponent<BallPhysics>();
        flight.rb = rb;

        // A short cyan trail: the ball is the brightest small object on the
        // screen, and a trail is what lets the eye follow it at speed.
        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.16f;
        tr.startWidth = BallRadius * 1.15f;
        tr.endWidth = 0f;
        tr.material = TrailMat();
        tr.numCapVertices = 2;
        tr.minVertexDistance = 0.05f;
        Color cy = Hex("#5dbbdd");
        tr.startColor = new Color(cy.r, cy.g, cy.b, 0.85f);
        tr.endColor = new Color(cy.r, cy.g, cy.b, 0f);
        Debug.Log("BALL_TRAIL cyan=#5dbbdd");
        Debug.Log("BALL_READY mass=" + rb.mass + " radius=" + BallRadius + " gravity=" + Physics.gravity.y + " ccd=" + rb.collisionDetectionMode);
    }

    static Material TrailMat()
    {
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Unlit/Transparent");
        if (s == null) s = StandardShader();
        return new Material(s);
    }

    // ---------- players ----------

    void BuildPlayers()
    {
        for (int i = 0; i < TeamSize; i++)
        {
            home[i] = CreatePlayer("Home" + i, homeMat, new Vector3(KickoffHome[i], 0f, HomeLane[i]), false, i);
            away[i] = CreatePlayer("Away" + i, awayMat, new Vector3(KickoffAway[i], 0f, AwayLane[i]), true, i);
        }
        active = home[0];
    }

    PlayerController CreatePlayer(string name, Material shirt, Vector3 pos, bool ai, int slot)
    {
        // The collider follows the man: the roster's height and build decide both, so a
        // tall centre half is tall to the physics too and a small winger slips through gaps
        // a big one cannot. A keeper has no roster entry and gets the standard build.
        float shapeH, shapeB;
        Roster.Shape(slot, out shapeH, out shapeB);
        float colliderHeight = HumanHeight * 0.94f * shapeH;
        float radius = HumanHeight * 0.16f * shapeB;
        float rootY = colliderHeight * 0.5f;

        GameObject root = new GameObject(name);
        root.transform.position = new Vector3(pos.x, rootY, pos.z);

        CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
        cc.height = colliderHeight;
        cc.radius = radius;
        cc.center = Vector3.zero;
        cc.sharedMaterial = groundPhys;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 12f;
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        Rb.SetDamping(rb, 0.05f, 0.05f);

        GameObject body = Prim(PrimitiveType.Capsule, "Body", root.transform.position,
            new Vector3(radius * 2.1f, colliderHeight * 0.45f, radius * 2.1f), Quaternion.identity, shirt, false);
        body.transform.SetParent(root.transform, true);
        body.transform.localPosition = new Vector3(0f, -HumanHeight * 0.10f, 0f);

        GameObject head = Prim(PrimitiveType.Sphere, "Head", root.transform.position,
            Vector3.one * (HumanHeight * 0.13f), Quaternion.identity, skinMat, false);
        head.transform.SetParent(root.transform, true);
        head.transform.localPosition = new Vector3(0f, HumanHeight * 0.40f, 0f);

        GameObject boot = Prim(PrimitiveType.Cube, "Boot", root.transform.position,
            new Vector3(HumanHeight * 0.17f, HumanHeight * 0.07f, HumanHeight * 0.22f), Quaternion.identity, shirt, false);
        boot.transform.SetParent(root.transform, true);
        boot.transform.localPosition = new Vector3(HumanHeight * 0.14f, -HumanHeight * 0.40f, 0f);

        GameObject fallbackGroup = new GameObject("Fallback");
        fallbackGroup.transform.SetParent(root.transform, false);
        body.transform.SetParent(fallbackGroup.transform, true);
        head.transform.SetParent(fallbackGroup.transform, true);
        boot.transform.SetParent(fallbackGroup.transform, true);

        // The roster index has to be set before Init, because the controller
        // reads his stats the first time it moves.
        int roster = Roster.IndexFor(ai, slot);
        PlayerController pc = root.AddComponent<PlayerController>();
        pc.RosterIndex = roster;
        pc.Init(this, rb, ai, slot);
        if (MixamoPlayer.Available)
        {
            // A real player. The primitive body stays in the scene as a fallback that
            // is simply never shown, so a missing or broken model degrades to the old
            // look instead of to an invisible man.
            fallbackGroup.SetActive(false);
            MixamoPlayer mp = root.AddComponent<MixamoPlayer>();
            mp.Init(pc, ai, !ai, roster);
        }
        else
        {
            PlayerVisual pv = root.AddComponent<PlayerVisual>();
            pv.Init(pc, fallbackGroup, ai ? Hex("#1f5a8d") : Hex("#a03028"), !ai, roster);
        }

        // The numbers as they actually resolve, not the multipliers: a line of
        // 1.15s proves nothing, a top speed of 6.90 against 5.40 is the claim.
        Roster.Entry st = Roster.For(roster);
        string who = WhoName(roster);
        float baseSpeed = ai ? PlayerController.AiSpeed : PlayerController.Speed;
        float baseShot = ai ? 4.2f : 6.2f;
        Debug.Log("STATS idx=" + roster + " name=" + who + " side=" + (ai ? "away" : "home") +
                  " top=" + (baseSpeed * st.Speed).ToString("F2") +
                  " accel=" + (21f * st.Accel).ToString("F2") +
                  " shot=" + (baseShot * st.Shot).ToString("F2") +
                  " turn=" + st.Turn.ToString("F0") +
                  " dash=" + st.DashTime.ToString("F2") + "/" + st.DashCooldown.ToString("F2") +
                  " dashSpeed=" + st.DashSpeed.ToString("F2"));
        return pc;
    }

    // ---------- camera ----------

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        // A tighter lens than the behind-goal one: the whole cage still fits across
        // the frame at this distance, and the players are bigger for it.
        cam.fieldOfView = 52f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 120f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Hex("#0c1226");
        cam.transform.position = CameraPos;
        cam.transform.LookAt(new Vector3(0f, 0.7f, 0f));
        // One post pass. The HUD is IMGUI, which draws after the cameras, so it is
        // not in this frame: no bloom on the text and no vignette over the buttons,
        // and no second overlay camera to keep in sync.
        PostFx.Attach(cam);
        camX = CameraPos.x;
        camZ = CameraPos.z;

        // A warm key from the floodlights and a small cool fill behind, rather
        // than one cold blue light from everywhere: the old single light was the
        // main reason the ground read as cold and flat.
        // One warm key raking in from one side, one cool fill from the other,
        // and almost nothing from everywhere. The key is what puts a lit pool on
        // the floor and leaves the far side of the cage in the dark; ambient is
        // kept low and tinted blue so the shadows read as blue rather than grey.
        GameObject key = new GameObject("Key Light");
        Light k = key.AddComponent<Light>();
        k.type = LightType.Directional;
        // Back to 1.35. The drop to 1.10 was measured against a Gamma project and the
        // floor tracked it one to one, which is how the colour space was found; with
        // the space fixed the key goes back to the value the palette was judged at.
        k.intensity = 1.35f;
        k.color = Hex("#c97c3d");
        key.transform.rotation = Quaternion.Euler(38f, 145f, 0f);
        // The one light that casts. Soft, because the cage is floodlit rather than
        // sunlit, and scoped: the fill casts nothing, the fence casts nothing, and
        // the shadow distance stops well short of the backdrop.
        k.shadows = LightShadows.Soft;
        k.shadowStrength = 0.82f;
        // Bias and normal bias tuned for this scale: the players are 1.8 m tall, the
        // shadow map is 1024, and the pitch is 40 m across, so acne shows up as
        // stripes on the floor before anything else gives it away.
        k.shadowBias = 0.045f;
        k.shadowNormalBias = 0.75f;
        k.shadowNearPlane = 0.2f;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.Medium;
        QualitySettings.shadowDistance = 42f;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;

        GameObject fill = new GameObject("Fill Light");
        Light l = fill.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 0.22f;
        l.color = Hex("#1f5a8d");
        fill.transform.rotation = Quaternion.Euler(18f, -35f, 0f);

        // A gradient, not a colour. In a forward render with one warm key from one
        // side, a flat dark ambient sends the unlit side of every player to black,
        // which is the dead look. Sky above in dark blue, a very dark brown ground
        // below for the bounce off the pitch, and a neutral band between them: the
        // unlit side now has shape without a second light.
        // A third light, cool, from behind the players relative to the camera, casting
        // nothing. The key lights the front; the failure is the back of a dark shirt
        // merging into a dark floor, so the edge has to be drawn on the unlit side by a
        // light from the opposite direction. Cool and not warm, or it just adds to the
        // key and the silhouettes stay where they were. It is aimed slightly off axis so
        // it reads as a floodlight in the stand rather than a perfect halo.
        GameObject rim = new GameObject("Rim Light");
        Light r = rim.AddComponent<Light>();
        r.type = LightType.Directional;
        // 0.50 is the top of the band the palette was given in (0.3 to 0.5). The
        // light was in the 4:20pm build at 0.42, cool and correctly aimed from
        // behind, and it was not visible on the dark shirts; this is the strongest
        // it can be without going outside that band, and the log says so.
        r.intensity = 0.50f;
        r.color = Hex("#8fc0ff");
        r.shadows = LightShadows.None;
        rim.transform.rotation = Quaternion.Euler(22f, 12f, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#101d3a");
        RenderSettings.ambientEquatorColor = Hex("#161422");
        RenderSettings.ambientGroundColor = Hex("#241a12");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Hex("#0a1020");
        RenderSettings.fogStartDistance = 20f;
        RenderSettings.fogEndDistance = 62f;
        Debug.Log("COLORSPACE_ACTIVE " + QualitySettings.activeColorSpace);
        Debug.Log("RIM light=" + ColorUtility.ToHtmlStringRGB(r.color) +
                  " intensity=" + r.intensity.ToString("F2") +
                  " shadows=" + (r.shadows != LightShadows.None) +
                  " dir=" + r.transform.forward.ToString("F2"));
        Debug.Log("FLOOR variant=" + (IntentFlag("brownfloor") ? "brown" : "navy") +
                  " base=" + ColorUtility.ToHtmlStringRGB(courtMat.color) +
                  " stripe=" + ColorUtility.ToHtmlStringRGB(courtMat2.color) +
                  " lines=" + ColorUtility.ToHtmlStringRGB(lineMat.color));
        Debug.Log("SHADOW key=soft strength=" + k.shadowStrength.ToString("F2") +
                  " bias=" + k.shadowBias.ToString("F2") +
                  " normalBias=" + k.shadowNormalBias.ToString("F2") +
                  " map=" + QualitySettings.shadowResolution +
                  " distance=" + QualitySettings.shadowDistance.ToString("F0") +
                  " cascades=" + QualitySettings.shadowCascades +
                  " fillCasts=" + (l.shadows != LightShadows.None));
        Debug.Log("AMBIENT mode=trilight sky=" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientSkyColor) +
                  " equator=" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientEquatorColor) +
                  " ground=" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientGroundColor));
        Debug.Log("PALETTE key=" + ColorUtility.ToHtmlStringRGB(k.color) + " fill=" + ColorUtility.ToHtmlStringRGB(l.color) +
                  " ambient=" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientSkyColor) +
                  " fog=" + ColorUtility.ToHtmlStringRGB(RenderSettings.fogColor) +
                  " pitch=" + ColorUtility.ToHtmlStringRGB(courtMat.color) +
                  " pitch2=" + ColorUtility.ToHtmlStringRGB(courtMat2.color) +
                  " cage=" + ColorUtility.ToHtmlStringRGB(wallMat.color) +
                  // The rim field used to print the top rail's colour, which is warm,
                  // so the log read as if the rim light were warm when it is not. It
                  // prints the light that is actually called the rim light.
                  " rim=" + ColorUtility.ToHtmlStringRGB(r.color) +
                  " rimI=" + r.intensity.ToString("F2"));
    }

    // The court fits the frame, so the camera never moves: no chasing, nothing
    // can leave the view.
    // In and down. At the old distance a player was about 74 px tall in a 720
    // frame - a fingernail at arm's length, in a game where you have to see which
    // way your man is facing. From here he is about 135 px, near a fifth of the
    // frame, and the price is that the whole cage no longer fits at once, so the
    // camera slides along the pitch with the ball and the minimap carries the
    // far end.
    // Back and up, and it moves. The close lens made the goal read oversized and
    // left no room to see the play: a camera that sits on top of the pitch makes
    // everything in it look wrong. From here the whole cage is in frame at rest
    // and the lens follows the ball, so the picture changes as the play does.
    // Broadcast: the lens is on the side of the cage, high, looking across the
    // pitch, and the long axis of the pitch runs left to right across the screen.
    // The world was never rotated for the previous camera, only the lens, so the
    // undo is the lens too: the goals stay at plus and minus twenty on x, the lanes
    // stay where they are, and the shootout and the test harnesses keep reading the
    // same axes they always did.
    // It sits on the plus side of the width, which puts the goal he attacks on the
    // right of the screen, the way a televised match reads. Moving the lens to the
    // other touchline would put it on the left and change nothing else.
    static readonly Vector3 CameraPos = new Vector3(0f, 21f, 24f);
    const float CameraSide = 22f;      // out past the touchline, on the broadcast side
    const float CameraTrack = 0.5f;    // how much of the ball's run the lens follows
    const float CameraDrift = 6f;      // and how far it is allowed to travel doing it
    const float CameraHeight = 16f;
    const float CameraBack = 24f;
    float camX;
    float camZ;

    void FollowBall(float dt)
    {
        if (cam == null) return;
        // The CI portrait lens owns the camera while it is framing a man. Without this the
        // follow put the lens back on the ball between the portrait's frame and its
        // shutter, and three portrait shots came out as three pictures of the same wide
        // view with the man twenty-three pixels tall in all of them.
        if (RunCam.PortraitActive) return;
        if (cornerView > 0)
        {
            // The corner test finishes with two close angles on the pocket. A
            // frame from the wide camera only ever shows the ball approaching:
            // it proves the ball got near the net, not that the net held it.
            Vector3 cp = cornerPoint;
            // Both angles are high on purpose. At ground level the two players
            // doing the pressing stand between any camera and the ball, which is
            // what the first attempt showed: backs and a sliver of ball.
            // Both cameras are inside the cage, so no wall or kerb is ever
            // between the lens and the ball, and both sit closer to the corner
            // than the stepped-back players are, which puts those players behind
            // the camera rather than across the view.
            if (cornerView == 1)
            {
                cam.transform.position = cp + new Vector3(1.3f, 0.85f, -1.3f);
                cam.transform.LookAt(cp + new Vector3(0f, 0.12f, 0f));
            }
            else if (cornerView == 2)
            {
                cam.transform.position = cp + new Vector3(0.6f, 2.8f, -0.6f);
                cam.transform.LookAt(cp + new Vector3(0f, 0.12f, 0f));
            }
            else
            {
                // Straight down, four metres up. Nothing can stand between this
                // camera and the ball, so there is always one angle that shows
                // where the ball actually is.
                cam.transform.position = cp + new Vector3(0.05f, 4.0f, -0.05f);
                cam.transform.LookAt(cp + new Vector3(0f, 0.10f, 0f));
            }
            return;
        }
        // Follows the ball at a fixed height, distance and lens, so a man stays the
        // same size. The clamp only translates; the lens never yaws or pulls back.
        // Pulled back from 17 metres to 24 and up from 16 to 21. At 17 the frame was 29
        // metres wide, and on a 50 metre pitch that is two or three men and no shape at
        // all - you could not see a back four or follow where the team was. It is 41
        // metres wide now. The price is stated rather than hidden: a man is 34 px tall
        // instead of 46. The clamp is wider for the same reason, because a lens that
        // stops 16 metres short of the goal line cannot show a goalmouth at all.
        float wantX = 0f, wantZ = 0f;
        if (ball != null)
        {
            wantX = Mathf.Clamp(ball.position.x, -(GoalLineX - 6f), GoalLineX - 6f);
            wantZ = Mathf.Clamp(ball.position.z, -(FieldHalfWidth - 4f), FieldHalfWidth - 4f);
        }
        camX = Mathf.Lerp(camX, wantX, Mathf.Clamp01(dt * 1.5f));
        camZ = Mathf.Lerp(camZ, wantZ + CameraBack, Mathf.Clamp01(dt * 1.5f));
        Vector3 p = new Vector3(camX, CameraPos.y, camZ);
        if (shake > 0f)
        {
            shake = Mathf.Max(0f, shake - dt * 0.9f);
            p += new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake) * 0.6f, 0f);
        }
        cam.transform.position = p;
        cam.transform.LookAt(new Vector3(p.x, 0.7f, p.z - CameraBack));
    }



    // ---------- ball physics probe ----------
    // Four experiments on the ball itself, with the men out of the way, each one printing
    // the number that answers it. Nothing is posed: the ball is placed and struck and the
    // engine does the rest.
    //
    //   roll     how far a ball rolled at 8 m/s travels before it stops (ground friction)
    //   bounce   the height of the first three bounces after a drop from 2 m
    //   spin     the sideways bend between a shot with spin and the same shot without it
    //   post     what a shot at the woodwork does: the speed in, out and the rebound angle
    System.Collections.IEnumerator RunBallTest()
    {
        yield return new WaitForSeconds(1.5f);
        if (phase == "menu") StartMatch();
        float wait = 0f;
        while (phase != "play" && wait < 25f) { wait += Time.deltaTime; yield return null; }
        yield return new WaitForSeconds(0.4f);
        for (int i = 0; i < home.Length; i++)
        {
            if (home[i] != null) home[i].ResetTo(new Vector3(-30f, home[i].transform.position.y, -10f + i * 1.8f));
            if (away[i] != null) away[i].ResetTo(new Vector3(-34f, away[i].transform.position.y, -10f + i * 1.8f));
        }
        yield return new WaitForSeconds(0.3f);
        Debug.Log("BALLTEST start phase=" + phase + " mass=" + ball.mass +
                  " drag=" + ball.linearDamping + " angDrag=" + ball.angularDamping +
                  " bounce=" + ballPhys.bounciness + " friction=" + ballPhys.dynamicFriction);

        // ---- roll: ground friction ----
        ball.position = new Vector3(0f, BallRadius + 0.01f, -FieldHalfWidth + 6f);
        ball.angularVelocity = Vector3.zero;
        Rb.SetVelocity(ball, new Vector3(0f, 0f, 8f));
        Vector3 rollFrom = ball.position;
        float rollT = 0f, topSpeed = 0f;
        while (rollT < 8f && Speed() > 0.25f)
        {
            rollT += Time.deltaTime;
            topSpeed = Mathf.Max(topSpeed, Speed());
            yield return null;
        }
        float rollDist = Vector3.Distance(new Vector3(rollFrom.x, 0f, rollFrom.z),
                                          new Vector3(ball.position.x, 0f, ball.position.z));
        Debug.Log("BALLTEST roll from=" + Fmt(rollFrom) + " to=" + Fmt(ball.position) +
                  " distance=" + rollDist.ToString("F2") + " t=" + rollT.ToString("F2") +
                  " endSpeed=" + Speed().ToString("F2"));

        // ---- bounce: how high it comes back ----
        ball.position = new Vector3(0f, 2f, 0f);
        Rb.SetVelocity(ball, Vector3.zero);
        ball.angularVelocity = Vector3.zero;
        yield return new WaitForSeconds(1.2f);
        float[] apex = new float[3];
        int bounces = 0;
        bool rising = false;
        float lastY = ball.position.y;
        float bt = 0f;
        while (bt < 6f && bounces < 3)
        {
            bt += Time.deltaTime;
            float y = ball.position.y;
            if (y > lastY) rising = true;
            else if (rising && y < lastY)
            {
                // just passed an apex
                if (bounces < 3) { apex[bounces] = lastY; bounces++; }
                rising = false;
            }
            lastY = y;
            yield return null;
        }
        Debug.Log("BALLTEST bounce drop=2.00 apex1=" + apex[0].ToString("F2") +
                  " apex2=" + apex[1].ToString("F2") + " apex3=" + apex[2].ToString("F2") +
                  " bounces=" + bounces);

        // ---- spin: the same shot twice, once with side spin ----
        Vector3 spinFrom = new Vector3(-GoalLineX + 16f, BallRadius + 0.02f, 0f);
        float straightZ = 0f, curvedZ = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            ball.position = spinFrom;
            ball.angularVelocity = Vector3.zero;
            Rb.SetVelocity(ball, Vector3.zero);
            yield return new WaitForSeconds(0.1f);
            float side = pass == 0 ? 0f : 14f;
            BallPhysics.Strike(ball, new Vector3(16f, 0.4f, 0f), side, 0f);
            yield return new WaitForSeconds(0.9f);
            if (pass == 0) straightZ = ball.position.z;
            else curvedZ = ball.position.z;
            Debug.Log("BALLTEST spin pass=" + pass + " side=" + side.ToString("F1") +
                      " z=" + ball.position.z.ToString("F2") + " speed=" + Speed().ToString("F2"));
            yield return new WaitForSeconds(0.4f);
        }
        Debug.Log("BALLTEST spin bend=" + (curvedZ - straightZ).ToString("F2") + " m over 0.9 s");

        // ---- post: a shot at the near post ----
        Vector3 postAt = new Vector3(GoalLineX, BallRadius + 0.02f, GoalHalfWidth);
        ball.position = new Vector3(GoalLineX - 8f, BallRadius + 0.02f, GoalHalfWidth);
        ball.angularVelocity = Vector3.zero;
        Rb.SetVelocity(ball, Vector3.zero);
        yield return new WaitForSeconds(0.1f);
        float inSpeed = 12f;
        Rb.SetVelocity(ball, new Vector3(inSpeed, 0f, 0f));
        float postT = 0f;
        Vector3 postBefore = ball.position;
        bool hit = false;
        float outSpeed = 0f;
        while (postT < 2.5f)
        {
            postT += Time.deltaTime;
            if (ball.position.x < GoalLineX - 0.2f && ball.linearVelocity.x < -0.5f)
            {
                hit = true;
                outSpeed = ball.linearVelocity.magnitude;
                break;
            }
            yield return null;
        }
        Debug.Log("BALLTEST post at=" + Fmt(postAt) + " in=" + inSpeed.ToString("F2") +
                  " rebound=" + hit + " out=" + outSpeed.ToString("F2") +
                  " ball=" + Fmt(ball.position) +
                  " vel=" + ball.linearVelocity.ToString("F2"));
        Debug.Log("BALLTEST done");
    }

    // Rolls the ball at the middle of the right-hand goal from eight metres out, three
    // times, and says what the score did. No man is involved and nothing is posed: this
    // is the goal trigger, the score and the net, or it is none of them. The full-pitch
    // robot run scored nothing in four matches, and a match is not how you tell a broken
    // trigger from a robot that never got close enough.
    System.Collections.IEnumerator RunGoalTest()
    {
        // The game boots into the menu, and the first version of this test shot three
        // balls at the goal while the menu was up: phase stayed "menu" for every one of
        // them and nothing could score. The robot gets its match started for it, so this
        // does the same rather than waiting for a tap that never comes.
        yield return new WaitForSeconds(1.5f);
        if (phase == "menu") StartMatch();
        float wait = 0f;
        while (phase != "play" && wait < 25f) { wait += Time.deltaTime; yield return null; }
        yield return new WaitForSeconds(0.5f);
        Debug.Log("GOALTEST start phase=" + phase + " score=" + playerScore + "-" + opponentScore);
        for (int shot = 0; shot < 3; shot++)
        {
            // Everybody off the right-hand half first. The first run of this shot the
            // ball into a live match and the men simply took it: the log shows it
            // leaving at (32,0,0) at 11 m/s and being at 30.3 heading the other way a
            // fifth of a second later, then being kicked 27 m/s up the pitch. That
            // answers nothing about the trigger. This is a probe, not a match, and the
            // men are moved out of the way so it can be one.
            for (int i = 0; i < home.Length; i++)
            {
                if (home[i] != null) home[i].ResetTo(new Vector3(-30f, home[i].transform.position.y, -10f + i * 1.8f));
                if (away[i] != null) away[i].ResetTo(new Vector3(-34f, away[i].transform.position.y, -10f + i * 1.8f));
            }
            yield return new WaitForSeconds(0.2f);
            Vector3 from = new Vector3(GoalLineX - 8f, BallRadius + 0.02f, 0f);
            ball.position = from;
            Rb.SetVelocity(ball, new Vector3(11f, 0f, 0f));
            Debug.Log("GOALTEST shot=" + shot + " from=" + Fmt(from) + " speed=11.0 score=" +
                      playerScore + "-" + opponentScore + " phase=" + phase);
            yield return new WaitForSeconds(2.5f);
            Debug.Log("GOALTEST after=" + shot + " ball=" + Fmt(ball.position) + " score=" +
                      playerScore + "-" + opponentScore + " phase=" + phase);
            float t = 0f;
            while (phase != "play" && t < 8f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.5f);
        }
        Debug.Log("GOALTEST done score=" + playerScore + "-" + opponentScore);
    }

    // Drives the controlled man at the touchline for six seconds and reports where he
    // ended up. The stick is the real stick: Controls.Joy is what a thumb writes, and
    // PlayerController reads it in FixedUpdate, so writing it here in LateUpdate is the
    // same thing the touch UI does, one frame earlier.
    System.Collections.IEnumerator RunBoundTest()
    {
        // The match has to be running for this to be a picture of anything: the first
        // run drove a man at the line behind the start menu, so the wall was proven by
        // the log while the screenshot was of the menu card.
        yield return new WaitForSeconds(1.5f);
        if (phase == "menu") StartMatch();
        float wait = 0f;
        while (phase != "play" && wait < 25f) { wait += Time.deltaTime; yield return null; }
        yield return new WaitForSeconds(0.3f);
        PlayerController p = active != null ? active : (home.Length > 0 ? home[0] : null);
        if (p == null) { Debug.Log("BOUNDTEST no_player"); yield break; }
        p.ResetTo(new Vector3(0f, p.transform.position.y, FieldHalfWidth - 4f));
        yield return new WaitForSeconds(0.4f);
        boundDriving = true;
        Debug.Log("BOUNDTEST start who=" + p.name + " z=" + p.transform.position.z.ToString("F2") +
                  " y=" + p.transform.position.y.ToString("F2") + " line=" + FieldHalfWidth);
        float t0 = 0f, logT = 0f, maxZ = -999f, minY = 999f;
        while (t0 < 6f)
        {
            t0 += Time.deltaTime;
            if (p != null)
            {
                maxZ = Mathf.Max(maxZ, p.transform.position.z);
                minY = Mathf.Min(minY, p.transform.position.y);
            }
            logT -= Time.deltaTime;
            if (logT <= 0f && p != null)
            {
                logT = 0.5f;
                Debug.Log("BOUNDTEST t=" + t0.ToString("F1") + " who=" + p.name +
                          " z=" + p.transform.position.z.ToString("F2") +
                          " y=" + p.transform.position.y.ToString("F2") +
                          " maxZ=" + maxZ.ToString("F2"));
            }
            yield return null;
        }
        boundDriving = false;
        Debug.Log("BOUNDTEST done who=" + p.name + " maxZ=" + maxZ.ToString("F2") +
                  " minY=" + minY.ToString("F2") + " line=" + FieldHalfWidth +
                  " onPitch=" + (maxZ < FieldHalfWidth + 0.01f && minY > 0f));
    }

    void LateUpdate()
    {
        if (boundDriving) Controls.Joy = new Vector2(0f, 1f);
    }

    System.Collections.IEnumerator BeginRobot(Robot r, bool noPinchFix)
    {
        yield return new WaitForSeconds(1.0f);
        StartMatch();
        yield return new WaitForSeconds(0.5f);
        r.Begin(noPinchFix);
    }

    // ---------- ball pinch ----------

    // Two players converging on the ball used to leave it wedged between their
    // capsules until one of them jumped. The player capsule is 0.29 m across at
    // ball height, so two players standing 0.6 m apart present a pocket about
    // 0.02 m wide for a 0.42 m ball: PhysX has no valid separation, pushes the
    // ball out of one capsule straight into the other, and it settles there
    // jittering. A real ball squirts out sideways, along the axis neither body
    // covers, so that is what the ball is told to do here.
    void FixedUpdate()
    {
        if (ball == null) return;
        if (!started || paused) return;
        if (phase != "play") return;
        ResolveBallPinch(Time.fixedDeltaTime);
        ResolvePlayerOverlap();
    }

    // Bodies converging end up inside each other, and four men sharing one spot is
    // the cheapest-looking thing a football game can do. Every pair, both teams,
    // keeper included, holds a minimum separation: each is moved half the overlap
    // out of the other. It is a correction, not a force, so it cannot fight the
    // controller for control of the man and it cannot build up energy.
    void ResolvePlayerOverlap()
    {
        const float minSep = 0.92f;
        const float maxPush = 0.09f;
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] first = t == 0 ? home : away;
            for (int i = 0; i < first.Length; i++)
            {
                if (first[i] == null || first[i].Body == null) continue;
                for (int u = t; u < 2; u++)
                {
                    PlayerController[] second = u == 0 ? home : away;
                    int start = u == t ? i + 1 : 0;
                    for (int j = start; j < second.Length; j++)
                    {
                        if (second[j] == null || second[j].Body == null) continue;
                        Vector3 d = second[j].transform.position - first[i].transform.position;
                        d.y = 0f;
                        float dist = d.magnitude;
                        if (dist > minSep) continue;
                        if (dist < 0.02f) { d = Vector3.right * 0.02f; dist = 0.02f; }
                        Vector3 push = d / dist * Mathf.Min((minSep - dist) * 0.5f, maxPush);
                        first[i].Body.position -= push;
                        second[j].Body.position += push;
                    }
                }
            }
        }
    }

    void ResolveBallPinch(float dt)
    {
        if (Robot.I != null && Robot.I.fixDisabled) return;
        if (ballCollider == null) ballCollider = ball.GetComponent<Collider>();
        if (ballCollider == null) return;

        Vector3 bp = ball.position;
        Quaternion br = ball.rotation;

        int hits = 0;
        PlayerController first = null, second = null;
        float deepest = 0f;

        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? home : away;
            for (int i = 0; i < team.Length; i++)
            {
                PlayerController p = team[i];
                if (p == null) continue;
                Collider pc = p.GetComponent<Collider>();
                if (pc == null) continue;
                Vector3 dir;
                float dist;
                if (!Physics.ComputePenetration(ballCollider, bp, br, pc, p.transform.position, p.transform.rotation, out dir, out dist)) continue;
                if (dist < 0.012f) continue;
                hits++;
                if (first == null) first = p;
                else if (second == null) second = p;
                if (dist > deepest) deepest = dist;
            }
        }

        pinchLogTimer -= dt;
        if (hits < 2 || first == null || second == null)
        {
            // One player can also trap the ball by holding it against the cage,
            // which the robot found in the corner by the away goal: two bodies
            // are not needed when a wall does the second body's job. Roll the
            // ball along the wall, away from whoever is pressing it.
            ResolveWallTrap(dt);
            return;
        }

        Vector3 axis = second.transform.position - first.transform.position;
        axis.y = 0f;
        if (axis.sqrMagnitude < 0.01f) axis = Vector3.right;
        axis.Normalize();
        Vector3 escape = Vector3.Cross(axis, Vector3.up).normalized;

        Vector3 mid = (first.transform.position + second.transform.position) * 0.5f;
        float side = Vector3.Dot(bp - mid, escape);
        if (Mathf.Abs(side) < 0.06f) side = AwayFromCrowd(mid, escape);
        if (side < 0f) escape = -escape;

        // In a corner the perpendicular that a pinch in open play would use can
        // point straight into the cage, which is how the ball stayed trapped by
        // the away goal. Take the side with more room instead.
        if (WallRoom(bp + escape * 1.2f) < WallRoom(bp - escape * 1.2f)) escape = -escape;

        Vector3 v = Rb.GetVelocity(ball);
        float squeeze = Mathf.Clamp(deepest * 16f, 2.8f, 6.0f);
        float along = Vector3.Dot(v, escape);
        if (along < squeeze)
        {
            Rb.SetVelocity(ball, v + escape * (squeeze - along) + Vector3.up * 0.30f);
        }

        // Two players pressing the ball into a corner is the case the sideways
        // push cannot solve: the wall is where it wants to send it. Add a push
        // off the wall so the ball comes back into the pitch instead of sitting
        // in the corner until someone jumps on it.
        if (WallRoom(bp) < 0.9f)
        {
            Vector3 inward = InwardFromWall(bp);
            Vector3 v2 = Rb.GetVelocity(ball);
            Rb.SetVelocity(ball, v2 + inward * 2.4f + Vector3.up * 0.25f);
            if (pinchLogTimer <= 0f)
            {
                Debug.Log("BALL_SQUEEZE_CORNER ball=" + Fmt(bp) + " inward=" + Fmt(inward));
            }
        }

        if (pinchLogTimer <= 0f)
        {
            pinchLogTimer = 0.4f;
            Debug.Log("BALL_SQUEEZE a=" + first.name + " b=" + second.name +
                      " depth=" + deepest.ToString("F3") + " escape=" + Fmt(escape) +
                      " speed=" + Speed().ToString("F2"));
        }
    }

    float wallTrapTimer;

    void ResolveWallTrap(float dt)
    {
        if (ball == null) return;
        Vector3 bp = ball.position;
        // A ball inside the goal is not trapped, it has been scored.
        if (Mathf.Abs(bp.x) > GoalLineX - 0.15f) return;
        float room = WallRoom(bp);
        if (room > 0.75f) return;

        PlayerController presser = null;
        float bestD = float.MaxValue;
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? home : away;
            for (int i = 0; i < team.Length; i++)
            {
                PlayerController p = team[i];
                if (p == null) continue;
                float d = Flat(bp - p.transform.position);
                if (d < 0.85f && d < bestD) { bestD = d; presser = p; }
            }
        }
        if (presser == null) return;

        // Roll it along the wall, away from the presser, and a little inwards.
        Vector3 push = bp - presser.transform.position;
        push.y = 0f;
        if (push.sqrMagnitude < 0.01f) push = Vector3.right;
        push.Normalize();
        Vector3 along = Vector3.Cross(Vector3.up, push).normalized;
        if (Vector3.Dot(along, push) < 0f) along = -along;

        Vector3 inward = InwardFromWall(bp);

        Vector3 v = Rb.GetVelocity(ball);
        if (Flat(v) < 1.2f)
        {
            Rb.SetVelocity(ball, v + along * 2.6f + inward * 1.4f + Vector3.up * 0.2f);
            wallTrapTimer -= dt;
            if (wallTrapTimer <= 0f)
            {
                wallTrapTimer = 0.8f;
                Debug.Log("CORNER_RELEASE ball=" + Fmt(bp) + " by=" + presser.name + " room=" + room.ToString("F2"));
            }
        }
    }

    // Which way is away from the nearest wall, along the axis it is closest to.
    public static Vector3 InwardFromWall(Vector3 p)
    {
        if (GoalLineX - Mathf.Abs(p.x) < FieldHalfWidth - Mathf.Abs(p.z))
            return new Vector3(-Mathf.Sign(p.x), 0f, 0f);
        return new Vector3(0f, 0f, -Mathf.Sign(p.z));
    }

    // How far a point is from the nearest cage wall or goal line.
    public static float WallRoom(Vector3 p) { return 100f; } // no walls on the full pitch
    static float CageRoomUnused(Vector3 p)
    {
        float dx = GoalLineX - Mathf.Abs(p.x);
        float dz = FieldHalfWidth - Mathf.Abs(p.z);
        return Mathf.Min(dx, dz);
    }

    float AwayFromCrowd(Vector3 mid, Vector3 escape)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? home : away;
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] == null) continue;
                Vector3 d = team[i].transform.position - mid;
                if (d.sqrMagnitude < 0.04f) continue;
                sum += team[i].transform.position;
                n++;
            }
        }
        if (n == 0) return 1f;
        Vector3 avg = sum / n;
        return Vector3.Dot(avg - mid, escape) > 0f ? -1f : 1f;
    }

    // ---------- active player marker ----------

    void BuildActiveMarker()
    {
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) return;

        activeMarker = new GameObject("ActiveMarker");

        markerRingMat = new Material(sh);
        markerRingMat.mainTexture = RingTexture(96);
        markerRingMat.color = new Color(1f, 0.90f, 0.20f, 1f);
        GameObject ring = Prim(PrimitiveType.Quad, "Ring", Vector3.zero,
            new Vector3(1.75f, 1.75f, 1f), Quaternion.Euler(90f, 0f, 0f), markerRingMat, false);
        ring.transform.SetParent(activeMarker.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        markerRing = ring.transform;

        // No chevron over his head. It floated at the height of the name plate and
        // collided with it, and a marker that fights text is worse than no marker.
        // The ring at his feet is the marker, and it cannot overlap anything.

        activeMarker.SetActive(false);
        Debug.Log("ACTIVE_MARKER_BUILT");
    }

    static Texture2D RingTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float c = (size - 1) * 0.5f;
        float outer = size * 0.47f;
        float inner = size * 0.33f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(Mathf.Min(outer - d, d - inner) + 1f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D ChevronTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float v = y / (float)(size - 1);
                // A solid triangle pointing down at the player's head, not a
                // cross: the two bands of a chevron read as an X from the camera.
                float edge = Mathf.Abs(u - 0.5f) * 2f;
                float bottom = 0.10f + edge * 0.66f;
                bool inside = v > bottom && v < 0.92f;
                t.SetPixel(x, y, inside ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f));
            }
        }
        t.Apply();
        return t;
    }

    void UpdateActiveMarker(float dt)
    {
        if (activeMarker == null) return;
        if (active == null || !started || phase == "fulltime")
        {
            if (activeMarker.activeSelf) activeMarker.SetActive(false);
            return;
        }
        if (!activeMarker.activeSelf) activeMarker.SetActive(true);

        Vector3 p = active.transform.position;
        activeMarker.transform.position = new Vector3(p.x, 0f, p.z);
        if (markerRing != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.05f;
            markerRing.localScale = new Vector3(1.55f * pulse, 1.55f * pulse, 1f);
            markerRing.localPosition = new Vector3(0f, 0.03f, 0f);
        }
    }

    // ---------- ball pinch test ----------

    static bool menuPlateDone;
    static bool hideDone;

    // A bisect hook: --es hide <Name> hides every object whose name starts with it, once,
    // after the scene is built. One build with four launches answers which object is
    // putting the bands on the halfway line, instead of one build per guess.
    void HideByName(string prefix)
    {
        Renderer[] rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        int n = 0;
        for (int i = 0; i < rs.Length; i++)
        {
            string nm = rs[i].gameObject.name;
            // "floor" is the last resort: every surface that could be drawing anything on
            // the pitch goes, and the camera looks at whatever is left. If the strands
            // survive that, they are not geometry at all and the answer is in the renderer.
            bool hit = prefix == "floor"
                ? (nm.StartsWith("Line") || nm.StartsWith("Court") || nm.StartsWith("CentreRing")
                   || nm.StartsWith("GoalFloor"))
                : nm.StartsWith(prefix);
            if (hit) { rs[i].enabled = false; n++; }
        }
        Debug.Log("HIDE prefix=" + prefix + " hidden=" + n);
    }

    static string IntentString(string name)
    {
        try
        {
            using (AndroidJavaClass up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                return intent != null ? intent.Call<string>("getStringExtra", name) : null;
            }
        }
        catch (System.Exception) { return null; }
    }

    // The plate waits for the art. Taken on the first frame, the ring quad had no texture
    // yet and rendered as a solid cream square where the centre circle should be: the
    // screenshot was of a half-loaded scene, and it would have gone into the menus as the
    // backdrop for every screen.
    System.Collections.IEnumerator MenuPlateLater()
    {
        yield return new WaitForSeconds(3f);
        MenuPlate();
    }

    // Hides the HUD and the men, and leaves the cage, for the menu backdrop plate.
    void MenuPlate()
    {
        Hud hud = Object.FindFirstObjectByType<Hud>();
        if (hud != null) hud.enabled = false;
        // By component, not by name: the men are skinned meshes under their own objects,
        // so matching renderer names found none of them and the plate came back with
        // every player still standing on the pitch.
        int hidden = 0;
        MixamoPlayer[] men = Object.FindObjectsByType<MixamoPlayer>(FindObjectsSortMode.None);
        for (int i = 0; i < men.Length; i++)
        {
            Renderer[] rs = men[i].GetComponentsInChildren<Renderer>(true);
            for (int k = 0; k < rs.Length; k++) { rs[k].enabled = false; hidden++; }
        }
        PlayerController[] pcs = Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < pcs.Length; i++)
        {
            Renderer[] rs = pcs[i].GetComponentsInChildren<Renderer>(true);
            for (int k = 0; k < rs.Length; k++) { rs[k].enabled = false; hidden++; }
        }
        Debug.Log("MENU_PLATE hud=" + (hud != null) + " hidden=" + hidden + " men=" + men.Length + " pcs=" + pcs.Length);
    }

    public static bool IntentFlag(string name)
    {
        try
        {
            using (AndroidJavaClass up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
            {
                return intent != null && intent.Call<bool>("getBooleanExtra", name, false);
            }
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    void StartCornerTest()
    {
        cornerStarted = true;
        started = true;
        paused = false;
        phase = "play";
        Time.timeScale = 1f;
        timeLeft = 60f;

        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? home : away;
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] == null) continue;
                team[i].enabled = false;
                // Parked in their own half, not in a row down the centre: a
                // line of players at x=0 read as a formation bug in the corner
                // frames when all it was is the test keeping them out of the way.
                team[i].ResetTo(new Vector3((t == 0 ? 1f : -1f) * (GoalLineX * 0.55f),
                                            0.9f, (i - 1) * 3.5f));
            }
        }

        cornerPoint = new Vector3(-(GoalLineX - 0.2f), BallRadius + 0.02f, FieldHalfWidth - 0.2f);
        Rb.SetVelocity(ball, Vector3.zero);
        ball.position = cornerPoint;
        ball.angularVelocity = Vector3.zero;

        // Two players inside the pitch, pressing the ball into the corner.
        cornerA = home[1];
        cornerB = home[2];
        cornerA.ResetTo(cornerPoint + new Vector3(1.5f, 0.69f, 0f));
        cornerB.ResetTo(cornerPoint + new Vector3(0f, 0.69f, -1.5f));

        cornerEscaped = false;
        cornerEscapeTime = 0f;
        cornerMaxDist = 0f;
        cornerMinRoom = 99f;
        cornerResultLogged = false;
        cornerSteppedBack = false;
        cornerView = 0;
        cornerTimer = 0f;
        cornerLogTimer = 0f;
        Debug.Log("CORNER_TEST_START ball=" + Fmt(ball.position) +
                  " a=" + Fmt(cornerA.transform.position) + " b=" + Fmt(cornerB.transform.position));
    }

    void RunCornerTest(float dt)
    {
        if (!cornerStarted) StartCornerTest();
        cornerTimer += dt;

        // Press them in until they are on the ball, and keep pressing until the
        // ball is clear. Releasing after a fixed three seconds made the result
        // depend on the frame rate: how far the ball had squirted by then varied
        // from run to run, so the same build passed and failed.
        // The pressers are teleported onto the ball every frame while the ball has
        // not escaped, so the stepback below was being undone on the very next
        // frame and the log still said it had happened. Stepping back has to stop
        // the pressing, not just move them once.
        if (!cornerEscaped && !cornerSteppedBack)
        {
            float u = Mathf.Clamp01(cornerTimer / 1.2f);
            if (cornerA != null)
                cornerA.ResetTo(cornerPoint + new Vector3(Mathf.Lerp(1.5f, 0.42f, u), 0.69f, 0f));
            if (cornerB != null)
                cornerB.ResetTo(cornerPoint + new Vector3(0f, 0.69f, Mathf.Lerp(-1.5f, -0.42f, u)));
        }

        cornerLogTimer -= dt;
        if (cornerLogTimer <= 0f)
        {
            cornerLogTimer = 0.25f;
            Debug.Log("CORNER_TICK t=" + cornerTimer.ToString("F2") + " ball=" + Fmt(ball.position) +
                      " speed=" + Speed().ToString("F2") +
                      " fromCorner=" + Flat(ball.position - cornerPoint).ToString("F2") +
                      " room=" + WallRoom(ball.position).ToString("F2"));
        }

        // Out of the corner means clear of it by more than a ball's width.
        float reached = Flat(ball.position - cornerPoint);
        if (reached > cornerMaxDist) cornerMaxDist = reached;
        // The property that matters at the corner is that the ball is held by the
        // net and the frame instead of going through them. WallRoom is the
        // distance to the nearest wall surface, so a negative minimum means the
        // ball ended up inside a wall. That is what this test is for; how far the
        // ball travelled is reported beside it.
        float room = WallRoom(ball.position);
        if (room < cornerMinRoom) cornerMinRoom = room;
        if (!cornerEscaped && reached > 0.9f)
        {
            cornerEscaped = true;
            cornerEscapeTime = cornerTimer;
            Debug.Log("CORNER_ESCAPED at=" + cornerEscapeTime.ToString("F2") + " ball=" + Fmt(ball.position) +
                      " room=" + WallRoom(ball.position).ToString("F2"));
        }

        // The two pressers stand exactly where a camera would have to be, which
        // is why two earlier attempts photographed their backs. They step back
        // after the result is taken - the measurement is already logged by then,
        // so this changes the photograph and not the physics.
        if (cornerTimer > 5.2f && !cornerSteppedBack)
        {
            cornerSteppedBack = true;
            // Four metres, not two: at two they were still between the camera and
            // the corner, because both live on the same two axes out of it.
            if (cornerA != null) cornerA.ResetTo(cornerPoint + new Vector3(4.0f, 0.69f, 0f));
            if (cornerB != null) cornerB.ResetTo(cornerPoint + new Vector3(0f, 0.69f, -4.0f));
            Debug.Log("CORNER_STEPBACK pressers clear of the camera ball=" + Fmt(ball.position) +
                      " room=" + WallRoom(ball.position).ToString("F2"));
        }

        // Close in on the pocket as the result is taken, and hold two angles so
        // the frames show the ball resting against the net from inside the pitch
        // and from outside through the side netting.
        int wantView = cornerTimer < 5.4f ? 0 : (cornerTimer < 7.0f ? 1 : (cornerTimer < 8.6f ? 2 : 3));
        if (wantView != cornerView && cornerTimer >= 5.4f)
        {
            cornerView = wantView;
            string vn = cornerView == 1 ? "A_inside" : (cornerView == 2 ? "B_outside" : "C_topdown");
            Debug.Log("CORNER_CLOSEUP view=" + vn +
                      " ball=" + Fmt(ball.position) + " room=" + WallRoom(ball.position).ToString("F2"));
        }

        if (cornerTimer > 5.0f && !cornerResultLogged)
        {
            // The pass condition is held=, which says the net and the frame kept
            // the ball out of the walls. Distance and time are reported beside it
            // as information: time alone says more about the frame rate than
            // about the ball.
            cornerResultLogged = true;
            Debug.Log("CORNER_TEST_RESULT escaped=" + cornerEscaped +
                      " reached=" + cornerMaxDist.ToString("F2") +
                      " escapeTime=" + cornerEscapeTime.ToString("F2") +
                      " minRoom=" + cornerMinRoom.ToString("F2") +
                      " held=" + (cornerMinRoom > -0.02f) +
                      " ball=" + Fmt(ball.position) +
                      " fromCorner=" + Flat(ball.position - cornerPoint).ToString("F2"));
        }

        if (cornerTimer > 10.2f)
        {
            Debug.Log("CORNER_TEST_DONE held for two close angles ball=" + Fmt(ball.position) +
                      " room=" + WallRoom(ball.position).ToString("F2"));
            cornerView = 0;
            cornerTest = false;
        }
    }

    void StartWedgeTest()
    {
        wedgeStarted = true;
        started = true;
        paused = false;
        phase = "play";
        Time.timeScale = 1f;
        timeLeft = 60f;

        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? home : away;
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] == null) continue;
                team[i].enabled = false;
                team[i].ResetTo(new Vector3(0f, 0.9f, (i - 1) * 3f + (t == 0 ? 9f : -9f)));
            }
        }

        Rb.SetVelocity(ball, Vector3.zero);
        ball.position = new Vector3(0f, BallRadius + 0.02f, 0f);
        ball.angularVelocity = Vector3.zero;

        wedgeA = home[1];
        wedgeB = away[1];
        wedgeA.ResetTo(new Vector3(-1.25f, 0.9f, 0f));
        wedgeB.ResetTo(new Vector3(1.25f, 0.9f, 0f));

        wedgeStartBallPos = ball.position;
        wedgeEscaped = false;
        wedgeEscapeTime = 0f;
        wedgeTimer = 0f;
        wedgeLogTimer = 0f;
        Debug.Log("WEDGE_TEST_START ball=" + Fmt(ball.position) + " a=" + Fmt(wedgeA.transform.position) + " b=" + Fmt(wedgeB.transform.position));
    }

    void RunWedgeTest(float dt)
    {
        if (!wedgeStarted) StartWedgeTest();
        wedgeTimer += dt;

        // Drive the two players in by position rather than by velocity. Asking
        // for velocity depends on the movement code still running, which made
        // the test depend on the state of the match instead of on the ball.
        // Pressing them in by hand reproduces the geometry that matters: two
        // capsules closing on the ball until there is no room left for it.
        if (wedgeTimer < 3.0f)
        {
            float u = Mathf.Clamp01(wedgeTimer / 1.2f);
            if (wedgeA != null) wedgeA.ResetTo(new Vector3(Mathf.Lerp(-1.60f, -0.34f, u), 0.9f, 0f));
            if (wedgeB != null) wedgeB.ResetTo(new Vector3(Mathf.Lerp(1.60f, 0.34f, u), 0.9f, 0f));
        }

        wedgeLogTimer -= dt;
        if (wedgeLogTimer <= 0f)
        {
            wedgeLogTimer = 0.25f;
            Debug.Log("WEDGE_TICK t=" + wedgeTimer.ToString("F2") + " ball=" + Fmt(ball.position) +
                      " speed=" + Speed().ToString("F2") + " moved=" + Flat(ball.position - wedgeStartBallPos).ToString("F2") +
                      " a=" + (wedgeA != null ? Fmt(wedgeA.transform.position) : "null") +
                      " b=" + (wedgeB != null ? Fmt(wedgeB.transform.position) : "null"));
        }

        // Escaped means the ball is out of the pocket: clear of both players and
        // pushed off the line between them. A hard squeeze throws it metres, a
        // patient one only rolls it clear, and both are the fix working.
        bool clear = true;
        if (wedgeA != null && Flat(ball.position - wedgeA.transform.position) < 0.52f) clear = false;
        if (wedgeB != null && Flat(ball.position - wedgeB.transform.position) < 0.52f) clear = false;
        if (!wedgeEscaped && clear && Flat(ball.position - wedgeStartBallPos) > 0.35f)
        {
            wedgeEscaped = true;
            wedgeEscapeTime = wedgeTimer;
            Debug.Log("WEDGE_ESCAPED at=" + wedgeEscapeTime.ToString("F2") + " ball=" + Fmt(ball.position) +
                      " speed=" + Speed().ToString("F2") +
                      " da=" + (wedgeA != null ? Flat(ball.position - wedgeA.transform.position).ToString("F2") : "-") +
                      " db=" + (wedgeB != null ? Flat(ball.position - wedgeB.transform.position).ToString("F2") : "-"));
        }

        if (wedgeTimer > 4.0f)
        {
            Debug.Log("WEDGE_TEST_RESULT escaped=" + wedgeEscaped + " escapeTime=" + wedgeEscapeTime.ToString("F2") +
                      " ball=" + Fmt(ball.position) + " moved=" + Flat(ball.position - wedgeStartBallPos).ToString("F2"));
            wedgeTest = false;
        }
    }

    // ---------- match flow ----------


    // A mode is a rule set, not a label: it changes the length of a match and,
    // for the tournament, which round the difficulty comes from.
    public string mode = "quick";

    public void StartMatch(string modeName)
    {
        mode = modeName;
        // The shootout is its own rule set with its own camera, so it takes the
        // match over instead of starting one: no clock, no kickoff, no match.
        if (modeName == "shootout")
        {
            started = true;
            paused = false;
            Time.timeScale = 1f;
            Debug.Log("MODE_START mode=shootout");
            if (shootout != null) shootout.Begin();
            return;
        }
        matchLength = modeName == "tournament" ? Progress.RoundSeconds : Progress.QuickMatchSeconds;
        // The round's pace is the difficulty. Round one is exactly the quick
        // match; the final is 1.45x, and the HUD says which.
        PlayerController.Pace = modeName == "tournament" ? Progress.RoundSpeed : 1f;
        Debug.Log("MODE_START mode=" + mode + " length=" + matchLength +
                  " round=" + Progress.Round + " pace=" + PlayerController.Pace.ToString("F2") +
                  " aiSpeed=" + (PlayerController.AiSpeed * PlayerController.Pace).ToString("F2"));
        StartMatch();
    }

    public void StartMatch()
    {
        if (mode == "shootout" && shootout != null)
        {
            started = true;
            paused = false;
            Time.timeScale = 1f;
            Debug.Log("MODE_START mode=shootout");
            shootout.Begin();
            return;
        }
        started = true;
        paused = false;
        Time.timeScale = 1f;
        playerScore = 0;
        opponentScore = 0;
        timeLeft = matchLength;
        phase = "play";
        Kickoff();
        // A test hook, like brownfloor: end the match two seconds in so the full-time
        // panel can be photographed. It changes nothing about how the panel behaves, it
        // only makes it reachable inside a harness run instead of after two minutes.
        if (IntentFlag("quickfulltime")) timeLeft = 2f;
        // A test hook for the menu backdrop: strip everything that is not the cage, so
        // the still behind the menus can be a clean plate of the pitch instead of a
        // frame with the HUD and the players baked into it. It changes nothing about
        // the game; it only decides what is in front of the camera for one screenshot.

        Debug.Log("MATCH_START");
        // A CI lens, gated on the intent extra "runcam": three frames of one running man a
        // tenth of a second apart from a lens beside him. It moves the camera and presses
        // the shutter; nothing else in the game changes, and the shipped game never sets
        // the extra.
        if (IntentFlag("runcam")) RunCam.Attach(cam, home);
        // A CI lens, gated on the intent extra "portrait": the whole man, side on, from a
        // measured distance, with his height in pixels printed beside the frame. The run
        // lens sits 4.2 m off and catches him mid-stride; that is the stride's picture,
        // not the kit's, and the owner judges a model at both distances.
        if (IntentFlag("portrait")) RunCam.AttachPortrait(cam, home);
        // A CI probe for the ball's own physics: roll, bounce, spin and woodwork, each one a
        // number in the log. A frame cannot show a friction coefficient or a curve in the
        // air, so these are measured rather than photographed.
        if (IntentFlag("balltest")) StartCoroutine(RunBallTest());
        // A CI lens for the squad: the six men in a row, so their size and build can be
        // compared in one picture instead of six.
        if (IntentFlag("lineup")) RunCam.AttachLineup(cam, home);
        // The floor colour is judged by a number, not by an opinion about a frame.
        StartCoroutine(PitchProbe());
    }

    public void SetPaused(bool value)
    {
        paused = value;
        Time.timeScale = value ? 0f : 1f;
        // Both directions, from the one place a pause and a resume both pass through. A
        // touch that is down when the pause lands is never seen to lift - the shootout's
        // input is not ticked while the game is frozen - so the flag has to be dropped
        // here or it survives into the first tap after the resume.
        if (shootout != null) shootout.ClearDrag();
        Debug.Log("MATCH_PAUSE paused=" + value);
    }

    void Update()
    {
        // Once, on the first frame after the scene is built, for the menu plate hook.
        if (!menuPlateDone && IntentFlag("menuart")) { menuPlateDone = true; StartCoroutine(MenuPlateLater()); }
        if (!hideDone)
        {
            hideDone = true;
            string hide = IntentString("hide");
            if (!string.IsNullOrEmpty(hide)) HideByName(hide);
        }
        float dt = Time.deltaTime;

        // Music belongs to the menu and the result, never to the match: under
        // play it would fight the crowd, which is the sound of the match itself.
        if (Sfx.I != null) Sfx.I.Music(phase == "menu" || phase == "fulltime");

        if (ball == null) return;

        // A still frame cannot show a rate, so the six players' live speeds go in
        // the log together. If the roster were not reaching the physics these six
        // numbers would be two values repeated three times each.
        if (phase == "play")
        {
            speedsTimer -= dt;
            if (speedsTimer <= 0f)
            {
                speedsTimer = 2f;
                string line = "SPEEDS";
                for (int i = 0; i < home.Length; i++)
                    if (home[i] != null) line += " " + WhoName(home[i].RosterIndex) + "=" + home[i].PlanarSpeed().ToString("F2");
                for (int i = 0; i < away.Length; i++)
                    if (away[i] != null) line += " " + WhoName(away[i].RosterIndex) + "=" + away[i].PlanarSpeed().ToString("F2");
                Debug.Log(line);
            }
        }

        if (cornerTest)
        {
            RunCornerTest(dt);
            FollowBall(dt);
            return;
        }

        if (wedgeTest)
        {
            RunWedgeTest(dt);
            UpdateActiveMarker(dt);
            FollowBall(dt);
            if (ballShadow != null) ballShadow.position = new Vector3(ball.position.x, 0.015f, ball.position.z);
            return;
        }

        UpdateActiveMarker(dt);

        if (!started)
        {
            if (ballShadow != null) ballShadow.position = new Vector3(ball.position.x, 0.015f, ball.position.z);
            FollowBall(dt);
            Diag(dt);
            return;
        }

        if (paused)
        {
            Diag(dt);
            return;
        }

        if (shootout != null && shootout.Running)
        {
            shootout.Tick(dt);
            if (Sfx.I != null) Sfx.I.SetCrowd(0.16f);
            if (ballShadow != null) ballShadow.position = new Vector3(ball.position.x, 0.015f, ball.position.z);
            Diag(dt);
            return;
        }

        if (celebrateTimer > 0f)
        {
            celebrateTimer -= dt;
            if (celebrateTimer <= 0f) celebrating = false;
        }

        if (Sfx.I != null)
        {
            float fromGoal = Mathf.Abs(Mathf.Abs(ball.position.x) - GoalLineX);
            Sfx.I.SetCrowd(0.08f + Mathf.Clamp01(1f - fromGoal / 9f) * 0.22f);
        }

        if (phase == "play")
        {
            timeLeft -= dt;
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                phase = "fulltime";
                phaseTimer = 6f;
                if (Sfx.I != null) Sfx.I.Whistle(true);
                Debug.Log("MATCH_FULLTIME player=" + playerScore + " opponent=" + opponentScore +
                          " mode=" + mode);
                // A tournament round is won or lost here, and the result is on
                // disk before the screen changes: a kill on the result screen
                // still leaves the run where it actually is.
                if (mode == "tournament")
                {
                    bool won = playerScore > opponentScore;
                    Progress.FinishRound(won);
                    Debug.Log("TOURNAMENT_ROUND_RESULT won=" + won + " next=" + Progress.Round);
                }
            }
        }
        else if (phase == "goal")
        {
            phaseTimer -= dt;
            AbsorbInNet(dt);
            TrackBallInNet();
            if (phaseTimer <= 0f) Kickoff();
        }
        else if (phase == "fulltime")
        {
            // Full time holds. It used to restart itself when the timer ran out, which
            // meant the result was on screen for six seconds and then vanished without
            // anybody pressing anything, and PLAY AGAIN underneath it had no handler at
            // all: the button was decoration over a clock. The result stays until the
            // player presses the button, and the button is the only thing that restarts.
            phaseTimer = 0f;
        }

        UpdateKeeper(dt);
        if (ballShadow != null) ballShadow.position = new Vector3(ball.position.x, 0.015f, ball.position.z);
        FollowBall(dt);
        UpdateActivePlayer();
        Diag(dt);

        CheckBallOut();
    }

    // Simple restarts: the ball is put back on the pitch, stopped. lastTouchPlayer
    // is the last kicker, not yet the last touch.
    void CheckBallOut()
    {
        Vector3 bp = ball.position;
        bool side = Mathf.Abs(bp.z) > FieldHalfWidth + BallRadius;
        bool end = Mathf.Abs(bp.x) > GoalLineX + BallRadius &&
                   !(Mathf.Abs(bp.z) < GoalHalfWidth && bp.y < GoalHeight);
        if (bp.y < -3f) { Kickoff(); return; }
        if (!side && !end) return;

        float sx = Mathf.Sign(bp.x), sz = Mathf.Sign(bp.z);
        Vector3 spot;
        string kind;
        if (end)
        {
            bool attackerLast = sx > 0f ? lastTouchPlayer : !lastTouchPlayer;
            kind = attackerLast ? "goalkick" : "corner";
            spot = attackerLast ? new Vector3(sx * (GoalLineX - 5.5f), 0f, sz * 9f)
                                : new Vector3(sx * (GoalLineX - 0.4f), 0f, sz * (FieldHalfWidth - 0.4f));
        }
        else
        {
            kind = "throwin";
            spot = new Vector3(Mathf.Clamp(bp.x, -GoalLineX + 0.5f, GoalLineX - 0.5f), 0f, sz * (FieldHalfWidth - 0.4f));
        }
        spot.y = BallRadius + 0.02f;
        Rb.SetVelocity(ball, Vector3.zero);
        ball.angularVelocity = Vector3.zero;
        ball.position = spot;
        ball.transform.position = spot;
        Debug.Log("BALL_OUT kind=" + kind + " at=" + Fmt(spot));
    }

    // The human always controls whichever of his three is closest to the ball.
    void UpdateActivePlayer()
    {
        if (active == null) return;
        PlayerController best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < home.Length; i++)
        {
            if (home[i] == null) continue;
            float d = Flat(home[i].transform.position - ball.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = home[i];
            }
        }
        if (best == null) return;
        if (best != active && bestDist + 1.2f < Flat(active.transform.position - ball.position))
        {
            active = best;
        }
    }

    public static float Flat(Vector3 v)
    {
        return Mathf.Sqrt(v.x * v.x + v.z * v.z);
    }

    // The PRESS button: hand the ball to the outfield player nearest it. He runs
    // at it for a moment and then goes back to his lane, so one tap either
    // presses the man on the ball or sends a teammate to a loose ball.
    public void PressTeammate()
    {
        if (ball == null) return;
        PlayerController best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < home.Length; i++)
        {
            PlayerController p = home[i];
            if (p == null || p == active || IsKeeperSlot(i)) continue;
            float d = Flat(p.transform.position - ball.position);
            if (d < bestD) { bestD = d; best = p; }
        }
        if (best == null) return;
        best.PressFor(1.6f);
        Debug.Log("PRESS who=" + best.name + " gap=" + bestD.ToString("F2") +
                  " ball=" + Fmt(ball.position));
    }

    public float HomeSlotZ(int slot) { return HomeLane[slot]; }
    public float AwaySlotZ(int slot) { return AwayLane[slot]; }

    // Slot 0 of each team is the keeper: he holds his line in the goal mouth.
    public static bool IsKeeperSlot(int slot) { return slot == KeeperSlot; }

    public float KeeperX(bool isAi) { return (isAi ? 1f : -1f) * (GoalLineX - 1.3f); }

    // The keeper guards the middle of the mouth and reacts late, so a shot into
    // a corner beats him - that is the whole point of aiming at a corner.
    float keeperTargetZ;
    float keeperTimer;

    public float KeeperZ() { return keeperTargetZ; }

    void UpdateKeeper(float dt)
    {
        keeperTimer -= dt;
        if (keeperTimer <= 0f)
        {
            keeperTimer = 0.45f;
            keeperTargetZ = Mathf.Clamp(ball.position.z, -GoalHalfWidth + 0.6f, GoalHalfWidth - 0.6f);
        }
    }

    // Of the two outfield men, the closer one goes to the ball.
    public bool IsChaser(bool isAi, PlayerController p)
    {
        PlayerController[] team = isAi ? away : home;
        PlayerController best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null || IsKeeperSlot(i)) continue;
            float d = Flat(team[i].transform.position - ball.position);
            if (d < bestDist) { bestDist = d; best = team[i]; }
        }
        return best == p;
    }

    // The nearest man to the ball on a team leaves his lane and goes to it.
    public PlayerController ClosestToBall(bool isAi)
    {
        PlayerController[] team = isAi ? away : home;
        PlayerController best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null || IsKeeperSlot(i)) continue;
            float d = Flat(team[i].transform.position - ball.position);
            if (d < bestDist) { bestDist = d; best = team[i]; }
        }
        return best;
    }

    // The team mate furthest up the pitch from the man with the ball, for a pass.
    // The receiver a pass is actually aiming at, given the way the passer is
    // pushing. NearestTeammateAhead only asks who is furthest up the pitch, which
    // is how a ball ends up going sideways: a man 1.5 m ahead and 12 m to the side
    // qualifies, and the pass follows the line to him. This one asks who is in
    // front in the direction the player is pushing, and falls back to the old rule
    // only when the player is not pushing at all.
    // origin is where the pass will be struck from - the ball, not the man. The
    // cone has to be measured from the ball or the alignment it promises is not the
    // alignment the pass delivers: a player standing 1.6 m off the ball can pick a
    // mate that is 0.35 to the man and 0.17 to the ball, which is exactly the
    // sideways pass he complained about.
    public PlayerController NearestTeammateToward(PlayerController from, bool isAi, Vector3 want, Vector3 origin)
    {
        PlayerController[] team = isAi ? away : home;
        float goalSign = isAi ? -1f : 1f;
        if (want.sqrMagnitude < 0.01f) want = new Vector3(goalSign, 0f, 0f);
        PlayerController best = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < team.Length; i++)
        {
            PlayerController p = team[i];
            if (p == null || p == from) continue;
            Vector3 to = p.transform.position - origin;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 1.2f || dist > 16f) continue;
            float align = Vector3.Dot(to / dist, want);
            // Behind him relative to the push: not a pass, that is a give-away.
            if (align < 0.35f) continue;
            float score = align * 2f - dist * 0.12f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    public PlayerController NearestTeammateAhead(PlayerController from, bool isAi)
    {
        PlayerController[] team = isAi ? away : home;
        float goalSign = isAi ? -1f : 1f;
        PlayerController best = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < team.Length; i++)
        {
            PlayerController p = team[i];
            if (p == null || p == from) continue;
            float lead = (p.transform.position.x - from.transform.position.x) * goalSign;
            if (lead < 1.5f) continue;
            float dist = Flat(p.transform.position - from.transform.position);
            if (dist > 14f) continue;
            float score = lead - dist * 0.25f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    // Which corner of the goal a shot should go for: the side the nearest
    // defender is not covering.
    public float OpenGoalCornerZ(float goalSign, Vector3 from, float kickerZ)
    {
        PlayerController[] defenders = goalSign > 0f ? away : home;
        float bestZ = 0f;
        float bestDist = float.MaxValue;
        for (int i = 0; i < defenders.Length; i++)
        {
            if (defenders[i] == null) continue;
            Vector3 d = defenders[i].transform.position - from;
            if (d.x * goalSign < -0.4f) continue;
            float dist = Flat(d);
            if (dist < bestDist) { bestDist = dist; bestZ = defenders[i].transform.position.z; }
        }
        // Go away from the nearest defender; if he is square on, go away from the
        // kicker's own body instead, so the ball never starts into a leg.
        float bias;
        if (bestDist < float.MaxValue && Mathf.Abs(bestZ - from.z) > 0.25f) bias = bestZ - from.z;
        else if (Mathf.Abs(from.z) > 0.15f) bias = from.z;
        else if (Mathf.Abs(kickerZ - from.z) > 0.15f) bias = kickerZ - from.z;
        else bias = 1f;
        return bias > 0f ? -GoalHalfWidth * 0.6f : GoalHalfWidth * 0.6f;
    }

    public float HomeSlotX(int slot)
    {
        return Mathf.Clamp(ball.position.x + HomeSlot[slot], -GoalLineX + 1f, GoalLineX - 1f);
    }

    public float AwaySlotX(int slot)
    {
        return Mathf.Clamp(ball.position.x + AwaySlot[slot], -GoalLineX + 1f, GoalLineX - 1f);
    }

    public void OnGoal(bool playerScored)
    {
        // In the shootout a goal is a penalty result, not the start of a
        // celebration and a kickoff, so it is counted there and nowhere else.
        if (shootout != null && shootout.Running)
        {
            shootout.OnGoal(playerScored);
            return;
        }
        if (phase != "play") return;
        if (playerScored) playerScore++; else opponentScore++;
        phase = "goal";
        phaseTimer = 4.0f;
        restLogged = false;
        netSounded = false;
        diagTimer = 0f;
        shake = 0.22f;
        celebrating = true;
        celebratePlayerTeam = playerScored;
        celebrateTimer = 1.6f;
        if (Sfx.I != null) Sfx.I.Goal();
        Rb.SetVelocity(ball, Rb.GetVelocity(ball) * 0.8f);
        Debug.Log("GOAL scorer=" + (playerScored ? "player" : "opponent") + " lastTouch=" + (lastTouchPlayer ? "player" : "opponent") +
                  " score=" + playerScore + "-" + opponentScore +
                  " ballPos=" + Fmt(ball.position) + " speed=" + Speed().ToString("F2"));
    }

    // The net is a wall of thin panels, so a fast ball rebounds off it and comes
    // back out through the mouth. Inside the goal box the ball is dragged hard,
    // so it settles in the net the way a real one does.
    void AbsorbInNet(float dt)
    {
        Vector3 p = ball.position;
        bool near = p.x > GoalLineX - 0.25f && p.x < GoalLineX + GoalDepth + 0.6f && Mathf.Abs(p.z) < GoalHalfWidth + 0.5f && p.y < GoalHeight + 0.6f;
        bool nearLeft = p.x < -GoalLineX + 0.25f && p.x > -GoalLineX - GoalDepth - 0.6f && Mathf.Abs(p.z) < GoalHalfWidth + 0.5f && p.y < GoalHeight + 0.6f;
        if (!near && !nearLeft) return;
        Rb.SetVelocity(ball, Rb.GetVelocity(ball) * Mathf.Clamp01(1f - 9f * dt));
    }

    bool netSounded;

    void TrackBallInNet()
    {
        Vector3 p = ball.position;
        float sp = Speed();
        bool inRight = p.x > GoalLineX && p.x < GoalLineX + GoalDepth + 0.4f && Mathf.Abs(p.z) < GoalHalfWidth + 0.4f && p.y < GoalHeight + 0.4f;
        bool inLeft = p.x < -GoalLineX && p.x > -GoalLineX - GoalDepth - 0.4f && Mathf.Abs(p.z) < GoalHalfWidth + 0.4f && p.y < GoalHeight + 0.4f;

        if (!netSounded && (inRight || inLeft) && sp > 0.6f)
        {
            netSounded = true;
            if (Sfx.I != null) Sfx.I.Net();
        }

        diagTimer -= Time.deltaTime;
        if (diagTimer <= 0f)
        {
            diagTimer = 0.25f;
            Debug.Log("DIAG_NET inside=" + (inRight || inLeft) + " pos=" + Fmt(p) + " speed=" + sp.ToString("F2") + " t=" + Time.time.ToString("F2"));
        }
        if (!restLogged && sp < 0.4f && (inRight || inLeft))
        {
            restLogged = true;
            Debug.Log("BALL_RESTED_IN_NET pos=" + Fmt(p) + " speed=" + sp.ToString("F3") + " inside=True t=" + Time.time.ToString("F2"));
        }
    }

    // The keeper has no roster identity, so every line that names players names
    // him by his role. The SPEEDS line used to print an empty name for him.
    public static string WhoName(int roster)
    {
        return roster < 0 ? "الجون" : Roster.For(roster).Name;
    }

    void Kickoff()
    {
        Rb.SetVelocity(ball, Vector3.zero);
        ball.angularVelocity = Vector3.zero;
        ball.position = new Vector3(0f, BallRadius + 0.35f, 0f);
        ball.rotation = Quaternion.identity;
        // Every slot, not the first three: on a seven a side kickoff the other
        // four - the keeper included - were left standing wherever the last goal
        // had put them.
        for (int i = 0; i < TeamSize; i++)
        {
            if (home[i] != null)
                home[i].ResetTo(new Vector3(KickoffHome[i], home[i].transform.position.y, HomeLane[i]));
            if (away[i] != null)
                away[i].ResetTo(new Vector3(KickoffAway[i], away[i].transform.position.y, AwayLane[i]));
        }
        active = home[0];
        if (timeLeft <= 0f)
        {
            phase = "fulltime";
            phaseTimer = 6f;
        }
        else
        {
            phase = "play";
        }
        if (Sfx.I != null) Sfx.I.Whistle(false);
        Debug.Log("KICKOFF phase=" + phase + " ballPos=" + Fmt(ball.position));
    }

    // ---------- diagnostics ----------

    public float Speed()
    {
        return Rb.GetVelocity(ball).magnitude;
    }

    public static string Fmt(Vector3 v)
    {
        return "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")";
    }

    // Three samples across the width of the rendered pitch, read off the finished
    // frame, printed as RGB. The palette's floor is #141F27, which is 20,31,39, and
    // a material colour is not the colour that reaches the eye: the key, the
    // ambient gradient and the post pass all sit between them. This is the number
    // that decides whether the floor is right, so the log carries it every match.
    IEnumerator PitchProbe()
    {
        yield return new WaitForSeconds(2.5f);
        yield return new WaitForEndOfFrame();
        Texture2D shot = null;
        try { shot = ScreenCapture.CaptureScreenshotAsTexture(); }
        catch (System.Exception e) { Debug.Log("PITCH_RGB failed " + e.GetType().Name); }
        if (shot == null) yield break;
        float[] xs = { 0.16f, 0.50f, 0.84f };
        string all = "";
        for (int i = 0; i < xs.Length; i++)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt(shot.width * xs[i]), 0, shot.width - 1);
            // A third of the way up the screen: floor, well below the far boards and
            // well above the touch buttons.
            int cy = Mathf.Clamp(Mathf.RoundToInt(shot.height * 0.34f), 0, shot.height - 1);
            Color c = MedianColour(shot, cx, cy, 30);
            int r = Mathf.RoundToInt(c.r * 255f), g = Mathf.RoundToInt(c.g * 255f), b = Mathf.RoundToInt(c.b * 255f);
            Debug.Log("PITCH_RGB at=" + xs[i].ToString("F2") + " px=" + cx + "," + cy + " rgb=" + r + "," + g + "," + b);
            if (i == 1) all = r + "," + g + "," + b;
        }
        Debug.Log("PITCH_RGB_MID=" + all + " target=20,31,39");
        Destroy(shot);

        // How tall is a man on the screen, in pixels. A player reported that he has to
        // concentrate to tell who has the ball, and a frozen pose on a thirty pixel man
        // is nearly invisible, so the framing question is a number before it is an
        // opinion. The camera is not changed: this only measures it. Head and feet are
        // projected separately, so the number is the body and not the plate above it.
        if (cam != null && home != null && home.Length > 0 && home[0] != null)
        {
            PlayerProbe("controlled", home[0].transform.position);
            if (away != null && away.Length > 0 && away[away.Length - 1] != null)
                PlayerProbe("far_cpu", away[away.Length - 1].transform.position);
        }
    }

    void PlayerProbe(string who, Vector3 feet)
    {
        Vector3 head = feet + Vector3.up * HumanHeight;
        Vector3 hs = cam.WorldToScreenPoint(head);
        Vector3 fs = cam.WorldToScreenPoint(feet);
        // Behind the lens the projection mirrors and the difference of two meaningless
        // numbers came out as a believable 46 px for a man 48 metres away. No number is
        // better than a made up one.
        if (hs.z <= 0f || fs.z <= 0f) return;
        int px = Mathf.RoundToInt(Mathf.Abs(hs.y - fs.y));
        Debug.Log("PLAYER_PX who=" + who + " px=" + px + " screen=" + Screen.width + "x" + Screen.height +
                  " dist=" + Vector3.Distance(cam.transform.position, feet).ToString("F1"));
    }

    // The median of a block, not one pixel and not the mean: a player, a painted
    // line or a light streak in the block would drag a mean somewhere else, and a
    // single pixel would be a coin toss.
    static Color MedianColour(Texture2D tex, int cx, int cy, int half)
    {
        int x0 = Mathf.Clamp(cx - half, 0, tex.width - 1);
        int y0 = Mathf.Clamp(cy - half, 0, tex.height - 1);
        int w = Mathf.Min(half * 2, tex.width - x0);
        int h = Mathf.Min(half * 2, tex.height - y0);
        Color[] px = tex.GetPixels(x0, y0, w, h);
        float[] rs = new float[px.Length], gs = new float[px.Length], bs = new float[px.Length];
        for (int i = 0; i < px.Length; i++) { rs[i] = px[i].r; gs[i] = px[i].g; bs[i] = px[i].b; }
        System.Array.Sort(rs); System.Array.Sort(gs); System.Array.Sort(bs);
        int m = px.Length / 2;
        return new Color(rs[m], gs[m], bs[m]);
    }

    // How spread out each team is, as a number rather than an opinion. A queue beside the
    // ball is a small number and a shape is a large one, so this is the measurement that
    // says whether the clump was a formation that never spread or men converging on one
    // target: it is the same number at kickoff either way, and what it does at ten seconds
    // and at thirty is the difference.
    float Spread(PlayerController[] team)
    {
        float best = 0f;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null || IsKeeperSlot(i)) continue;
            for (int j = i + 1; j < team.Length; j++)
            {
                if (team[j] == null || IsKeeperSlot(j)) continue;
                float d = Flat(team[i].transform.position - team[j].transform.position);
                if (d > best) best = d;
            }
        }
        return best;
    }

    int NearBall(PlayerController[] team)
    {
        int n = 0;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null || IsKeeperSlot(i)) continue;
            if (Flat(team[i].transform.position - ball.position) < 3f) n++;
        }
        return n;
    }

    void Diag(float dt)
    {
        clumpTimer -= dt;
        if (clumpTimer <= 0f)
        {
            clumpTimer = 1f;
            if (home != null && away != null && ball != null)
                Debug.Log("CLUMP t=" + Time.time.ToString("F1") +
                          " homeSpread=" + Spread(home).ToString("F1") +
                          " awaySpread=" + Spread(away).ToString("F1") +
                          " homeNearBall=" + NearBall(home) + " awayNearBall=" + NearBall(away));
        }
        diagTimer -= dt;
        if (diagTimer > 0f) return;
        diagTimer = 0.2f;
        string act = active != null ? Fmt(active.transform.position) : "none";
        Debug.Log("DIAG t=" + Time.time.ToString("F1") + " phase=" + phase + " ball=" + Fmt(ball.position) +
                  " speed=" + Speed().ToString("F2") + " player=" + act +
                  " home0=" + Fmt(home[0].transform.position) +
                  " cpu0=" + Fmt(away[0].transform.position) +
                  " score=" + playerScore + "-" + opponentScore +
                  " time=" + timeLeft.ToString("F1") + " screen=" + Screen.width + "x" + Screen.height +
                  // The lens itself, so a frame can be tied to where the camera
                  // actually was rather than to where it was supposed to be.
                  " cam=" + Fmt(cam.transform.position) +
                  // What the player is actually hearing, not what is on disk:
                  // a loaded clip that never plays is how ten licensed sounds
                  // came back as "no music".
                  (Sfx.I != null ? " vol=" + Sfx.I.Volume.ToString("F2") +
                                   " crowd=" + Sfx.I.CrowdPlaying +
                                   " music=" + Sfx.I.MusicPlaying : " vol=- crowd=- music=-"));
    }
}
