using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public const float Speed = 6.0f;
    public const float AiSpeed = 4.2f;
    public const float JumpSpeed = 5.0f;
    public const float KickReach = 1.0f;

    GameBootstrap game;
    Rigidbody rb;
    bool ai;
    int slot;
    float kickCooldown;
    float aiTimer;

    public void Init(GameBootstrap g, Rigidbody body, bool isAi, int playerSlot)
    {
        game = g;
        rb = body;
        ai = isAi;
        slot = playerSlot;
    }

    public void ResetTo(Vector3 p)
    {
        transform.position = p;
        if (rb != null)
        {
            Rb.SetVelocity(rb, Vector3.zero);
            rb.angularVelocity = Vector3.zero;
        }
        kickCooldown = 0f;
    }

    bool Grounded()
    {
        return Physics.Raycast(transform.position + Vector3.down * 0.60f, Vector3.down, 0.45f);
    }

    void FixedUpdate()
    {
        if (rb == null || game == null) return;
        float dt = Time.fixedDeltaTime;
        kickCooldown -= dt;

        float vx = 0f;
        bool wantJump = false;
        bool wantKick = false;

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
                float target = game.AwaySlotX(slot);
                float dx = target - transform.position.x;
                if (Mathf.Abs(dx) > 0.25f) vx = Mathf.Sign(dx) * AiSpeed;
                float ballGap = Mathf.Abs(game.ball.position.x - transform.position.x);
                // The CPU hesitates before shooting, so a 3v3 cage stays winnable.
                if (ballGap < KickReach && kickCooldown <= 0f && aiTimer < 0.9f) wantKick = true;
            }
        }
        else if (game.active == this)
        {
            if (Controls.Left) vx -= Speed;
            if (Controls.Right) vx += Speed;
            if (Controls.JumpQueued)
            {
                Controls.JumpQueued = false;
                wantJump = true;
            }
            if (Controls.KickQueued)
            {
                Controls.KickQueued = false;
                wantKick = true;
            }
        }
        else
        {
            if (game.phase == "play")
            {
                float target = game.HomeSlotX(slot);
                float dx = target - transform.position.x;
                if (Mathf.Abs(dx) > 0.35f) vx = Mathf.Sign(dx) * AiSpeed * 0.9f;
            }
        }

        Vector3 v = Rb.GetVelocity(rb);
        v.x = vx;
        v.z = 0f;
        if (wantJump && Grounded() && v.y < 0.5f) v.y = JumpSpeed;
        Rb.SetVelocity(rb, v);

        if (wantKick) TryKick();
    }

    void TryKick()
    {
        if (game == null || game.ball == null) return;
        if (game.phase != "play") return;
        if (kickCooldown > 0f) return;

        Vector3 bp = game.ball.position;
        Vector3 me = transform.position;
        float dx = bp.x - me.x;
        float dy = bp.y - me.y;
        if (Mathf.Abs(dx) > KickReach || Mathf.Abs(dy) > 1.3f) return;

        // Kick the ball away from the player: if he has run past it, the ball still
        // goes forwards instead of being pushed into his own body.
        float dir = Mathf.Sign(bp.x - me.x);
        if (Mathf.Abs(bp.x - me.x) < 0.01f) dir = ai ? -1f : 1f;
        // A flat, hard shot: the ball stays low enough to go in under a 2.44 m bar.
        Vector3 impulse = new Vector3(dir * 7.5f, 1.0f, 0f);
        game.ball.AddForce(impulse, ForceMode.Impulse);
        kickCooldown = ai ? 1.4f : 0.5f;
        Debug.Log("KICK by=" + (ai ? "opponent" : "player") + " impulse=" + GameBootstrap.Fmt(impulse) +
                  " ballPos=" + GameBootstrap.Fmt(bp) + " ballSpeedBefore=" + game.Speed().ToString("F2"));
    }
}
