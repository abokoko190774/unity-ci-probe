using UnityEngine;

// Unity 6 renamed velocity -> linearVelocity and drag -> linearDamping. These
// helpers keep the call sites short and in one place.
public static class Rb
{
    public static Vector3 GetVelocity(Rigidbody rb)
    {
        if (rb == null) return Vector3.zero;
        return rb.linearVelocity;
    }

    public static void SetVelocity(Rigidbody rb, Vector3 v)
    {
        if (rb == null) return;
        rb.linearVelocity = v;
    }

    public static void SetDamping(Rigidbody rb, float linear, float angular)
    {
        if (rb == null) return;
        rb.linearDamping = linear;
        rb.angularDamping = angular;
    }
}
