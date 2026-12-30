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
    // Rifle length in metres, cycled once per run so one emulator pass shows
    // three framings and the last one is what the player keeps. The old set
    // was 24/28/32 cm and the 28 cm frame (01c of run 51759623420) was a wall
    // of gun across half the screen, because the stock sat between the lens
    // and the mount rather than in front of it.
    static readonly float[] Candidates = { 0.34f, 0.46f, 0.40f };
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
        root.layer = ViewLayer;
        root.transform.SetParent(vmGo.transform, false);
        root.transform.localPosition = new Vector3(0.22f, -0.20f, 0.40f);
        root.transform.localRotation = Quaternion.Euler(-2f, 10f, 0f);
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
                float scale0 = Candidates[0] / len;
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
                        mat.color = new Color(0.20f, 0.21f, 0.23f);
                        mat.SetFloat("_Metallic", 0.35f);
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
                          " scale=" + (Candidates[0] / len).ToString("F4") +
                          " tex=" + (tex != null) + " candidate_cm=" + (Candidates[0] * 100f));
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

        var fl = new GameObject("MuzzleFlash");
        fl.layer = ViewLayer;
        fl.transform.SetParent(root.transform, false);
        fl.transform.localPosition = new Vector3(0f, 0.02f, 0.55f);
        w.flash = fl.AddComponent<Light>();
        w.flash.type = LightType.Point;
        w.flash.range = 7f;
        w.flash.intensity = 0f;
        w.flash.color = new Color(1f, 0.82f, 0.55f);

        w.audioSrc = root.AddComponent<AudioSource>();
        w.audioSrc.spatialBlend = 0f;
        w.audioSrc.volume = 0.45f;
        w.shotClip = Resources.Load<AudioClip>("audio/shot");
        w.reloadClip = Resources.Load<AudioClip>("audio/reload");
        return w;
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
        flash.intensity = 2.4f;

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
                model.localScale = Vector3.one * (fitLen > 0.0001f ? Candidates[0] / fitLen : 1f);
                Place();
                nextCandidateAt = Time.time + 5f;
                Debug.Log("WEAPON_CANDIDATE cm=" + (Candidates[0] * 100f) + " t=" + Time.time.ToString("F1"));
            }
            else if (cycleStarted && Time.time > nextCandidateAt)
            {
                candidate++;
                nextCandidateAt = Time.time + 5f;
                if (candidate >= Candidates.Length)
                {
                    candidate = Candidates.Length - 1;
                    cycling = false;
                }
                float k = fitLen > 0.0001f ? Candidates[candidate] / fitLen : 1f;
                model.localScale = Vector3.one * k;
                Place();
                Debug.Log("WEAPON_CANDIDATE cm=" + (Candidates[candidate] * 100f) + " t=" + Time.time.ToString("F1"));
            }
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
