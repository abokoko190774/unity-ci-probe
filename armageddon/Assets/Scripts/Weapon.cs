using UnityEngine;

public class Weapon : MonoBehaviour
{
    public int mag = 30;
    public int magSize = 30;
    public int reserve = 210;
    public float rpm = 620f;
    public float damage = 26f;
    public float recoil = 1.1f;

    Transform camT;
    Transform model;
    Vector3 rootBase;
    static Material sleeveMat, gloveMat;
    Camera vmCam;
    float nextFrameLog;
    // Rifle length in metres, cycled once per run so one emulator pass shows
    // three framings and the last one is what the player keeps. The old set
    // was 24/28/32 cm and the 28 cm frame (01c of run 51759623420) was a wall
    // of gun across half the screen, because the stock sat between the lens
    // and the mount rather than in front of it.
    // Three framings, one per capture, so a single emulator run shows three
    // ways to hold the rifle instead of three lengths of the same sliver. The
    // last one is what the player keeps.
    static readonly float[] VarLen = { 0.44f, 0.44f, 0.42f };
    static readonly Vector3[] VarPos =
    {
        new Vector3(0.10f, -0.12f, 0.42f),
        new Vector3(0.10f, -0.12f, 0.42f),
        new Vector3(0.085f, -0.115f, 0.38f),
    };
    static readonly Vector3[] VarRot =
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(-6f, -8f, 0f),
        new Vector3(-4f, -12f, -3f),
    };
    Vector3 unitCentre;
    int candidate = 0;
    float nextCandidateAt;
    float fitLen = 1f;
    bool cycling;
    bool cycleStarted;
    Light flash;
    float nextShot;
    float recoilKick;
    AudioSource audioSrc;
    AudioClip shotClip, reloadClip;

    public static Weapon Build(Transform owner, Transform cam)
    {
        // Dedicated viewmodel camera on its own layer with a narrow FOV. This is
        // how an FPS solves the perspective fight: the rifle is framed in its
        // own view instead of being squeezed into a 74 degree world camera.
        const int ViewLayer = 8;
        var vmGo = new GameObject("ViewModelCam");
        vmGo.transform.SetParent(cam, false);
        vmGo.transform.localPosition = Vector3.zero;
        vmGo.transform.localRotation = Quaternion.identity;
        var vm = vmGo.AddComponent<Camera>();
        vm.clearFlags = CameraClearFlags.Depth;
        vm.cullingMask = 1 << ViewLayer;
        vm.fieldOfView = 45f;
        vm.nearClipPlane = 0.01f;
        vm.farClipPlane = 12f;
        var mainCam = cam.GetComponent<Camera>();
        if (mainCam != null)
        {
            vm.depth = mainCam.depth + 1f;
            mainCam.cullingMask &= ~(1 << ViewLayer);
        }
        else
        {
            vm.depth = 1f;
        }

        var root = new GameObject("Weapon");
        var w = root.AddComponent<Weapon>();
        w.camT = cam;
        w.vmCam = vm;
        root.layer = ViewLayer;
        root.transform.SetParent(vmGo.transform, false);
        // The rifle has to be in the frame at a glance. At 0.22 right and 0.20
        // down on a 45 degree view camera the mount sat off the bottom edge, so
        // only a barrel sliver showed at the corner under the FIRE button and
        // the player could not tell he was holding anything. The mount is now
        // inside the frame, tilted so the receiver side is readable.
        int keep = VarLen.Length - 1;
        root.transform.localPosition = VarPos[keep];
        root.transform.localRotation = Quaternion.Euler(VarRot[keep]);
        Debug.Log("VIEWMODEL_CAM fov=45 layer=" + ViewLayer);

        var prefab = Resources.Load<GameObject>("models/rifle");
        if (prefab != null)
        {
            var m = Instantiate(prefab, root.transform);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one;
            w.model = m.transform;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

            // The import's own axes are unknown, so align its longest axis to
            // the camera's forward axis (+Z) before anything else. Without this
            // a rifle modelled upright stands in the frame like a pole.
            Bounds lb = BoundsIn(m.transform, root.transform);
            Vector3 sz = lb.size;
            Vector3 axisLocal = Vector3.forward;
            if (sz.y >= sz.x && sz.y >= sz.z)
            {
                // +90 about X maps +Y onto +Z. -90 would send the barrel
                // backwards at the lens, which is what it did.
                m.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                axisLocal = Vector3.up;
            }
            else if (sz.x >= sz.z)
            {
                // -90 about Y maps +X onto +Z.
                m.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                axisLocal = Vector3.right;
            }

            var rends = m.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds lb2 = BoundsIn(m.transform, root.transform);
                float len = Mathf.Max(0.01f, lb2.size.z);
                w.fitLen = len;
                float scale0 = VarLen[0] / len;
                m.transform.localScale = Vector3.one * scale0;
                Bounds lb3 = BoundsIn(m.transform, root.transform);
                // The whole rifle belongs in FRONT of the mount: the stock end
                // at the root, the barrel running away from the lens. Centring
                // the model on the root put half the gun between the lens and
                // the mount, and the near end was magnified into a wall.
                w.unitCentre = lb3.center / scale0;
                w.Place();

                var tex = Resources.Load<Texture2D>("tex/vm_rifle");
                foreach (var r in rends)
                {
                    var mat = new Material(Shader.Find("Standard"));
                    if (tex != null) { mat.mainTexture = tex; mat.color = Color.white; }
                    else
                    {
                        // Legible against a dark sky: lighter receiver, dark
                        // barrel, and enough gloss to catch the sky.
                        mat.color = new Color(0.34f, 0.35f, 0.38f);
                        mat.SetFloat("_Metallic", 0.18f);
                    }
                    mat.SetFloat("_Glossiness", 0.62f);
                    r.sharedMaterial = mat;
                }
                SetLayer(m, ViewLayer);
                Vector3 barrel = root.transform.InverseTransformDirection(m.transform.TransformDirection(axisLocal));
                Debug.Log("WEAPON_AXIS size=" + sz.x.ToString("F2") + "x" + sz.y.ToString("F2") + "x" + sz.z.ToString("F2") +
                          " barrel=" + barrel.x.ToString("F2") + "," + barrel.y.ToString("F2") + "," + barrel.z.ToString("F2") +
                          " (want ~0,0,1)");
                w.cycling = true;
                w.nextCandidateAt = Time.time + 5f;
                Debug.Log("WEAPON_FIT len=" + len.ToString("F3") +
                          " scale=" + (VarLen[0] / len).ToString("F4") +
                          " tex=" + (tex != null) + " variant0_cm=" + (VarLen[0] * 100f));
            }
        }
        else
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.layer = ViewLayer;
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = new Vector3(0.09f, 0.11f, 0.62f);
            box.transform.localPosition = new Vector3(0f, 0f, 0.16f);
            Destroy(box.GetComponent<Collider>());
            w.model = box.transform;
        }

        // A fill light that only touches the viewmodel layer, so the rifle is
        // readable whatever the street behind it is doing. A dark gun against a
        // dark street is exactly what he complained about.
        var fill = new GameObject("ViewmodelFill");
        fill.layer = ViewLayer;
        fill.transform.SetParent(root.transform, false);
        fill.transform.localPosition = new Vector3(0.14f, 0.24f, -0.16f);
        var fillLight = fill.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.range = 1.2f;
        fillLight.intensity = 0.30f;
        fillLight.color = new Color(1f, 0.97f, 0.92f);
        fillLight.cullingMask = 1 << ViewLayer;
        Debug.Log("WEAPON_FILL light=True mask=" + fillLight.cullingMask);

        // Hands on it. A rifle alone in the frame reads as a prop lying across
        // the screen - the thing that says "held" is the grip and the forearm
        // running back out of frame.
        w.BuildArms(root.transform, ViewLayer);

        var fl = new GameObject("MuzzleFlash");
        fl.layer = ViewLayer;
        fl.transform.SetParent(root.transform, false);
        fl.transform.localPosition = new Vector3(0f, 0.02f, 0.55f);
        w.flash = fl.AddComponent<Light>();
        w.flash.type = LightType.Point;
        w.flash.range = 5f;
        w.flash.intensity = 0f;
        w.flash.color = new Color(1f, 0.82f, 0.55f);

        w.audioSrc = root.AddComponent<AudioSource>();
        w.audioSrc.spatialBlend = 0f;
        w.audioSrc.volume = 0.45f;
        w.shotClip = Resources.Load<AudioClip>("audio/shot");
        w.reloadClip = Resources.Load<AudioClip>("audio/reload");
        return w;
    }

    static Material SleeveMaterial()
    {
        if (sleeveMat != null) return sleeveMat;
        sleeveMat = new Material(Shader.Find("Standard"));
        sleeveMat.color = new Color(0.085f, 0.092f, 0.078f);
        sleeveMat.SetFloat("_Glossiness", 0.18f);
        gloveMat = new Material(Shader.Find("Standard"));
        gloveMat.color = new Color(0.035f, 0.035f, 0.042f);
        gloveMat.SetFloat("_Glossiness", 0.30f);
        return sleeveMat;
    }

    void BuildArms(Transform parent, int layer)
    {
        var sleeve = SleeveMaterial();
        // Hands go where the rifle actually is, measured from its own bounds in
        // the mount's space, not at guessed offsets: the first pass put them
        // below a floating rifle and it read as three separate objects.
        Bounds b = BoundsIn(model, parent);
        // A fist wraps the rifle at its own centre line, not under it: sitting
        // them at the model's lowest bound put them below a floating rifle and
        // the frame read as three separate objects.
        // Spread along the whole weapon: a grip hand near the stock and a fore
        // hand out under the barrel. Both hands bunched at the receiver reads as
        // carrying a log.
        float zGrip = b.center.z - b.size.z * 0.20f;
        float zFore = b.center.z + b.size.z * 0.30f;
        Vector3 grip = new Vector3(b.center.x - 0.004f, b.center.y - 0.004f, zGrip);
        Vector3 fore = new Vector3(b.center.x - 0.002f, b.center.y - 0.002f, zFore);
        // Both elbows below and to the right, so the forearms rise into the
        // frame from the corner the hands come from.
        Vector3 rElbow = new Vector3(b.center.x + 0.115f, b.center.y - 0.26f, zGrip - 0.30f);
        Vector3 lElbow = new Vector3(b.center.x + 0.045f, b.center.y - 0.30f, zFore - 0.26f);

        Limb(parent, "ForearmR", rElbow, grip, 0.016f, sleeve, layer);
        Limb(parent, "ForearmL", lElbow, fore, 0.015f, sleeve, layer);
        Hand(parent, "HandR", grip, new Vector3(0.046f, 0.042f, 0.064f), layer);
        Hand(parent, "HandL", fore, new Vector3(0.042f, 0.038f, 0.058f), layer);
        Debug.Log("WEAPON_ARMS built=True rifle_y=" + b.center.y.ToString("F3") +
                  " grip=" + grip.x.ToString("F3") + "," + grip.y.ToString("F3") + "," + grip.z.ToString("F3") +
                  " fore=" + fore.x.ToString("F3") + "," + fore.y.ToString("F3") + "," + fore.z.ToString("F3"));
    }

    static void Limb(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat, int layer)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        Vector3 d = b - a;
        float len = Mathf.Max(0.01f, d.magnitude);
        go.transform.localPosition = a + d * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        go.transform.localScale = new Vector3(radius, len * 0.5f, radius);
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
    }

    static void Hand(Transform parent, string name, Vector3 at, Vector3 size, int layer)
    {
        // A rounded fist, not a crate: a cube at this distance reads as cargo.
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.name = name;
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = gloveMat;
    }

    // One framing: length, mount offset and tilt, all at once, so the capture
    // shows three real options rather than three sizes of the same mistake.
    void ApplyVariant(int i)
    {
        if (i < 0 || i >= VarLen.Length) return;
        float k = fitLen > 0.0001f ? VarLen[i] / fitLen : 1f;
        model.localScale = Vector3.one * k;
        Place();
        if (model.parent != null)
        {
            rootBase = VarPos[i];
            model.parent.localPosition = rootBase;
            model.parent.localRotation = Quaternion.Euler(VarRot[i]);
        }
        Debug.Log("WEAPON_VARIANT i=" + i + " cm=" + (VarLen[i] * 100f).ToString("F0") +
                  " pos=" + VarPos[i].x.ToString("F2") + "," + VarPos[i].y.ToString("F2") + "," + VarPos[i].z.ToString("F2") +
                  " rot=" + VarRot[i].x.ToString("F0") + "," + VarRot[i].y.ToString("F0") + "," + VarRot[i].z.ToString("F0") +
                  " t=" + Time.time.ToString("F1"));
    }

    // Where the model sits for the current size. Recomputed whenever the size
    // changes, because the mount offset is half the rifle's length.
    Vector3 Mount()
    {
        float s = model != null ? model.localScale.x : 1f;
        return -(unitCentre * s) + Vector3.forward * (fitLen * s * 0.5f);
    }

    void Place()
    {
        if (model != null) model.localPosition = Mount();
    }

    // Combined renderer bounds expressed in another transform's space.
    static Bounds BoundsIn(Transform model, Transform space)
    {
        var rends = model.GetComponentsInChildren<Renderer>();
        var b = new Bounds();
        bool first = true;
        foreach (var r in rends)
        {
            var wb = r.bounds;
            Vector3 c = space.InverseTransformPoint(wb.center);
            Vector3 s = space.InverseTransformVector(wb.size);
            var lb = new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
            if (first) { b = lb; first = false; } else b.Encapsulate(lb);
        }
        return b;
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform) SetLayer(c.gameObject, layer);
    }

    public void TryFire()
    {
        if (Time.time < nextShot) return;
        if (mag <= 0) { Reload(); return; }
        nextShot = Time.time + 60f / rpm;
        mag--;
        Debug.Log("SHOT mag=" + mag);
        recoilKick = Mathf.Min(recoilKick + 0.35f, 1.2f);
        flash.intensity = 1.5f;

        if (audioSrc != null && shotClip != null) audioSrc.PlayOneShot(shotClip, 0.9f);

        // A single-pixel ray against a man at 20 m is a shot that misses for
        // reasons the player cannot see. The cast is a 22 cm sphere, which is
        // the difference between "I hit him" and "the game ignored me".
        var hit = Physics.SphereCast(camT.position, 0.22f, camT.forward, out RaycastHit h, 400f);
        if (hit)
        {
            var e = h.collider.GetComponentInParent<EnemyAI>();
            if (e != null)
            {
                // The number is the feedback: 26 off a soldier with 100 left is
                // four shots, and the player can count that without a readout.
                bool killed = e.Hurt(damage, h.point);
                Hud.PopDamage(h.point, Mathf.RoundToInt(damage), false);
                if (killed) Hud.PopDamage(h.point + Vector3.up * 0.35f, 100, true);
            }
            Hud.HitMarker();
        }
    }

    // Where the rifle actually lands on screen, in Android pixels (origin
    // top-left), and whether the FIRE plate covers any of it. Without this the
    // only test of "can he tell he is holding something" is somebody's eye.
    void LogWeaponFrame()
    {
        if (vmCam == null || model == null) return;
        if (Time.time < nextFrameLog) return;
        nextFrameLog = Time.time + 1f;

        float x0 = 9f, y0 = 9f, x1 = -9f, y1 = -9f;
        bool any = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            if (r == null) continue;
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                                    (i & 2) == 0 ? b.min.y : b.max.y,
                                    (i & 4) == 0 ? b.min.z : b.max.z);
                var v = vmCam.WorldToViewportPoint(c);
                if (v.z <= 0f) continue;
                any = true;
                if (v.x < x0) x0 = v.x;
                if (v.x > x1) x1 = v.x;
                if (v.y < y0) y0 = v.y;
                if (v.y > y1) y1 = v.y;
            }
        }
        if (!any) return;

        int px0 = Mathf.RoundToInt(x0 * Screen.width);
        int py0 = Mathf.RoundToInt((1f - y1) * Screen.height);
        int px1 = Mathf.RoundToInt(x1 * Screen.width);
        int py1 = Mathf.RoundToInt((1f - y0) * Screen.height);
        bool inside = px0 >= 0 && py0 >= 0 && px1 <= Screen.width && py1 <= Screen.height;
        int w = px1 - px0, h = py1 - py0;

        int fx0 = 0, fy0 = 0, fx1 = 0, fy1 = 0;
        bool haveFire = false;
        if (TouchUI.fireRect != null)
        {
            var corners = new Vector3[4];
            TouchUI.fireRect.GetWorldCorners(corners);
            fx0 = Mathf.RoundToInt(corners[0].x); fy0 = Mathf.RoundToInt(Screen.height - corners[1].y);
            fx1 = Mathf.RoundToInt(corners[2].x); fy1 = Mathf.RoundToInt(Screen.height - corners[0].y);
            haveFire = true;
        }
        bool clear = !haveFire || !(px1 > fx0 && px0 < fx1 && py1 > fy0 && py0 < fy1);

        Debug.Log("WEAPON_FRAME box=" + px0 + "," + py0 + "," + px1 + "," + py1 +
                  " w=" + w + " h=" + h + " inside=" + inside + " clear=" + clear +
                  " fire=" + fx0 + "," + fy0 + "," + fx1 + "," + fy1 +
                  " screen=" + Screen.width + "x" + Screen.height);
    }

    public void Reload()
    {
        if (audioSrc != null && reloadClip != null) audioSrc.PlayOneShot(reloadClip, 0.8f);
        int need = magSize - mag;
        int take = Mathf.Min(need, reserve);
        mag += take; reserve -= take;
    }

    void Update()
    {
        // Three candidate sizes in the first fifteen seconds so one run gives
        // three frames to judge by eye; the last one is what the player keeps.
        if (cycling && model != null)
        {
            if (!cycleStarted && Time.time > GameState.playStart + 0.8f)
            {
                cycleStarted = true;
                candidate = 0;
                ApplyVariant(0);
                nextCandidateAt = Time.time + 5f;
            }
            else if (cycleStarted && Time.time > nextCandidateAt)
            {
                candidate++;
                nextCandidateAt = Time.time + 5f;
                if (candidate >= VarLen.Length)
                {
                    candidate = VarLen.Length - 1;
                    cycling = false;
                }
                ApplyVariant(candidate);
            }
        }

        LogWeaponFrame();

        // A rifle welded to the camera reads as a picture of a rifle. A few
        // millimetres of drift, and the recoil kick pushing it back, reads as
        // carried.
        if (model != null && model.parent != null && rootBase != Vector3.zero)
        {
            float t = Time.time;
            Vector3 sway = new Vector3(Mathf.Sin(t * 1.13f) * 0.0035f,
                                       Mathf.Sin(t * 1.71f) * 0.0042f - recoilKick * 0.012f,
                                       0f);
            model.parent.localPosition = Vector3.Lerp(model.parent.localPosition,
                rootBase + sway, Time.deltaTime * 5f);
        }

        recoilKick = Mathf.Lerp(recoilKick, 0f, Time.deltaTime * 9f);
        flash.intensity = Mathf.Lerp(flash.intensity, 0f, Time.deltaTime * 26f);
        if (model != null)
        {
            // Toward the mount, not toward zero: lerping to zero was what
            // dragged the rifle back on top of the mount every frame and put
            // the stock in front of the camera.
            model.localPosition = Vector3.Lerp(model.localPosition,
                Mount() + new Vector3(0f, 0f, -recoilKick * 0.05f), Time.deltaTime * 18f);
        }
        if (camT != null)
            camT.localRotation *= Quaternion.Euler(-recoilKick * 0.4f, 0f, 0f);
    }
}
