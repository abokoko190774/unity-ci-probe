using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public const float Speed = 5.4f;
    public const float AiSpeed = 4.3f;
    public const float JumpSpeed = 5.2f;
    public const float KickReach = 1.3f;

    GameBootstrap game;
    Rigidbody rb;
    bool ai;
    float kickCooldown;
    float aiTimer;

    public void Init(GameBootstrap g, Rigidbody body, bool isAi)
    {
        game = g;
        rb = body;
        ai = isAi;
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
        return Physics.Raycast(transform.position + Vector3.down * 0.60f, Vector3.down, 0.40f);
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
                aiTimer = 1.2f;
                if (Random.value < 0.25f && Grounded()) wantJump = true;
            }
            if (game.phase == "play")
            {
                float dx = game.ball.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.85f) vx = Mathf.Sign(dx) * AiSpeed;
                if (Mathf.Abs(dx) < KickReach * 0.85f && kickCooldown <= 0f) wantKick = true;
            }
        }
        else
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
        if (Mathf.Abs(dx) > KickReach || Mathf.Abs(dy) > 1.5f) return;

        float dir = ai ? -1f : 1f;
        Vector3 impulse = new Vector3(dir * 6.6f, 1.8f, 0f);
        game.ball.AddForce(impulse, ForceMode.Impulse);
        kickCooldown = 0.5f;
        Debug.Log("KICK by=" + (ai ? "opponent" : "player") + " impulse=" + GameBootstrap.Fmt(impulse) +
                  " ballPos=" + GameBootstrap.Fmt(bp) + " ballSpeedBefore=" + game.Speed().ToString("F2"));
    }
}
