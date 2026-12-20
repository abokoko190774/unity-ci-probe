using System.Reflection;
using UnityEngine;

// Thin wrapper over the Rigidbody velocity/damping members. Unity 6 renamed
// velocity -> linearVelocity and drag -> linearDamping while keeping the old
// names as deprecated aliases; looking them up at runtime keeps this code
// compiling and running on either spelling.
public static class Rb
{
    static PropertyInfo velProp;
    static PropertyInfo linDampProp;
    static PropertyInfo angDampProp;
    static bool init;

    static void Init()
    {
        if (init) return;
        init = true;
        System.Type t = typeof(Rigidbody);
        velProp = t.GetProperty("linearVelocity");
        if (velProp == null) velProp = t.GetProperty("velocity");
        linDampProp = t.GetProperty("linearDamping");
        if (linDampProp == null) linDampProp = t.GetProperty("drag");
        angDampProp = t.GetProperty("angularDamping");
        if (angDampProp == null) angDampProp = t.GetProperty("angularDrag");
    }

    public static Vector3 GetVelocity(Rigidbody rb)
    {
        Init();
        if (rb == null || velProp == null) return Vector3.zero;
        object v = velProp.GetValue(rb);
        return v is Vector3 ? (Vector3)v : Vector3.zero;
    }

    public static void SetVelocity(Rigidbody rb, Vector3 v)
    {
        Init();
        if (rb == null || velProp == null) return;
        velProp.SetValue(rb, v);
    }

    public static void SetDamping(Rigidbody rb, float linear, float angular)
    {
        Init();
        if (rb == null) return;
        if (linDampProp != null) linDampProp.SetValue(rb, linear);
        if (angDampProp != null) angDampProp.SetValue(rb, angular);
    }
}
