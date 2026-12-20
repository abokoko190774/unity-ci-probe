using System.Collections.Generic;
using UnityEngine;

// Builds the whole pitch, goal, ball and players at runtime from primitives and
// real Unity physics components. Nothing here needs the Editor.
public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap I;

    public const float BallRadius = 0.22f;
    public const float FieldHalfLength = 9f;
    public const float FieldHalfWidth = 6f;
    public const float GoalLineX = 7.5f;
    public const float GoalHalfWidth = 2.0f;
    public const float GoalHeight = 2.2f;
    public const float GoalDepth = 1.5f;

    public Rigidbody ball;
    public PlayerController player;
    public PlayerController opponent;
    public Camera cam;

    public int playerScore;
    public int opponentScore;
    public float matchLength = 120f;
    public float timeLeft;
    public string phase = "play";
    public float phaseTimer;

    Material grassMat, lineMat, postMat, ballMat, netMat, homeMat, awayMat, skinMat;
    PhysicsMaterial ballPhys, groundPhys, netPhys;

    float diagTimer;
    bool restLogged;
    float hudHintTimer;

    void Awake()
    {
        I = this;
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
        BuildPlayers();
        SetupCamera();
        gameObject.AddComponent<Hud>();

        timeLeft = matchLength;
        hudHintTimer = 7f;
        Debug.Log("GAME_BOOT football-trial-1 device=" + SystemInfo.deviceModel + " screen=" + Screen.width + "x" + Screen.height + " gfx=" + SystemInfo.graphicsDeviceType);
    }

    // ---------- materials ----------

    static Shader StandardShader()
    {
        Shader s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
        if (s == null) s = Shader.Find("Diffuse");
        return s;
    }

    static Material NewMat(Color c, float smooth)
    {
        Material m = new Material(StandardShader());
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        return m;
    }

    void BuildMaterials()
    {
        grassMat = NewMat(new Color(0.10f, 0.42f, 0.17f), 0.04f);
        lineMat = NewMat(new Color(0.93f, 0.96f, 0.93f), 0.05f);
        postMat = NewMat(new Color(0.97f, 0.97f, 0.97f), 0.40f);
        ballMat = NewMat(new Color(0.98f, 0.98f, 0.95f), 0.30f);
        netMat = NewMat(new Color(0.90f, 0.92f, 0.90f), 0.02f);
        homeMat = NewMat(new Color(0.86f, 0.14f, 0.14f), 0.15f);
        awayMat = NewMat(new Color(0.13f, 0.32f, 0.88f), 0.15f);
        skinMat = NewMat(new Color(0.85f, 0.68f, 0.52f), 0.10f);

        ballPhys = new PhysicsMaterial("ball");
        ballPhys.dynamicFriction = 0.42f;
        ballPhys.staticFriction = 0.50f;
        ballPhys.bounciness = 0.55f;
        SetCombine(ballPhys, "frictionCombine", "Average");
        SetCombine(ballPhys, "bounceCombine", "Maximum");

        groundPhys = new PhysicsMaterial("grass");
        groundPhys.dynamicFriction = 0.50f;
        groundPhys.staticFriction = 0.55f;
        groundPhys.bounciness = 0.35f;
        SetCombine(groundPhys, "frictionCombine", "Average");
        SetCombine(groundPhys, "bounceCombine", "Average");

        netPhys = new PhysicsMaterial("net");
        netPhys.dynamicFriction = 0.95f;
        netPhys.staticFriction = 0.95f;
        netPhys.bounciness = 0.02f;
        SetCombine(netPhys, "frictionCombine", "Maximum");
        SetCombine(netPhys, "bounceCombine", "Minimum");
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
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Pitch";
        ground.transform.position = Vector3.zero;
        ground.transform.localScale = new Vector3(FieldHalfLength * 2f / 10f, 1f, FieldHalfWidth * 2f / 10f);
        ground.GetComponent<Renderer>().sharedMaterial = grassMat;
        ground.GetComponent<Collider>().sharedMaterial = groundPhys;

        MakeLine("LineSideA", new Vector3(0f, 0.012f, FieldHalfWidth), new Vector3(FieldHalfLength * 2f, 0.02f, 0.12f));
        MakeLine("LineSideB", new Vector3(0f, 0.012f, -FieldHalfWidth), new Vector3(FieldHalfLength * 2f, 0.02f, 0.12f));
        MakeLine("LineEndA", new Vector3(FieldHalfLength, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        MakeLine("LineEndB", new Vector3(-FieldHalfLength, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        MakeLine("LineHalf", new Vector3(0f, 0.012f, 0f), new Vector3(0.12f, 0.02f, FieldHalfWidth * 2f));
        MakeLine("LineBoxA", new Vector3(GoalLineX - 1.8f, 0.012f, 0f), new Vector3(0.1f, 0.02f, 4.6f));
        MakeLine("LineBoxB", new Vector3(-GoalLineX + 1.8f, 0.012f, 0f), new Vector3(0.1f, 0.02f, 4.6f));
    }

    void MakeLine(string name, Vector3 pos, Vector3 size)
    {
        Prim(PrimitiveType.Cube, name, pos, size, Quaternion.identity, lineMat, false);
    }

    // ---------- goals ----------

    void BuildGoal(float sign)
    {
        GameObject root = new GameObject(sign > 0f ? "GoalRight" : "GoalLeft");
        float lineX = sign * GoalLineX;

        Prim(PrimitiveType.Cylinder, "PostA", new Vector3(lineX, GoalHeight * 0.5f, GoalHalfWidth),
            new Vector3(0.18f, GoalHeight * 0.5f, 0.18f), Quaternion.identity, postMat, true).transform.SetParent(root.transform, true);
        Prim(PrimitiveType.Cylinder, "PostB", new Vector3(lineX, GoalHeight * 0.5f, -GoalHalfWidth),
            new Vector3(0.18f, GoalHeight * 0.5f, 0.18f), Quaternion.identity, postMat, true).transform.SetParent(root.transform, true);
        Prim(PrimitiveType.Cylinder, "Crossbar", new Vector3(lineX, GoalHeight, 0f),
            new Vector3(0.18f, GoalHalfWidth + 0.09f, 0.18f), Quaternion.Euler(90f, 0f, 0f), postMat, true).transform.SetParent(root.transform, true);

        float backX = lineX + sign * GoalDepth;
        float midX = lineX + sign * GoalDepth * 0.5f;

        NetPanelZY(root.transform, "NetBack", new Vector3(backX, GoalHeight * 0.5f, 0f),
            new Vector3(0.06f, GoalHeight, GoalHalfWidth * 2f), 11, 6);
        NetPanelXY(root.transform, "NetSideA", new Vector3(midX, GoalHeight * 0.5f, GoalHalfWidth),
            new Vector3(GoalDepth, GoalHeight, 0.06f), 6, 6);
        NetPanelXY(root.transform, "NetSideB", new Vector3(midX, GoalHeight * 0.5f, -GoalHalfWidth),
            new Vector3(GoalDepth, GoalHeight, 0.06f), 6, 6);
        NetPanelXZ(root.transform, "NetRoof", new Vector3(midX, GoalHeight, 0f),
            new Vector3(GoalDepth, 0.06f, GoalHalfWidth * 2f), 6, 11);

        // Trigger volume: front face one ball radius behind the goal line, so the
        // whole ball has to cross the line before a goal counts.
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

    // Panel in the ZY plane (normal along X): vertical strands along Y, cross strands along Z.
    void NetPanelZY(Transform parent, string name, Vector3 center, Vector3 size, int cols, int rows)
    {
        GameObject go = NetRoot(parent, name, center, size);
        for (int i = 0; i <= cols; i++)
        {
            float z = center.z - size.z * 0.5f + size.z * (float)i / (float)cols;
            Strip(go.transform, new Vector3(center.x, center.y, z), new Vector3(0.03f, size.y, 0.03f));
        }
        for (int j = 0; j <= rows; j++)
        {
            float y = center.y - size.y * 0.5f + size.y * (float)j / (float)rows;
            Strip(go.transform, new Vector3(center.x, y, center.z), new Vector3(0.03f, 0.03f, size.z));
        }
    }

    // Panel in the XY plane (normal along Z).
    void NetPanelXY(Transform parent, string name, Vector3 center, Vector3 size, int cols, int rows)
    {
        GameObject go = NetRoot(parent, name, center, size);
        for (int i = 0; i <= cols; i++)
        {
            float x = center.x - size.x * 0.5f + size.x * (float)i / (float)cols;
            Strip(go.transform, new Vector3(x, center.y, center.z), new Vector3(0.03f, size.y, 0.03f));
        }
        for (int j = 0; j <= rows; j++)
        {
            float y = center.y - size.y * 0.5f + size.y * (float)j / (float)rows;
            Strip(go.transform, new Vector3(center.x, y, center.z), new Vector3(size.x, 0.03f, 0.03f));
        }
    }

    // Panel in the XZ plane (normal along Y) - the roof of the net.
    void NetPanelXZ(Transform parent, string name, Vector3 center, Vector3 size, int cols, int rows)
    {
        GameObject go = NetRoot(parent, name, center, size);
        for (int i = 0; i <= cols; i++)
        {
            float x = center.x - size.x * 0.5f + size.x * (float)i / (float)cols;
            Strip(go.transform, new Vector3(x, center.y, center.z), new Vector3(0.03f, 0.03f, size.z));
        }
        for (int j = 0; j <= rows; j++)
        {
            float z = center.z - size.z * 0.5f + size.z * (float)j / (float)rows;
            Strip(go.transform, new Vector3(center.x, center.y, z), new Vector3(size.x, 0.03f, 0.03f));
        }
    }

    // ---------- ball ----------

    void BuildBall()
    {
        GameObject go = Prim(PrimitiveType.Sphere, "Ball", new Vector3(0f, BallRadius + 0.55f, 0f),
            Vector3.one * (BallRadius * 2f), Quaternion.identity, ballMat, true);
        SphereCollider sc = go.GetComponent<SphereCollider>();
        sc.radius = 0.5f;
        sc.sharedMaterial = ballPhys;

        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.45f;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.maxAngularVelocity = 45f;
        Rb.SetDamping(rb, 0.10f, 0.30f);
        ball = rb;
        Debug.Log("BALL_READY mass=" + rb.mass + " radius=" + BallRadius + " gravity=" + Physics.gravity.y + " ccd=" + rb.collisionDetectionMode);
    }

    // ---------- players ----------

    void BuildPlayers()
    {
        player = CreatePlayer("Player", homeMat, new Vector3(-2.6f, 0f, 0f), false);
        opponent = CreatePlayer("Opponent", awayMat, new Vector3(4.2f, 0f, 0f), true);
    }

    PlayerController CreatePlayer(string name, Material shirt, Vector3 pos, bool ai)
    {
        GameObject root = new GameObject(name);
        root.transform.position = new Vector3(pos.x, 0.78f, 0f);

        CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
        cc.height = 1.56f;
        cc.radius = 0.30f;
        cc.center = Vector3.zero;
        cc.sharedMaterial = groundPhys;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 6f;
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        Rb.SetDamping(rb, 0.05f, 0.05f);

        GameObject body = Prim(PrimitiveType.Capsule, "Body", root.transform.position + new Vector3(0f, -0.18f, 0f),
            new Vector3(0.62f, 0.42f, 0.62f), Quaternion.identity, shirt, false);
        body.transform.SetParent(root.transform, true);
        body.transform.localPosition = new Vector3(0f, -0.18f, 0f);

        GameObject head = Prim(PrimitiveType.Sphere, "Head", root.transform.position + new Vector3(0f, 0.62f, 0f),
            Vector3.one * 0.42f, Quaternion.identity, skinMat, false);
        head.transform.SetParent(root.transform, true);
        head.transform.localPosition = new Vector3(0f, 0.62f, 0f);

        GameObject boot = Prim(PrimitiveType.Cube, "Boot", root.transform.position + new Vector3(0.28f, -0.62f, 0f),
            new Vector3(0.34f, 0.14f, 0.42f), Quaternion.identity, shirt, false);
        boot.transform.SetParent(root.transform, true);
        boot.transform.localPosition = new Vector3(0.28f, -0.62f, 0f);

        PlayerController pc = root.AddComponent<PlayerController>();
        pc.Init(this, rb, ai);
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
        cam.fieldOfView = 46f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.09f, 0.15f);
        cam.transform.position = new Vector3(0f, 3.4f, -8.4f);
        cam.transform.LookAt(new Vector3(0f, 1.0f, 0f));

        GameObject fill = new GameObject("Fill Light");
        Light l = fill.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 0.45f;
        l.color = new Color(0.70f, 0.80f, 1f);
        fill.transform.rotation = Quaternion.Euler(28f, 160f, 0f);
    }

    void FollowBall(float dt)
    {
        if (cam == null || ball == null) return;
        float bx = Mathf.Clamp(ball.position.x * 0.72f, -2.6f, 2.6f);
        Vector3 want = new Vector3(bx, 3.4f, -8.4f);
        cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Clamp01(dt * 3.2f));
        cam.transform.LookAt(new Vector3(bx, 1.0f, 0f));
    }

    // ---------- match flow ----------

    void Update()
    {
        float dt = Time.deltaTime;
        if (hudHintTimer > 0f) hudHintTimer -= dt;

        if (phase == "play")
        {
            timeLeft -= dt;
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                phase = "fulltime";
                phaseTimer = 6f;
                Debug.Log("MATCH_FULLTIME player=" + playerScore + " opponent=" + opponentScore);
            }
        }
        else if (phase == "goal")
        {
            phaseTimer -= dt;
            TrackBallInNet();
            if (phaseTimer <= 0f) Kickoff();
        }
        else if (phase == "fulltime")
        {
            phaseTimer -= dt;
            if (phaseTimer <= 0f)
            {
                playerScore = 0;
                opponentScore = 0;
                timeLeft = matchLength;
                Debug.Log("MATCH_RESTART");
                Kickoff();
            }
        }

        FollowBall(dt);
        Diag(dt);

        Vector3 bp = ball.position;
        if (phase == "play" && (bp.x > FieldHalfLength + 3f || bp.x < -FieldHalfLength - 3f ||
                                Mathf.Abs(bp.z) > FieldHalfWidth + 3f || bp.y < -3f))
        {
            Debug.Log("BALL_OUT pos=" + Fmt(bp));
            Kickoff();
        }
    }

    public void OnGoal(bool playerScored)
    {
        if (phase != "play") return;
        if (playerScored) playerScore++; else opponentScore++;
        phase = "goal";
        phaseTimer = 4.0f;
        restLogged = false;
        diagTimer = 0f;
        Debug.Log("GOAL scorer=" + (playerScored ? "player" : "opponent") + " score=" + playerScore + "-" + opponentScore +
                  " ballPos=" + Fmt(ball.position) + " speed=" + Speed().ToString("F2"));
    }

    void TrackBallInNet()
    {
        Vector3 p = ball.position;
        float sp = Speed();
        bool inRight = p.x > GoalLineX && p.x < GoalLineX + GoalDepth + 0.4f && Mathf.Abs(p.z) < GoalHalfWidth + 0.4f && p.y < GoalHeight + 0.4f;
        bool inLeft = p.x < -GoalLineX && p.x > -GoalLineX - GoalDepth - 0.4f && Mathf.Abs(p.z) < GoalHalfWidth + 0.4f && p.y < GoalHeight + 0.4f;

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

    void Kickoff()
    {
        Rb.SetVelocity(ball, Vector3.zero);
        ball.angularVelocity = Vector3.zero;
        ball.position = new Vector3(0f, BallRadius + 0.55f, 0f);
        ball.rotation = Quaternion.identity;
        player.ResetTo(new Vector3(-2.6f, 0.78f, 0f));
        opponent.ResetTo(new Vector3(4.2f, 0.78f, 0f));
        if (timeLeft <= 0f)
        {
            phase = "fulltime";
            phaseTimer = 6f;
        }
        else
        {
            phase = "play";
        }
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

    void Diag(float dt)
    {
        diagTimer -= dt;
        if (diagTimer > 0f) return;
        diagTimer = 0.5f;
        Debug.Log("DIAG t=" + Time.time.ToString("F1") + " phase=" + phase + " ball=" + Fmt(ball.position) +
                  " speed=" + Speed().ToString("F2") + " player=" + Fmt(player.transform.position) +
                  " cpu=" + Fmt(opponent.transform.position) + " score=" + playerScore + "-" + opponentScore +
                  " time=" + timeLeft.ToString("F1") + " screen=" + Screen.width + "x" + Screen.height);
    }
}
