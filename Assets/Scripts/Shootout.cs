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
    const float KeeperDiveTime = 0.6f;   // time to cover the whole target
    const float AimHalf = 1.05f;       // inside the posts, with room for the ball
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
    Rigidbody keeperBody;
    GameObject aimBar;
    Material aimMat;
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
        EnsureAimBar();
        NextAttempt(true);
        Debug.Log("SHOOTOUT_START rounds=" + Rounds + " aimHalf=" + AimHalf);
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        state = "off";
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
        // looks like; a 3v3 shape would be a lie about the mode.
        for (int i = 0; i < 3; i++)
        {
            Place(g.home[i].transform, -3.5f + i * 1.3f, -7.2f);
            Place(g.away[i].transform, 3.5f - i * 1.3f, 7.2f);
        }

        keeper = playerTurn ? g.away[0].transform : g.home[0].transform;
        shooter = playerTurn ? g.home[1].transform : g.away[1].transform;
        keeperBody = keeper.GetComponent<Rigidbody>();
        Place(keeper, sign * KeeperX, 0f);
        Place(shooter, spot - sign * ShooterGap, -1.5f);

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
            Line = "";
            Sub = "push the stick to aim";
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
        g.cam.fieldOfView = 56f;
        g.cam.transform.position = new Vector3(sign * (SpotX - 3.4f), 2.6f, 0f);
        g.cam.transform.LookAt(new Vector3(sign * (GameBootstrap.GoalLineX - 0.5f), 0.6f, 0f));
    }

    // ---------- the aim ----------

    void EnsureAimBar()
    {
        if (aimBar != null) return;
        aimBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        aimBar.name = "AimBar";
        Collider c = aimBar.GetComponent<Collider>();
        if (c != null) Destroy(c);
        aimBar.transform.localScale = new Vector3(0.05f, 1.1f, 0.1f);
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
        aimBar.GetComponent<Renderer>().sharedMaterial = aimMat;
        aimBar.SetActive(false);
    }

    void UpdateAim()
    {
        Vector2 joy = Controls.Joy;
        if (joy.magnitude > 0.25f) AimZ = Mathf.Clamp(joy.y, -1f, 1f) * AimHalf;
        if (aimBar != null)
        {
            aimBar.SetActive(true);
            float sign = PlayerTurn ? 1f : -1f;
            aimBar.transform.position = new Vector3(sign * (GameBootstrap.GoalLineX - 0.07f), 0.55f, AimZ);
        }
    }

    public void Shoot()
    {
        if (!Running || state != "aim") return;
        Vector3 b = g.ball.position;
        Vector3 target = new Vector3(GameBootstrap.GoalLineX + 0.4f, 0.45f, AimZ);
        Vector3 dir = (target - b).normalized;
        Rb.SetVelocity(g.ball, dir * ShotSpeed);
        g.lastTouchPlayer = true;

        keeperFromZ = keeper.position.z;
        keeperTimer = KeeperReaction;
        float t = (GameBootstrap.GoalLineX - b.x) / Mathf.Max(0.1f, Mathf.Abs(dir.x * ShotSpeed));
        keeperTargetZ = Mathf.Clamp(b.z + dir.z * ShotSpeed * t,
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
        Debug.Log("SHOOTOUT_SHOT aim=" + AimZ.ToString("F2") + " keeperZ0=" + keeperFromZ.ToString("F2") +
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
        if (Random.value < 0.55f)
        {
            // a placed penalty, near a post
            z = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.96f, AimHalf);
        }
        else
        {
            z = Random.Range(-0.85f, 0.85f);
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
        float t = (GameBootstrap.GoalLineX - Mathf.Abs(b.x)) / Mathf.Max(0.1f, Mathf.Abs(dir.x * ShotSpeed));
        keeperTargetZ = Mathf.Clamp(b.z + dir.z * ShotSpeed * t,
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
            keeperBody.position = new Vector3(keeperBody.position.x, keeperBody.position.y, wanted);
        }
    }

    // ---------- the flow ----------

    public void Tick(float dt)
    {
        if (!Running) return;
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
