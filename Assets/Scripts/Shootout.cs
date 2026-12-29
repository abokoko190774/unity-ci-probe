using UnityEngine;

// The penalty shootout: five each, then sudden death, against a keeper who
// actually dives.
//
// The keeper is driven from here rather than by PlayerController, because the
// open-play keeper holds a lane and a keeper holding a lane is a statue. He
// reads where the ball will cross his line, but not at once and not fast: he
// reacts in 0.18 s and covers 1.6 m/s, about 0.4 m of the mouth in the time the
// ball takes to arrive. A shot at a corner beats him. A shot down the middle
// goes straight into him. That is the decision the mode is made of.
//
// Nothing here declares a goal. The goal trigger does, the same one open play
// uses, and a save is the keeper's own collider stopping the ball. The words on
// screen are read off those two facts.
public class Shootout : MonoBehaviour
{
    public static Shootout I;

    public const int Rounds = 5;

    const float SpotX = 5.5f;          // penalty spot, metres from the halfway line
    const float KeeperX = 11.9f;       // on his line, where a penalty keeper stands
    const float ShooterGap = 0.9f;     // the taker stands behind the ball
    const float ShotSpeed = 15f;       // 6.5 m in 0.43 s
    const float KeeperReaction = 0.18f;
    const float KeeperSpeed = 1.6f;
    // He arrives at the ball, not at the end of the goal. A dive covers a man's
    // reach, about two metres, and the ball has 0.43 s to arrive, so the dive
    // has to be finished inside that. Reach, not goal width, is what makes a
    // penalty a decision: the middle is his, the corners are not.
    const float KeeperDiveTime = 0.22f;
    // The keeper reads the reticle, not the ball. He commits to where the aim was this long
    // before the strike, so a drag he has had time to watch is a drag he has read, and a
    // flick at the last moment beats him. Without this he tracked the ball's exact line and
    // a penalty was decided by arithmetic: aim past 1.9 and score, aim short and be saved.
    const float KeeperRead = 0.10f;
    // He reads a moving reticle imperfectly, and his dive is not the same length twice.
    // The two numbers are what stop the mode being arithmetic: they are the difference
    // between a corner that is saved a third of the time and one that is never saved.
    const float KeeperReadError = 0.20f;
    const float KeeperReachMin = 2.1f;
    const float KeeperReachMax = 2.9f;
    const int AimHistN = 96;
    const float AimHalf = 3.2f;        // near the post on a 7.32 m goal
    const float FlightTimeout = 3f;
    const float ResultHold = 1.4f;
    const float CpuLineUp = 1.5f;
    const float EndHold = 3.2f;

    public bool Running { get; private set; }
    public bool AwaitingShot { get { return Running && state == "aim"; } }
    public int PlayerGoals { get; private set; }
    public int CpuGoals { get; private set; }
    public int PlayerTaken { get; private set; }
    public int CpuTaken { get; private set; }
    public bool PlayerTurn { get; private set; }
    public bool SuddenDeath { get; private set; }
    public float AimZ { get; private set; }
    public float AimY { get; private set; }
    public string Line { get; private set; }
    public string Sub { get; private set; }

    GameBootstrap g;
    string state = "off";
    float timer;
    float flightTimer;
    float flightElapsed;
    float keeperTimer;
    float keeperTargetZ;
    float keeperFromZ;
    float restTimer;
    bool diving;
    bool keeperMoveLogged;
    int diveFrames;
    float divePrevZ;
    Transform keeper;
    Transform shooter;
    MixamoPlayer keeperVis;
    float divePose;
    float diveSidePose;
    Rigidbody keeperBody;
    GameObject aimBar;
    Transform keeperLight;
    Transform aimVert, aimHoriz;
    Material aimMat;
    bool dragging;
    Vector2 dragStart;
    // Where the reticle has been, so the keeper can be made to commit late.
    float[] aimHistZ = new float[AimHistN];
    float[] aimHistT = new float[AimHistN];
    int aimHistHead;
    float keeperReadZ;
    float keeperReach;
    int dragFinger = -1;
    float baseFov = 50f;
    readonly System.Collections.Generic.List<PlayerController> held = new System.Collections.Generic.List<PlayerController>();

    public void Init(GameBootstrap boot)
    {
        I = this;
        g = boot;
    }

    public void Begin()
    {
        Running = true;
        PlayerGoals = 0;
        CpuGoals = 0;
        PlayerTaken = 0;
        CpuTaken = 0;
        SuddenDeath = false;
        AimZ = 0f;
        AimY = 1.1f;                      // the middle of a 2.44 m goal
        Line = "";
        Sub = "five each, then sudden death";
        g.playerScore = 0;
        g.opponentScore = 0;
        g.phase = "shootout";
        g.celebrating = false;
        // No active player to mark from the spot: the ring belongs to open play
        // and under a diving keeper it reads as a selection bug.
        g.active = null;
        if (g.cam != null) baseFov = 50f;
        HoldAll();
        // The keeper is moved by script, so his body is kinematic for the whole
        // shootout. Moving a dynamic body's position by hand puts its collider
        // inside a ball travelling at 15 m/s, and PhysX went away and thought
        // about it: the app stopped logging and stopped drawing, with no crash
        // and no ANR, at the moment the ball reached him. A kinematic body is
        // how a scripted mover is supposed to work, and the ball still bounces
        // off it, so a save is still the ball stopping on him.
        SetKeeperBodies(true);
        // Both keepers are switched once, here, before the first attempt. Switching the body
        // inside an attempt put the switch in the same physics step as the first dive, and
        // the first dive was swallowed: measured, the first penalty of the shootout had the
        // keeper move 0.02 m where the other four moved 2.4 to 2.7. The first penalty is the
        // one a player watches closest, so it is the worst one to lose.
        KeepersKinematic(true);
        EnsureAimBar();
        NextAttempt(true);
        Debug.Log("SHOOTOUT_START rounds=" + Rounds + " aimHalf=" + AimHalf);
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        state = "off";
        // Hand the body back the way it was found, or a keeper left kinematic walks
        // through the next match.
        KeepersKinematic(false);
        SetKeeperBodies(false);
        ReleaseAll();
        if (aimBar != null) aimBar.SetActive(false);
        if (g != null && g.cam != null) g.cam.fieldOfView = baseFov;
        Line = "";
        Sub = "";
        if (g != null && g.mode == "shootout") g.mode = "quick";
        Debug.Log("SHOOTOUT_STOP");
    }

    // ---------- the two men who matter ----------

    void HoldAll()
    {
        held.Clear();
        for (int i = 0; i < g.home.Length; i++)
        {
            if (g.home[i] == null) continue;
            g.home[i].enabled = false;
            held.Add(g.home[i]);
        }
        for (int i = 0; i < g.away.Length; i++)
        {
            if (g.away[i] == null) continue;
            g.away[i].enabled = false;
            held.Add(g.away[i]);
        }
    }

    // The keeper slots of both teams, so the switch never lands inside an attempt.
    void KeepersKinematic(bool on)
    {
        for (int i = 0; i < 2; i++)
        {
            PlayerController[] team = i == 0 ? g.home : g.away;
            if (team == null || team.Length <= GameBootstrap.KeeperSlot) continue;
            PlayerController k = team[GameBootstrap.KeeperSlot];
            if (k == null) continue;
            Rigidbody rb = k.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = on;
        }
    }

    void SetKeeperBodies(bool on)
    {
        for (int i = 0; i < 2; i++)
        {
            PlayerController[] team = i == 0 ? g.home : g.away;
            if (team == null || team.Length == 0 || team[0] == null) continue;
            Rigidbody rb = team[0].GetComponent<Rigidbody>();
            if (rb == null) continue;
            rb.isKinematic = on;
        }
    }

    void ReleaseAll()
    {
        for (int i = 0; i < held.Count; i++)
        {
            if (held[i] != null) held[i].enabled = true;
        }
        held.Clear();
    }

    void Place(Transform t, float x, float z)
    {
        if (t == null) return;
        Rigidbody rb = t.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Rb.SetVelocity(rb, Vector3.zero);
            rb.angularVelocity = Vector3.zero;
            rb.position = new Vector3(x, rb.position.y, z);
        }
        t.position = new Vector3(x, t.position.y, z);
    }

    void NextAttempt(bool playerTurn)
    {
        PlayerTurn = playerTurn;
        float sign = playerTurn ? 1f : -1f;
        float spot = sign * SpotX;

        Rb.SetVelocity(g.ball, Vector3.zero);
        g.ball.angularVelocity = Vector3.zero;
        g.ball.position = new Vector3(spot, GameBootstrap.BallRadius, 0f);
        g.ball.rotation = Quaternion.identity;

        // Everyone stands clear of the box, then the keeper and the taker take
        // their places. Four men watching from the sides is what a shootout
        // looks like; the match shape would be a lie about the mode.
        // Six watchers a side now, so they are stacked in two rows rather than
        // one long line that would run off the pitch.
        for (int i = 0; i < GameBootstrap.KeeperSlot; i++)
        {
            Place(g.home[i].transform, -3.5f + (i % 3) * 1.3f, -7.2f - (i / 3) * 1.4f);
            Place(g.away[i].transform, 3.5f - (i % 3) * 1.3f, 7.2f + (i / 3) * 1.4f);
        }

        // The keeper is the keeper slot, and the taker is the man the human
        // controls - slot 0 is an outfielder now, it used to be the keeper.
        keeper = playerTurn ? g.away[GameBootstrap.KeeperSlot].transform : g.home[GameBootstrap.KeeperSlot].transform;
        shooter = playerTurn ? g.home[0].transform : g.away[0].transform;
        keeperBody = keeper.GetComponent<Rigidbody>();
        // Kinematic and moved with MovePosition, not teleported. A position assignment is a
        // jump: the ball's continuous test is run against where he was at the start of the
        // step, so a ball that should have hit his chest passes him - measured on the
        // device, he was 0.06 m from the ball's line with a 0.50 m contact width and it
        // went in. MovePosition gives the solver a path to sweep, so contact is decided by
        // the physics rather than by whether a frame happened to land on him.
        if (keeperBody != null) keeperBody.isKinematic = true;
        keeperVis = keeper.GetComponent<MixamoPlayer>();
        divePose = 0f;
        diveSidePose = 0f;
        Place(keeper, sign * KeeperX, 0f);
        Place(shooter, spot - sign * ShooterGap, -3.2f);

        keeperFromZ = 0f;
        keeperTargetZ = 0f;
        keeperTimer = 0f;
        diving = false;
        keeperMoveLogged = false;
        restTimer = 0f;
        flightElapsed = 0f;

        FrameCamera(sign);

        if (playerTurn)
        {
            state = "aim";
            AimZ = 0f;
            ResetAimHistory();
            Line = "";
            Sub = "drag where you want it";
            Debug.Log("SHOOTOUT_AIM turn=player taken=" + PlayerTaken + " you=" + PlayerGoals + " cpu=" + CpuGoals +
                      " sudden=" + SuddenDeath);
        }
        else
        {
            state = "cpu_lineup";
            timer = CpuLineUp;
            Line = "";
            Sub = "they take theirs";
            if (aimBar != null) aimBar.SetActive(false);
            Debug.Log("SHOOTOUT_CPU turn=cpu taken=" + CpuTaken + " you=" + PlayerGoals + " cpu=" + CpuGoals);
        }
    }

    void FrameCamera(float sign)
    {
        if (g.cam == null) return;
        // Behind the taker and a little high, the way a penalty is televised:
        // the goal, the keeper and the ball all in frame. The taker stands to
        // the side of the ball rather than between it and the lens, because a
        // man's back in the middle of the frame hides the one thing the shot is
        // supposed to show.
        // A tight lens from further back, so the goal and the keeper fill the
        // middle of the frame instead of sitting at the end of it. He said the
        // goal was small, and he was looking at a three-metre goal drawn at a
        // fifth of the screen - the geometry was right and the lens was wrong.
        g.cam.fieldOfView = 32f;
        g.cam.transform.position = new Vector3(sign * (SpotX - 5.5f), 2.4f, 0f);
        g.cam.transform.LookAt(new Vector3(sign * (GameBootstrap.GoalLineX - 0.4f), 1.1f, 0f));
    }

    // ---------- the aim ----------

    // The reticle is a cross on the goal plane at the point the ball will go.
    // A marker that shows where the shot is aimed is the difference between a
    // penalty he can play and a button that rolls a dice.
    void EnsureAimBar()
    {
        if (aimBar != null) return;
        aimBar = new GameObject("AimReticle");
        Shader s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
        if (s == null) s = Shader.Find("Diffuse");
        aimMat = new Material(s);
        aimMat.color = new Color(1f, 0.86f, 0.24f);
        if (aimMat.HasProperty("_EmissionColor"))
        {
            aimMat.EnableKeyword("_EMISSION");
            aimMat.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.18f) * 0.9f);
        }
        // Drawn over everything: the keeper stands between the lens and the
        // goal, so a reticle that obeys depth sits behind his chest exactly when
        // the shot is going at him. The aim has to be readable while he is in
        // the way, not only after he has dived out of it.
        if (aimMat.HasProperty("_ZTest"))
            aimMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        aimMat.renderQueue = 3100;
        aimVert = ReticleBar("aim_v", new Vector3(0.05f, 0.44f, 0.05f));
        aimHoriz = ReticleBar("aim_h", new Vector3(0.05f, 0.05f, 0.44f));
        aimBar.SetActive(false);
        Debug.Log("AIM_RETICLE x=" + (GameBootstrap.GoalLineX - 1.5f).ToString("F2") + " bars=2");
    }

    Transform ReticleBar(string name, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        go.transform.SetParent(aimBar.transform, false);
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = aimMat;
        return go.transform;
    }

    // Two ways to aim, both of them deliberate.
    //
    // The drag is the one he was asked for: touch anywhere on the pitch, drag
    // toward the corner, and let go. The point under his finger is cast onto the
    // goal plane, so the reticle sits exactly where the ball will go and the
    // release strikes it there. Left, right, high, low - all of it.
    //
    // The stick does the same thing for anyone who would rather not drag: across
    // the screen is across the goal, up the screen is up the goal.
    // The keeper is the one figure the player has to read on this screen, and the
    // amber key rakes past him from the side, which leaves his front in shadow
    // against a dark net. A small lamp in front of him, following the dive, so he
    // is a man in a goal rather than a silhouette with a lit face.
    void EnsureKeeperLight()
    {
        if (keeperLight != null) return;
        GameObject go = new GameObject("KeeperLight");
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 6f;
        l.intensity = 2.4f;
        l.color = GameBootstrap.Hex("#fef8ba");
        keeperLight = go.transform;
        Debug.Log("KEEPER_LIGHT point range=" + l.range + " intensity=" + l.intensity);
    }

    void PlaceKeeperLight()
    {
        if (keeperLight == null || keeper == null) return;
        float sign = PlayerTurn ? 1f : -1f;
        keeperLight.position = new Vector3(keeper.position.x - sign * 1.8f,
                                           keeper.position.y + 1.5f,
                                           keeper.position.z);
    }

    void UpdateAim()
    {
        float sign = PlayerTurn ? 1f : -1f;

        Vector2 joy = Controls.Joy;
        if (joy.magnitude > 0.25f)
        {
            // Controls.Joy is world (x, z): x runs along the pitch, y runs across it. This
            // used x for the lateral aim and y for the height, so the stick was crossed -
            // push across and the reticle climbed, push along and it went sideways. Lateral
            // from y, height from x, and the sign matches the drag's, which is the mapping
            // his thumb has already learned: a push to the right and a drag to the right
            // both put the ball on the same side.
            AimZ = Mathf.Clamp(joy.y, -1f, 1f) * AimHalf;
            AimY = Mathf.Clamp(1.1f + joy.x * 0.9f, 0.25f, GameBootstrap.GoalHeight - 0.2f);
        }

        int n = Input.touchCount;
        for (int i = 0; i < n; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (dragging) continue;
                if (InControlZone(t.position)) continue;
                dragging = true;
                dragFinger = t.fingerId;
                dragStart = t.position;
                SetAimFromScreen(t.position);
            }
            else if (dragging && t.fingerId == dragFinger)
            {
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    SetAimFromScreen(t.position);
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    dragging = false;
                    dragFinger = -1;
                    SetAimFromScreen(t.position);
                    // A tap is not a shot; a drag is. Otherwise the first touch
                    // of the screen fires a penalty he did not mean to take.
                    if (Vector2.Distance(t.position, dragStart) > Screen.height * 0.03f) Shoot();
                }
            }
        }
        if (n == 0)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Vector2 mp = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                if (!InControlZone(mp))
                {
                    dragging = true;
                    dragStart = mp;
                    SetAimFromScreen(mp);
                }
            }
            else if (Input.GetMouseButton(0) && dragging)
            {
                SetAimFromScreen(new Vector2(Input.mousePosition.x, Input.mousePosition.y));
            }
            else if (Input.GetMouseButtonUp(0) && dragging)
            {
                Vector2 mp = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                dragging = false;
                SetAimFromScreen(mp);
                if (Vector2.Distance(mp, dragStart) > Screen.height * 0.03f) Shoot();
            }
        }

        if (aimBar != null)
        {
            aimBar.SetActive(true);
            // In front of the keeper, not on the goal line. The depth-test bypass
            // I tried on the material does not take on the Standard shader: the
            // frame showed the cross bar's two ends peeking out either side of a
            // centred keeper and the middle of it hidden behind him, which is the
            // one moment the aim has to be readable. A metre and a half nearer the
            // lens cannot be occluded by anything on the goal line.
            float x = sign * (GameBootstrap.GoalLineX - 1.5f);
            aimBar.transform.position = new Vector3(x, AimY, AimZ);
        }
        RecordAim();
    }

    void ResetAimHistory()
    {
        for (int i = 0; i < AimHistN; i++) { aimHistZ[i] = AimZ; aimHistT[i] = Time.time; }
        aimHistHead = 0;
    }

    void RecordAim()
    {
        aimHistZ[aimHistHead] = AimZ;
        aimHistT[aimHistHead] = Time.time;
        aimHistHead = (aimHistHead + 1) % AimHistN;
    }

    // The reticle as the keeper last saw it, delay seconds before now.
    float ReadAim(float delay)
    {
        float want = Time.time - delay;
        float best = AimZ;
        float bestT = -1f;
        for (int i = 0; i < AimHistN; i++)
        {
            float t = aimHistT[i];
            if (t <= want && t > bestT) { bestT = t; best = aimHistZ[i]; }
        }
        return best;
    }

    // The touch that presses the pause plate begins a drag and the pause freezes the game
    // before that touch's Up is ever delivered, so the drag is still open when the player
    // comes back. The first tap after resuming then ends a drag whose start is the pause
    // button, which is far past the 3% that separates a tap from a shot, and he loses a
    // penalty down the middle that he never aimed: the sweep caught one 0.3 s after a
    // resume, at the default aim. Dropping the drag on the way into the pause means the
    // tap that resumes can only resume.
    public void ClearDrag()
    {
        dragging = false;
        dragFinger = -1;
    }

    // The stick and the action plates are the HUD's; a drag that starts on one
    // of them is not an aim. Both live in the bottom half of the screen.
    bool InControlZone(Vector2 p)
    {
        float h = Screen.height;
        float w = Screen.width;
        if (p.y < h * 0.34f) return true;                       // bottom strip
        if (p.y < h * 0.62f && p.x < w * 0.42f) return true;     // joystick
        if (p.y < h * 0.62f && p.x > w * 0.78f) return true;     // SHOOT
        return false;
    }

    void SetAimFromScreen(Vector2 p)
    {
        if (g == null || g.cam == null) return;
        float sign = PlayerTurn ? 1f : -1f;
        Ray r = g.cam.ScreenPointToRay(new Vector3(p.x, p.y, 0f));
        float planeX = sign * (GameBootstrap.GoalLineX + 0.3f);
        if (Mathf.Abs(r.direction.x) < 0.0001f) return;
        float t = (planeX - r.origin.x) / r.direction.x;
        if (t <= 0f) return;
        Vector3 hit = r.origin + r.direction * t;
        // Inside the posts, always. A drag that runs past the post aims at the
        // post rather than wide of it: on a three-metre goal a finger that
        // overshoots on the glass is a metre at the goal, and a penalty that
        // goes wide because the drag was generous is the mode failing rather
        // than him missing.
        // Daylight, not a graze. This was the ball's radius plus four centimetres, so a
        // hard drag aimed at the inside edge of the post and the ball hit it: measured on
        // the binary in his hands, the right corner logged aim=-3.41 and the ball ended at
        // z=+6.88, out, while the same gesture on the left went in. Same shot, opposite
        // outcome, decided by which side of the post the ball clipped. The clamp now stops
        // well short of the post, so a corner drag is a corner and not a post.
        float zLimit = GameBootstrap.GoalHalfWidth - GameBootstrap.BallRadius - 0.45f;
        AimZ = Mathf.Clamp(hit.z, -zLimit, zLimit);
        AimY = Mathf.Clamp(hit.y, GameBootstrap.BallRadius + 0.06f,
                                  GameBootstrap.GoalHeight - GameBootstrap.BallRadius);
    }

    public void Shoot()
    {
        if (!Running || state != "aim") return;
        Vector3 b = g.ball.position;
        Vector3 target = new Vector3(GameBootstrap.GoalLineX + 0.4f, AimY, AimZ);
        Vector3 dir = (target - b).normalized;
        Rb.SetVelocity(g.ball, dir * ShotSpeed);
        g.lastTouchPlayer = true;

        keeperFromZ = keeper.position.z;
        keeperTimer = KeeperReaction;
        // He commits to what he has watched, not to what he cannot see yet. A drag that has
        // been sitting on a corner for a moment is a drag he has read; a flick in the last
        // tenth of a second is one he has not, and he goes the other way.
        keeperReadZ = ReadAim(KeeperRead) + Random.Range(-KeeperReadError, KeeperReadError);
        keeperReach = Random.Range(KeeperReachMin, KeeperReachMax);
        keeperTargetZ = Mathf.Clamp(Mathf.Clamp(keeperReadZ, keeperFromZ - keeperReach, keeperFromZ + keeperReach),
                                    -GameBootstrap.GoalHalfWidth + 0.25f,
                                    GameBootstrap.GoalHalfWidth - 0.25f);
        flightTimer = FlightTimeout;
        flightElapsed = 0f;
        restTimer = 0f;
        state = "flight";
        Line = "";
        Sub = "";
        if (aimBar != null) aimBar.SetActive(false);
        if (Sfx.I != null) Sfx.I.Kick(ShotSpeed);
        Debug.Log("SHOOTOUT_SHOT aim=" + AimZ.ToString("F2") + " read=" + keeperReadZ.ToString("F2") +
                  " reach=" + keeperReach.ToString("F2") +
                  " keeperZ0=" + keeperFromZ.ToString("F2") +
                  " keeperTarget=" + keeperTargetZ.ToString("F2") + " speed=" + ShotSpeed +
                  " dir=" + GameBootstrap.Fmt(dir));
    }

    // The CPU takes its own penalty: a real strike from the spot at a placed
    // shot, not a score awarded by a coin flip. Its keeper is ours, and it
    // dives by the same rule, so their conversion rate comes from the same
    // geometry as his.
    void CpuStrike()
    {
        Vector3 b = g.ball.position;
        float z;
        // It puts the ball where a player puts it - at the corner, inside the same clamp the
        // player's drag is held to - so that what it converts is what a player converts
        // against the same keeper, and not a number of its own. Its aim is never given
        // anything the player is refused, and the keeper who faces it is the keeper who
        // faces him: same read, same error, same drawn reach.
        if (Random.value < 0.90f)
        {
            z = (Random.value < 0.5f ? -1f : 1f) * Random.Range(2.9f, 3.0f);
        }
        else
        {
            z = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.4f, 1.4f);
        }
        Vector3 target = new Vector3(-GameBootstrap.GoalLineX - 0.4f, 0.45f, z);
        Vector3 dir = (target - b).normalized;
        Rb.SetVelocity(g.ball, dir * ShotSpeed);
        g.lastTouchPlayer = false;

        keeperFromZ = keeper.position.z;
        keeperTimer = KeeperReaction;
        // Distance still to travel, not "how far past the line the ball starts":
        // the sign was inverted here, so on their penalties our keeper read the
        // shot backwards and dived away from it.
        // Where it passes OUR keeper, not where it would cross the goal line. He stands at
        // 11.9 and the line is at 20, so a target computed at the line sends him eight
        // metres past the ball: on the device he reached 2.87 at a shot that passed him at
        // about 1.26 and it went in, which read as a keeper who could not save anything.
        float t = (Mathf.Abs(keeper.position.x) - Mathf.Abs(b.x)) / Mathf.Max(0.1f, Mathf.Abs(dir.x * ShotSpeed));
        float shotLine = b.z + dir.z * ShotSpeed * t;
        // The same keeper, with the same imperfect read and the same spread of dive, or
        // their penalties are the only ones that can be missed.
        keeperReadZ = shotLine + Random.Range(-KeeperReadError, KeeperReadError);
        keeperReach = Random.Range(KeeperReachMin, KeeperReachMax);
        keeperTargetZ = Mathf.Clamp(Mathf.Clamp(keeperReadZ, keeperFromZ - keeperReach, keeperFromZ + keeperReach),
                                    -GameBootstrap.GoalHalfWidth + 0.25f,
                                    GameBootstrap.GoalHalfWidth - 0.25f);
        flightTimer = FlightTimeout;
        flightElapsed = 0f;
        restTimer = 0f;
        state = "cpu_flight";
        if (Sfx.I != null) Sfx.I.Kick(ShotSpeed);
        Debug.Log("SHOOTOUT_CPU_SHOT aim=" + z.ToString("F2") + " keeperZ0=" + keeperFromZ.ToString("F2") +
                  " keeperTarget=" + keeperTargetZ.ToString("F2"));
    }

    // ---------- the keeper ----------

    void DriveKeeper(float dt)
    {
        if (keeperBody == null) return;
        if (!diving)
        {
            keeperTimer -= dt;
            if (keeperTimer <= 0f)
            {
                diving = true;
                diveFrames = 0;
                divePrevZ = keeperBody.position.z;
            }
            return;
        }
        // A keeper who has been standing on his line is asleep, and a sleeping
        // body ignores a velocity set on it. He stood through every penalty
        // until this line: the dive was being written to a body that was not
        // listening, which is a statue with a movement routine behind it.
        // The dive is a scripted move of his body, not a velocity handed to a
        // solver: a velocity was being set every frame and he travelled 8 cm of
        // a 91 cm target, so whatever the solver was doing with it, it was not
        // moving him. The collider goes with him, so the save is still the ball
        // hitting him rather than a result decided here.
        float z = keeperBody.position.z;
        float dz = keeperTargetZ - z;
        // The dive is timed from the flight clock rather than stepped per frame:
        // on the emulator's 15 fps the per-frame step got him a fifth of a metre
        // of a metre of mouth, because the frames the ball took to arrive were
        // the frames he needed to travel. This is the same dive at any frame
        // rate - he is a fixed fraction of the way there when the ball arrives.
        float k = Mathf.Clamp01((flightElapsed - KeeperReaction) / KeeperDiveTime);
        float wanted = Mathf.Lerp(keeperFromZ, keeperTargetZ, k);
        // Every frame of the dive, the body's z, the transform's z and the step
        // taken. A body that moves while the transform does not is being written
        // to the wrong object; a body that moves and snaps back is being written
        // over by something else each frame. Two columns settle which.
        if (diveFrames < 40)
        {
            diveFrames++;
            Debug.Log("DIVE_FRAME n=" + diveFrames + " bodyZ=" + z.ToString("F3") +
                      " trZ=" + keeper.position.z.ToString("F3") +
                      " step=" + (z - divePrevZ).ToString("F3") +
                      " tgt=" + keeperTargetZ.ToString("F2") + " dt=" + dt.ToString("F3"));
            divePrevZ = z;
        }
        if (Mathf.Abs(wanted - z) > 0.0005f)
        {
            keeperBody.MovePosition(new Vector3(keeperBody.position.x, keeperBody.position.y, wanted));
        }
        // The pose that turns the slide into a dive: full lean by the time the ball is due,
        // held while it is in the air, let go once the result is in.
        divePose = Mathf.Clamp01((flightElapsed - KeeperReaction) / KeeperDiveTime);
        float travel = keeperTargetZ - keeperFromZ;
        diveSidePose = Mathf.Abs(travel) < 0.15f ? 0f : Mathf.Sign(travel);
    }

    // ---------- the flow ----------

    public void Tick(float dt)
    {
        if (!Running) return;
        // The drag lives only while the aim is live. Any state that is not the aim drops it,
        // so a finger held across a shot and its result cannot come up as a shot on the next
        // penalty. The pause is the other boundary and is handled in SetPaused, because the
        // game stops ticking the shootout entirely while it is frozen.
        if (state != "aim") ClearDrag();
        EnsureKeeperLight();
        PlaceKeeperLight();
        switch (state)
        {
            case "aim":
                UpdateAim();
                break;
            case "cpu_lineup":
                timer -= dt;
                if (timer <= 0f) CpuStrike();
                break;
            case "flight":
            case "cpu_flight":
                flightTimer -= dt;
                flightElapsed += dt;
                DriveKeeper(dt);
                if (!keeperMoveLogged && flightElapsed >= 0.3f)
                {
                    keeperMoveLogged = true;
                    float z1 = keeper.position.z;
                    Debug.Log("KEEPER_MOVED z0=" + keeperFromZ.ToString("F2") + " z1=" + z1.ToString("F2") +
                              " dz=" + (z1 - keeperFromZ).ToString("F2") + " at=" + flightElapsed.ToString("F2"));
                }
                float sp = g.Speed();
                if (flightElapsed > 0.55f && sp < 0.9f) restTimer += dt; else restTimer = 0f;
                if (flightTimer <= 0f || restTimer > 0.25f) Missed();
                break;
            case "result":
                timer -= dt;
                if (timer <= 0f) AfterResult();
                break;
            case "over":
                timer -= dt;
                if (timer <= 0f) Finish();
                break;
        }
        if (state != "flight" && state != "cpu_flight")
            divePose = Mathf.Max(0f, divePose - dt / 1.0f);
        if (keeperVis != null)
        {
            keeperVis.diveAmount = divePose;
            keeperVis.diveSide = diveSidePose;
        }
    }

    // How far he had travelled when the penalty was decided - the ball arrives
    // at about 0.43 s, so a reading at 0.3 s understates the dive he actually
    // made. This is the number that says whether a corner beats him.
    void LogKeeperFinal()
    {
        if (keeper == null) return;
        Debug.Log("KEEPER_FINAL dz=" + (keeper.position.z - keeperFromZ).ToString("F2") +
                  " target=" + keeperTargetZ.ToString("F2") + " t=" + flightElapsed.ToString("F2"));
    }

    public void OnGoal(bool playerScored)
    {
        if (!Running) return;
        if (state != "flight" && state != "cpu_flight") return;
        LogKeeperFinal();
        if (PlayerTurn)
        {
            PlayerGoals++;
            PlayerTaken++;
            Line = "GOAL";
            Sub = "";
        }
        else
        {
            CpuGoals++;
            CpuTaken++;
            Line = "THEY SCORE";
            Sub = "";
        }
        g.playerScore = PlayerGoals;
        g.opponentScore = CpuGoals;
        if (Sfx.I != null) Sfx.I.Goal();
        Debug.Log("SHOOTOUT_RESULT by=" + (PlayerTurn ? "player" : "cpu") + " goal=1 you=" + PlayerGoals +
                  " cpu=" + CpuGoals + " taken=" + PlayerTaken + "/" + CpuTaken +
                  " ball=" + GameBootstrap.Fmt(g.ball.position));
        state = "result";
        timer = ResultHold;
    }

    void Missed()
    {
        LogKeeperFinal();
        if (PlayerTurn) PlayerTaken++; else CpuTaken++;
        bool wide = Mathf.Abs(g.ball.position.z) > GameBootstrap.GoalHalfWidth - 0.12f;
        if (PlayerTurn) Line = wide ? "WIDE" : "SAVED";
        else Line = wide ? "THEY MISS" : "SAVED";
        Sub = "";
        g.playerScore = PlayerGoals;
        g.opponentScore = CpuGoals;
        Debug.Log("SHOOTOUT_RESULT by=" + (PlayerTurn ? "player" : "cpu") + " goal=0 wide=" + wide +
                  " you=" + PlayerGoals + " cpu=" + CpuGoals + " taken=" + PlayerTaken + "/" + CpuTaken +
                  " ball=" + GameBootstrap.Fmt(g.ball.position));
        state = "result";
        timer = ResultHold;
    }

    void AfterResult()
    {
        if (Decided())
        {
            End();
            return;
        }
        // A round is his kick then theirs, so whoever has taken fewer kicks is
        // next. That also keeps sudden death alternating without a second rule.
        NextAttempt(PlayerTaken <= CpuTaken);
    }

    bool Decided()
    {
        if (PlayerTaken < Rounds || CpuTaken < Rounds)
        {
            int remP = Rounds - PlayerTaken;
            int remC = Rounds - CpuTaken;
            if (PlayerGoals > CpuGoals + remC) return true;
            if (CpuGoals > PlayerGoals + remP) return true;
            return false;
        }
        if (PlayerTaken != CpuTaken) return false;
        if (PlayerGoals == CpuGoals)
        {
            SuddenDeath = true;
            return false;
        }
        SuddenDeath = true;
        return true;
    }

    void End()
    {
        state = "over";
        timer = EndHold;
        bool won = PlayerGoals > CpuGoals;
        Line = won ? "YOU WIN" : "THEY WIN";
        Sub = "penalties " + PlayerGoals + " - " + CpuGoals + (SuddenDeath ? "   sudden death" : "");
        Progress.RecordShootout(PlayerGoals);
        if (Sfx.I != null) Sfx.I.Whistle(true);
        Debug.Log("SHOOTOUT_END you=" + PlayerGoals + " cpu=" + CpuGoals + " won=" + won +
                  " sudden=" + SuddenDeath + " best=" + Progress.BestShootout);
    }

    void Finish()
    {
        Stop();
        g.started = false;
        g.phase = "menu";
        Hud h = g.GetComponent<Hud>();
        if (h != null) h.ShowModes();
    }

    // The HUD's SHOOT plate comes here when the mode is the shootout.
    public static void Press()
    {
        if (I != null) I.Shoot();
    }
}
