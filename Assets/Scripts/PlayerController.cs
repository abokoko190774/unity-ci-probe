using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public const float Speed = 6.6f;
    public const float AiSpeed = 4.8f;
    // The tournament climbs a round at a time; this is the only thing that
    // climbs. One means a quick match, exactly as before.
    public static float Pace = 1f;
    public const float JumpSpeed = 5.0f;
    public const float KickReach = 1.6f;
    public const float LaneSpeed = 5.0f;

    public bool JustKicked;

    GameBootstrap game;
    Rigidbody rb;
    bool ai;
    int slot;
    float kickCooldown;
    float aiTimer;
    float dashTimer;
    float dashCooldown;
    Vector3 dashDir = Vector3.forward;
    float passCooldown;
    float pressTimer;

    public bool Dashing { get { return dashTimer > 0f; } }

    // The PRESS button hands this player the ball for a moment: he runs straight
    // at it instead of holding his lane. Tapping it when an opponent has the ball
    // therefore presses the man, and tapping it when the ball is loose and far
    // away sends him to collect it.
    public void PressFor(float seconds)
    {
        pressTimer = seconds;
    }

    public void Init(GameBootstrap g, Rigidbody body, bool isAi, int playerSlot)
    {
        game = g;
        rb = body;
        ai = isAi;
        slot = playerSlot;
    }

    public void ResetTo(Vector3 p)
    {
        if (rb != null)
        {
            Rb.SetVelocity(rb, Vector3.zero);
            rb.angularVelocity = Vector3.zero;
            rb.position = p;
        }
        transform.position = p;
        kickCooldown = 0f;
    }

    public bool IsAi { get { return ai; } }

    // The separation pass needs the body, and it must not reach inside the
    // controller for it.
    public Rigidbody Body { get { return rb; } }

    public int Slot { get { return slot; } }
    public int RosterIndex;

    Roster.Entry stats;
    public Roster.Entry Stats
    {
        get
        {
            if (stats == null) stats = Roster.For(RosterIndex);
            return stats != null ? stats : Roster.Default;
        }
    }

    // The roster shapes each side, it does not replace the human/AI difference:
    // the base speed is still 6.0 for the player and 4.2 for the AI, and a
    // player's multiplier is applied on top of his side's base.
    float TopSpeed { get { return Speed * Stats.Speed; } }
    float AiPace { get { return AiSpeed * Pace * Stats.Speed; } }
    float LanePace { get { return LaneSpeed * Stats.Speed; } }

    public Vector3 FacingDir()
    {
        Vector3 v = rb != null ? Rb.GetVelocity(rb) : Vector3.zero;
        v.y = 0f;
        if (v.sqrMagnitude > 0.36f) return v.normalized;
        return ai ? new Vector3(-1f, 0f, 0f) : new Vector3(1f, 0f, 0f);
    }

    // The instantaneous direction of travel, or zero when he is not moving. Kept
    // separate from FacingDir() so a log can compare the body's angle, the velocity's
    // angle and the average movement over the sample without any of them standing in
    // for another.
    public Vector3 VelocityDir()
    {
        Vector3 v = rb != null ? Rb.GetVelocity(rb) : Vector3.zero;
        v.y = 0f;
        return v.sqrMagnitude > 0.04f ? v.normalized : Vector3.zero;
    }

    public float PlanarSpeed()
    {
        if (rb == null) return 0f;
        Vector3 v = Rb.GetVelocity(rb);
        return Mathf.Sqrt(v.x * v.x + v.z * v.z);
    }

    public bool IsAirborne()
    {
        return rb != null && transform.position.y > 1.05f;
    }

    bool Grounded()
    {
        return Physics.Raycast(transform.position + Vector3.down * 0.60f, Vector3.down, 0.45f);
    }

    // The court is a real 7v7 shape: every player owns a lane across the width,
    // and whoever is closest to the ball leaves his lane to go and meet it.
    float LaneTargetZ(bool chasing)
    {
        float half = GameBootstrap.FieldHalfWidth - 1.0f;
        if (chasing) return Mathf.Clamp(game.ball.position.z, -half, half);
        return Mathf.Clamp(ai ? game.AwaySlotZ(slot) : game.HomeSlotZ(slot), -half, half);
    }

    void FixedUpdate()
    {
        if (rb == null || game == null) return;
        float dt = Time.fixedDeltaTime;
        kickCooldown -= dt;

        float vx = 0f;
        float vz = 0f;
        bool wantJump = false;
        bool wantKick = false;
        bool wantPass = false;
        bool wantSkill = false;

        if (ai)
        {
            aiTimer -= dt;
            if (aiTimer <= 0f)
            {
                aiTimer = 1.4f;
                if (Random.value < 0.2f && Grounded()) wantJump = true;
            }
            if (game.phase == "play")
            {
                float target;
                float tz;
                if (GameBootstrap.IsKeeperSlot(slot))
                {
                    target = game.KeeperX(true);
                    tz = game.KeeperZ();
                }
                else if (game.IsChaser(true, this))
                {
                    target = Mathf.Clamp(game.ball.position.x, -GameBootstrap.GoalLineX + 1f, GameBootstrap.GoalLineX - 1f);
                    tz = LaneTargetZ(true);
                }
                else
                {
                    // Hold the shape. This used to send every non-chaser to the same two
                    // points - the ball's x minus 4.5, and a lane 4.2 the far side of the
                    // ball - so six men shared two targets and the team drew itself as a
                    // queue beside the ball. Each slot already owns a depth and a lane;
                    // this is the branch that was not using them.
                    target = ai ? game.AwaySlotX(slot) : game.HomeSlotX(slot);
                    tz = LaneTargetZ(false);
                }
                float dx = target - transform.position.x;
                if (Mathf.Abs(dx) > 0.25f) vx = Mathf.Sign(dx) * AiPace;
                float dz = tz - transform.position.z;
                if (Mathf.Abs(dz) > 0.12f) vz = Mathf.Sign(dz) * AiPace;
                float ballGap = GameBootstrap.Flat(game.ball.position - transform.position);
                // The CPU hesitates before shooting, so a cage match stays winnable,
                // and looks for a pass when a team mate is better placed.
                if (ballGap < KickReach && kickCooldown <= 0f)
                {
                    if (aiTimer > 0.9f && game.NearestTeammateAhead(this, true) != null) wantPass = true;
                    else if (aiTimer < 0.6f) wantKick = true;
                }
            }
        }
        else if (game.active == this)
        {
            Vector2 joy = Controls.Joy;
            bool steering = joy.sqrMagnitude > 0.03f;
            if (steering)
            {
                vx = Mathf.Clamp(joy.x, -1f, 1f) * TopSpeed;
                vz = Mathf.Clamp(joy.y, -1f, 1f) * TopSpeed;
            }
            else
            {
                // Hands off the stick: he drifts back onto the ball's lane, so a
                // beginner still finds himself near the play.
                float dz = LaneTargetZ(true) - transform.position.z;
                if (Mathf.Abs(dz) > 0.08f) vz = Mathf.Sign(dz) * Mathf.Min(LanePace, Mathf.Abs(dz) * 6f);
            }
            if (Controls.ShootQueued) { Controls.ShootQueued = false; wantKick = true; }
            if (Controls.PassQueued) { Controls.PassQueued = false; wantPass = true; }
            if (Controls.SkillQueued) { Controls.SkillQueued = false; wantSkill = true; }
            if (Controls.PressQueued) { Controls.PressQueued = false; game.PressTeammate(); }

            // Close control: slow down as you reach the ball, so you can kick it
            // instead of running straight past it.
            if (GameBootstrap.Flat(game.ball.position - transform.position) < 1.2f)
            {
                vx *= 0.65f;
                vz *= 0.65f;
            }
        }
        else
        {
            if (pressTimer > 0f)
            {
                pressTimer -= dt;
                float px = Mathf.Clamp(game.ball.position.x, -GameBootstrap.GoalLineX + 1f, GameBootstrap.GoalLineX - 1f);
                float pz = Mathf.Clamp(game.ball.position.z, -GameBootstrap.FieldHalfWidth + 0.8f, GameBootstrap.FieldHalfWidth - 0.8f);
                float pdx = px - transform.position.x;
                if (Mathf.Abs(pdx) > 0.2f) vx = Mathf.Sign(pdx) * AiPace * 1.25f;
                float pdz = pz - transform.position.z;
                if (Mathf.Abs(pdz) > 0.2f) vz = Mathf.Sign(pdz) * AiPace * 1.25f;
            }
            else if (game.phase == "play")
            {
                float target;
                float tz;
                if (GameBootstrap.IsKeeperSlot(slot))
                {
                    target = game.KeeperX(false);
                    tz = game.KeeperZ();
                }
                else if (game.IsChaser(false, this))
                {
                    target = Mathf.Clamp(game.ball.position.x, -GameBootstrap.GoalLineX + 1f, GameBootstrap.GoalLineX - 1f);
                    tz = LaneTargetZ(true);
                }
                else
                {
                    // The same shape for the men who are not the human's: his team mates
                    // hold their own lanes instead of stacking behind the ball.
                    target = game.HomeSlotX(slot);
                    tz = LaneTargetZ(false);
                }
                float dx = target - transform.position.x;
                if (Mathf.Abs(dx) > 0.35f) vx = Mathf.Sign(dx) * AiPace * 0.9f;
                float dz = tz - transform.position.z;
                if (Mathf.Abs(dz) > 0.15f) vz = Mathf.Sign(dz) * AiPace * 0.8f;
            }
        }

        // Skill move: a short burst of pace in the direction he is facing or the
        // way the stick is pushed. Feels like a step past the defender.
        dashCooldown -= dt;
        passCooldown -= dt;
        if (wantSkill && dashCooldown <= 0f)
        {
            Vector2 jd = Controls.Joy;
            Vector3 d = jd.sqrMagnitude > 0.03f ? new Vector3(jd.x, 0f, jd.y).normalized : FacingDir();
            dashDir = d;
            dashTimer = Stats.DashTime;
            dashCooldown = Stats.DashCooldown;
            if (Sfx.I != null) Sfx.I.Step();
            Debug.Log("SKILL dash dir=" + GameBootstrap.Fmt(dashDir));
        }
        if (dashTimer > 0f)
        {
            dashTimer -= dt;
            vx = dashDir.x * Stats.DashSpeed;
            vz = dashDir.z * Stats.DashSpeed;
        }

        Vector3 v = Rb.GetVelocity(rb);
        // Weight. The old 26 m/s2 reached full pace in a quarter of a second and
        // shed it just as fast, which reads as a marker being moved rather than a
        // man running: he turned on a coin and stopped dead. Getting going is
        // slower, and letting go of the stick is slower still, so he carries a
        // little of his own momentum into a turn and coasts to a stop.
        bool asking = Mathf.Abs(vx) > 0.01f || Mathf.Abs(vz) > 0.01f;
        // Per player now: صاروخ gets going in a stride, صخرة takes a moment to
        // shift his weight. The dash still overrides both.
        float accel = dashTimer > 0f ? 60f : (asking ? 21f : 13f) * Stats.Accel;
        v.x = Mathf.MoveTowards(v.x, vx, accel * dt);
        v.z = Mathf.MoveTowards(v.z, vz, accel * dt);
        if (wantJump && Grounded() && v.y < 0.5f) v.y = JumpSpeed;
        Rb.SetVelocity(rb, v);

        // A keeper who only stands there is a cone. If the ball reaches him he
        // clears it upfield, away from his own goal, rather than watching it roll
        // past. This is the only thing a keeper does in open play besides hold his
        // line, and it is what makes having one worth the slot.
        if (GameBootstrap.IsKeeperSlot(slot) && game.phase == "play" && kickCooldown <= 0f)
        {
            float keeperGap = GameBootstrap.Flat(game.ball.position - transform.position);
            if (keeperGap < 2.0f)
            {
                float clearSign = ai ? -1f : 1f;
                Vector3 clear = new Vector3(clearSign * 11f, 2.0f, Random.Range(-3.5f, 3.5f));
                game.ball.AddForce(clear, ForceMode.Impulse);
                game.lastTouchPlayer = !ai;
                JustKicked = true;
                kickCooldown = 0.8f;
                if (Sfx.I != null) Sfx.I.Kick(6f);
                Debug.Log("KEEPER_CLEAR by=" + (ai ? "opponent" : "player") +
                          " ballPos=" + GameBootstrap.Fmt(game.ball.position));
            }
        }

        if (wantPass) TryPass();
        if (wantKick) TryKick();
    }

    // A firm ground pass to the nearest team mate ahead of the ball. With nobody
    // ahead it is played into the space in front instead, so the button always
    // does something visible.
    void TryPass()
    {
        if (game == null || game.ball == null) return;
        if (game.phase != "play") return;
        if (passCooldown > 0f) return;

        Vector3 bp = game.ball.position;
        Vector3 me = transform.position;
        if (Mathf.Abs(bp.x - me.x) > KickReach || Mathf.Abs(bp.z - me.z) > KickReach) return;
        if (Mathf.Abs(bp.y - me.y) > 1.3f) return;

        float goalSign = ai ? -1f : 1f;

        // Where he is pushing. The pass used to ignore this completely, so a
        // player running at the goal could play the ball square across the pitch
        // because that is where the nominally-ahead team mate happened to be.
        Vector3 want = Vector3.zero;
        if (!ai)
        {
            Vector2 joy = Controls.Joy;
            if (joy.sqrMagnitude > 0.09f) want = new Vector3(joy.x, 0f, joy.y).normalized;
        }
        else
        {
            want = FacingDir();
        }

        PlayerController mate = game.NearestTeammateToward(this, ai, want, bp);
        Vector3 dir;
        if (mate != null)
        {
            Vector3 to = mate.transform.position - bp;
            to.y = 0f;
            dir = to.sqrMagnitude > 0.01f ? to.normalized : want;
        }
        else
        {
            dir = want.sqrMagnitude > 0.01f ? want : new Vector3(goalSign, 0f, 0f);
        }
        if (dir.sqrMagnitude < 0.01f) dir = new Vector3(goalSign, 0f, 0f);
        dir.Normalize();

        Vector3 impulse = new Vector3(dir.x * 4.8f, 0.10f, dir.z * 4.8f);
        game.ball.AddForce(impulse, ForceMode.Impulse);
        game.lastTouchPlayer = !ai;
        JustKicked = true;
        passCooldown = ai ? 1.4f : 0.45f;
        kickCooldown = ai ? 1.4f : 0.45f;
        if (Sfx.I != null) Sfx.I.Kick(4.8f);
        // align is the number that proves it: the cosine between where the pass
        // went and where the player was pushing. Negative is a pass played behind
        // him, which is the thing he complained about.
        float align = want.sqrMagnitude > 0.01f ? Vector3.Dot(dir, want) : 1f;
        Debug.Log("PASS by=" + (ai ? "opponent" : "player") + " to=" + (mate != null ? ("slot" + mate.Slot) : "space") +
                  " ballPos=" + GameBootstrap.Fmt(bp) + " dir=" + GameBootstrap.Fmt(dir) +
                  " want=" + GameBootstrap.Fmt(want) + " align=" + align.ToString("F2") +
                  (align < 0f ? " BACKPASS" : ""));
    }

    void TryKick()
    {
        if (game == null || game.ball == null) return;
        if (game.phase != "play") return;
        if (kickCooldown > 0f) return;

        Vector3 bp = game.ball.position;
        Vector3 me = transform.position;
        float dx = bp.x - me.x;
        float dz = bp.z - me.z;
        if (Mathf.Abs(dx) > KickReach || Mathf.Abs(dz) > KickReach) return;
        if (Mathf.Abs(bp.y - me.y) > 1.3f) return;

        float goalSign = ai ? -1f : 1f;

        // Aim at the corner of the goal away from the nearest defender, so a shot
        // beats the man in front of the ball instead of hitting him.
        float aimZ = game.OpenGoalCornerZ(goalSign, bp, me.z);
        Vector3 aim = new Vector3(goalSign * (GameBootstrap.GoalLineX - 0.3f), 0.2f, aimZ);
        Vector3 dir = aim - bp;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = new Vector3(goalSign, 0f, 0f);
        dir.Normalize();

        // If the kicker has run past the ball he is standing between ball and goal;
        // kicking forwards would only push the ball into his own body, so he pokes
        // it sideways and the chase continues.
        bool goalSide = Mathf.Sign(bp.x - me.x) != goalSign;
        if (goalSide && Mathf.Abs(dz) < 0.45f && Mathf.Abs(dx) > 0.05f)
        {
            // He is standing between the ball and the goal, so a shot would go
            // into his own legs. Poke the ball straight across the court instead:
            // never backwards, which near his own line is an own goal.
            float side = dz >= 0f ? 1f : -1f;
            dir = new Vector3(0f, 0f, side);
            dir *= 0.8f;
        }

        // Where the player is pushing decides where the shot goes, and how far off the
        // goal's centre he is pushing decides the spin: push across the ball and it bends
        // back towards the goal, push straight and it goes straight. The opponent has no
        // stick, so his shot stays the corner he picked and carries a little side spin of
        // its own, which is what makes his shots worth closing down.
        float sideSpin = 0f;
        if (!ai)
        {
            Vector2 joy = Controls.Joy;
            if (joy.sqrMagnitude > 0.09f)
            {
                Vector3 want = new Vector3(joy.x, 0f, joy.y).normalized;
                // Kept forward-facing: a shot is never played backwards off the stick.
                if (Vector3.Dot(want, new Vector3(goalSign, 0f, 0f)) > -0.2f)
                {
                    float off = Vector3.SignedAngle(new Vector3(goalSign, 0f, 0f), want, Vector3.up);
                    dir = Vector3.RotateTowards(dir, want, Mathf.Abs(off) * Mathf.Deg2Rad, 0f);
                    if (dir.sqrMagnitude < 1e-4f) dir = want;
                    dir.Normalize();
                    sideSpin = Mathf.Clamp(-off * 0.22f, -9f, 9f);
                }
            }
        }
        else
        {
            sideSpin = Mathf.Clamp((aimZ - bp.z) * 1.6f, -7f, 7f);
        }

        // A flat, hard shot: the ball stays low enough to go in under the bar.
        float power = (ai ? 4.2f : 6.2f) * Stats.Shot;
        Vector3 impulse = new Vector3(dir.x * power, 0.32f, dir.z * power);
        BallPhysics.Strike(game.ball, impulse, sideSpin, -1.2f);
        game.lastTouchPlayer = !ai;
        JustKicked = true;
        if (Sfx.I != null) Sfx.I.Kick(power);
        kickCooldown = ai ? 2.2f : 0.5f;
        Debug.Log("SHOT by=" + (ai ? "opponent" : "player") + " impulse=" + GameBootstrap.Fmt(impulse) +
                  " dir=" + GameBootstrap.Fmt(dir) + " side=" + sideSpin.ToString("F1") +
                  " ballPos=" + GameBootstrap.Fmt(bp) + " ballSpeedBefore=" + game.Speed().ToString("F2"));
    }
}
