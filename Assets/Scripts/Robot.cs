using UnityEngine;

// A robot that plays the game through the same Controls a thumb would use, and a
// watchdog that watches for the states that make a game feel broken: the ball
// pinned between two bodies, a player stuck against geometry, the ball out of the
// cage, or the ball resting where nobody can reach it.
//
// It is launched with an intent extra so the packaged APK can be tested without
// touching the screen:
//   --ez robot true          run the robot and the watchdog
//   --ez nopinchfix true     also disable the pinch fix, to prove the watchdog
//                            still catches the original bug
public class Robot : MonoBehaviour
{
    public static Robot I;

    public bool active;
    public bool fixDisabled;

    GameBootstrap g;
    Vector3[] lastPos;
    float[] stillTime;
    float ballStillTime;
    float shootCooldown;
    float pressClock;
    bool pinchOpen;
    float skillCooldown;
    float summaryTimer;
    float runTime;
    float runLimit = 150f;

    // What twenty-two men cost, counted the same way on every build so the seven
    // and the eleven can be compared on one emulator. The frame rate here is the
    // emulator's, which is software-rendered and pessimistic in absolute terms;
    // the counts below it are the same on any device.
    float perfTimer = 4f;
    float perfClock;
    int perfFrames;
    int censusRenderers, censusSkinned, censusTris;

    int pinchEvents, stuckEvents, escapeEvents, unreachableEvents;
    int goalsSeen;
    // A man below the pitch is the boundary failing. It happened to 252 of 2,428
    // samples on the first full-pitch build, so it is watched for by name now rather
    // than being something you have to notice in a DIAG line.
    int fellEvents;
    bool[] fellFlag;

    void Awake() { I = this; }

    public void Begin(bool disablePinchFix)
    {
        active = true;
        fixDisabled = disablePinchFix;
        g = GameBootstrap.I;
        // Two teams of TeamSize. This was six slots hardcoded for 3v3, so on the
        // seven a side build the watchdog threw IndexOutOfRange every frame and
        // the robot never drove a pass.
        lastPos = new Vector3[GameBootstrap.TeamSize * 2];
        stillTime = new float[GameBootstrap.TeamSize * 2];
        fellFlag = new bool[GameBootstrap.TeamSize * 2];
        runTime = 0f;
        summaryTimer = 0f;
        Debug.Log("ROBOT_START pinchFix=" + (!disablePinchFix) + " limit=" + runLimit);
        Census();
    }

    // One walk of the scene at the start: how many renderers exist and how many
    // triangles they draw. This does not change with the frame rate, so it is the
    // number that carries to his phone.
    void Census()
    {
        censusRenderers = 0; censusSkinned = 0; censusTris = 0;
        Renderer[] all = FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || !r.enabled) continue;
            censusRenderers++;
            SkinnedMeshRenderer sm = r as SkinnedMeshRenderer;
            Mesh m = null;
            if (sm != null) { censusSkinned++; m = sm.sharedMesh; }
            else { MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
            // triangles needs a readable mesh, which most skinned meshes are not, so the
            // census counts vertices, which every mesh reports. The first version printed
            // 3,198 triangles for twenty-two men and was really counting the pitch boxes.
            if (m != null) censusTris += m.vertexCount;
        }
        Debug.Log("PERF_CENSUS players=" + (GameBootstrap.TeamSize * 2) + " renderers=" + censusRenderers +
                  " skinned=" + censusSkinned + " verts=" + censusTris);
    }

    void Update()
    {
        if (!active || g == null) return;
        runTime += Time.deltaTime;
        Drive();
        Watch(Time.deltaTime);

        perfTimer -= Time.deltaTime;
        perfClock += Time.deltaTime;
        perfFrames++;
        if (perfTimer <= 0f && perfClock > 0f)
        {
            Debug.Log("PERF fps=" + (perfFrames / perfClock).ToString("F1") + " frames=" + perfFrames +
                      " over=" + perfClock.ToString("F1") + "s players=" + (GameBootstrap.TeamSize * 2) +
                      " renderers=" + censusRenderers + " skinned=" + censusSkinned + " verts=" + censusTris);
            perfTimer = 5f; perfClock = 0f; perfFrames = 0;
        }

        summaryTimer -= Time.deltaTime;
        if (summaryTimer <= 0f)
        {
            summaryTimer = 20f;
            Debug.Log("ROBOT_SUMMARY t=" + runTime.ToString("F0") + " pinch=" + pinchEvents + " stuck=" + stuckEvents +
                      " escaped=" + escapeEvents + " unreachable=" + unreachableEvents +
                      " score=" + g.playerScore + "-" + g.opponentScore);
        }

        if (runTime >= runLimit)
        {
            Debug.Log("ROBOT_FINAL t=" + runTime.ToString("F0") + " pinch=" + pinchEvents + " stuck=" + stuckEvents +
                      " escaped=" + escapeEvents + " unreachable=" + unreachableEvents +
                      " goals=" + goalsSeen + " fell=" + fellEvents +
                      " score=" + g.playerScore + "-" + g.opponentScore);
            active = false;
        }
    }

    // ---------- driving ----------

    // Every other time he reaches the ball he plays it instead of shooting, with
    // the stick pointed at the goal he attacks. Without that the player's pass is
    // never exercised, and a pass claim that the test never drives is not a claim.
    bool passNext;

    void Drive()
    {
        if (!g.started || g.paused || g.phase != "play") { Controls.Joy = Vector2.zero; return; }
        PlayerController p = g.active;
        if (p == null || g.ball == null) return;

        Vector3 toBall = g.ball.position - p.transform.position;
        toBall.y = 0f;
        float gap = toBall.magnitude;
        Vector3 dir = gap > 0.001f ? toBall / gap : Vector3.forward;

        // Behind the ball means the goal side, so he can strike it forward.
        bool behind = p.transform.position.x < g.ball.position.x - 0.1f;
        if (gap < 1.5f && !behind)
        {
            // Wrong side: swing around the ball instead of pushing it backwards.
            Vector3 around = Vector3.Cross(Vector3.up, dir);
            dir = (around + dir * 0.2f).normalized;
        }

        Controls.Joy = new Vector2(dir.x, dir.z) * Mathf.Clamp01(gap / 2.5f + 0.45f);

        shootCooldown -= Time.deltaTime;
        skillCooldown -= Time.deltaTime;

        if (gap < 1.55f && behind && shootCooldown <= 0f)
        {
            shootCooldown = 0.9f;
            passNext = !passNext;
            if (passNext)
            {
                // Stick pointed straight at the goal: whatever the pass does, it
                // has to agree with that direction.
                Controls.Joy = new Vector2(1f, 0f);
                Controls.PassQueued = true;
            }
            else
            {
                Controls.ShootQueued = true;
            }
        }
        else if (gap > 3.5f && skillCooldown <= 0f && Random.value < 0.02f)
        {
            skillCooldown = 2.5f;
            Controls.SkillQueued = true;
        }
    }

    // ---------- watchdog ----------

    void WatchFalls()
    {
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] side = t == 0 ? g.home : g.away;
            if (side == null) continue;
            for (int i = 0; i < side.Length; i++)
            {
                if (side[i] == null) continue;
                int k = t * GameBootstrap.TeamSize + i;
                if (k >= fellFlag.Length) continue;
                float y = side[i].transform.position.y;
                if (y < -1f && !fellFlag[k])
                {
                    fellFlag[k] = true;
                    fellEvents++;
                    Debug.Log("FELL who=" + side[i].name + " y=" + y.ToString("F1") +
                              " xz=" + side[i].transform.position.x.ToString("F1") + "," +
                              side[i].transform.position.z.ToString("F1") + " t=" + runTime.ToString("F0"));
                }
                else if (y > -1f) fellFlag[k] = false;
            }
        }
    }

    void Watch(float dt)
    {
        if (g.ball == null || !g.started) return;
        // Exercise the PRESS button the way a thumb would: when the ball is out
        // of the controlled player's reach, send the other man at it.
        pressClock += Time.fixedDeltaTime;
        if (pressClock > 9f && g.active != null)
        {
            float gap = GameBootstrap.Flat(g.ball.position - g.active.transform.position);
            if (gap > 8f)
            {
                Controls.PressQueued = true;
                pressClock = 0f;
            }
        }

        WatchFalls();

        // ball pinned: still on the ground with two or more bodies on it
        float ballSpeed = g.Speed();
        Vector3 bp = g.ball.position;
        bool inGoal = Mathf.Abs(bp.x) > GameBootstrap.GoalLineX;
        if (ballSpeed < 0.30f && !inGoal)
        {
            ballStillTime += dt;
            if (ballStillTime > 1.5f)
            {
                int close = 0;
                string names = "";
                for (int t = 0; t < 2; t++)
                {
                    PlayerController[] team = t == 0 ? g.home : g.away;
                    for (int i = 0; i < team.Length; i++)
                    {
                        if (team[i] == null) continue;
                        if (GameBootstrap.Flat(team[i].transform.position - bp) < 1.25f)
                        {
                            close++;
                            names += team[i].name + " ";
                        }
                    }
                }
                if (close >= 2)
                {
                    if (!pinchOpen) pinchEvents++;
                    pinchOpen = true;
                    Debug.Log("STUCK_BALL_PIN t=" + runTime.ToString("F1") + " ball=" + GameBootstrap.Fmt(bp) +
                              " speed=" + ballSpeed.ToString("F2") + " bodies=" + close + " who=" + names.Trim());
                }
                else if (close == 0)
                {
                    unreachableEvents++;
                    Debug.Log("STUCK_BALL_UNREACHABLE t=" + runTime.ToString("F1") + " ball=" + GameBootstrap.Fmt(bp));
                }
                ballStillTime = -4f;
            }
        }
        else
        {
            ballStillTime = 0f;
            if (ballSpeed > 0.6f) pinchOpen = false;
        }

        // players that cannot move, or that end up outside the cage
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? g.home : g.away;
            for (int i = 0; i < team.Length; i++)
            {
                PlayerController p = team[i];
                if (p == null) continue;
                int idx = t * GameBootstrap.TeamSize + i;
                Vector3 pos = p.transform.position;
                float moved = Vector3.Distance(pos, lastPos[idx]);
                lastPos[idx] = pos;

                bool trying = (p == g.active && Controls.Joy.sqrMagnitude > 0.2f);
                // An AI standing still is only a fault when the ball is close
                // enough that he should be chasing it. A keeper on his line is
                // not stuck, and counting him made this number useless.
                bool shouldChase = p.IsAi && g.ball != null &&
                                   Vector3.Distance(pos, g.ball.position) < 5f;
                if (moved < 0.02f && (trying || shouldChase))
                {
                    stillTime[idx] += dt;
                    if (stillTime[idx] > 2.0f && stillTime[idx] < 2.1f)
                    {
                        stuckEvents++;
                        Debug.Log("STUCK_PLAYER t=" + runTime.ToString("F1") + " who=" + p.name +
                                  " pos=" + GameBootstrap.Fmt(pos) + " trying=" + trying);
                    }
                }
                else stillTime[idx] = 0f;

                if (Mathf.Abs(pos.x) > GameBootstrap.FieldHalfLength + 0.6f ||
                    Mathf.Abs(pos.z) > GameBootstrap.FieldHalfWidth + 0.6f ||
                    pos.y < -0.4f || pos.y > 3.2f)
                {
                    if (stillTime[idx] >= 0f)
                    {
                        escapeEvents++;
                        Debug.Log("PLAYER_OUT_OF_CAGE t=" + runTime.ToString("F1") + " who=" + p.name +
                                  " pos=" + GameBootstrap.Fmt(pos));
                        stillTime[idx] = -1f;
                    }
                }
            }
        }

        if (Mathf.Abs(bp.x) > GameBootstrap.FieldHalfLength + 1.6f ||
            Mathf.Abs(bp.z) > GameBootstrap.FieldHalfWidth + 1.6f || bp.y < -1f)
        {
            escapeEvents++;
            Debug.Log("BALL_OUT_OF_CAGE t=" + runTime.ToString("F1") + " ball=" + GameBootstrap.Fmt(bp));
        }
    }
}
