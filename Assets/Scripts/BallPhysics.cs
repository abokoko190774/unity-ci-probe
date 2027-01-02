using UnityEngine;

// The ball's flight: spin, and the curve spin puts on it.
//
// Before this the ball was a rigidbody with gravity, drag and a bounce material, which is a
// ball that can be struck hard and in a direction but not one that can be bent. A struck
// ball with spin curves because the air on the spinning side moves faster than the air on
// the other, so the pressure is lower on that side and the ball is pushed towards it: the
// Magnus force, which is the cross product of the spin axis and the velocity.
//
// This is that force, and nothing else. Mass, gravity, drag, friction and the bounce
// materials stay exactly as they were - they are the same ball the goal test proved.
public class BallPhysics : MonoBehaviour
{
    public Rigidbody rb;

    // Newtons per (radian per second) per (metre per second). A ball struck at 18 m/s with
    // 12 rad/s of side spin bends about a metre over half a second at this value, which is
    // the difference between a shot that goes round a defender and one that does not.
    public const float Magnus = 0.020f;

    // Above this the curve stops being a curve and becomes a banana, so the force is capped
    // rather than letting a mistyped spin value fling the ball off the pitch.
    const float MagnusCap = 9f;

    void FixedUpdate()
    {
        if (rb == null) return;
        Vector3 w = rb.angularVelocity;
        Vector3 v = rb.linearVelocity;
        if (w.sqrMagnitude < 0.01f || v.sqrMagnitude < 0.01f) return;
        Vector3 f = Vector3.Cross(w, v) * Magnus;
        if (f.magnitude > MagnusCap) f = f.normalized * MagnusCap;
        rb.AddForce(f, ForceMode.Force);
    }

    // Struck: an impulse along the shot, and the spin the strike puts on it.
    // sideSpin is about the vertical axis, so positive bends the ball to the striker's left;
    // topSpin is about the axis across the shot, so positive dips the ball.
    public static void Strike(Rigidbody ball, Vector3 impulse, float sideSpin, float topSpin)
    {
        if (ball == null) return;
        ball.AddForce(impulse, ForceMode.Impulse);
        Vector3 along = new Vector3(impulse.x, 0f, impulse.z);
        if (along.sqrMagnitude < 1e-4f) along = Vector3.forward;
        along.Normalize();
        Vector3 across = Vector3.Cross(Vector3.up, along).normalized;
        ball.angularVelocity = Vector3.up * sideSpin + across * topSpin;
        Debug.Log("STRIKE impulse=" + GameBootstrap.Fmt(impulse) +
                  " side=" + sideSpin.ToString("F1") + " top=" + topSpin.ToString("F1") +
                  " spinAxis=" + ball.angularVelocity.ToString("F1"));
    }
}
