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
        root.transform.localPosition = new Vector3(0.16f, -0.15f, 0.45f);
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

            // Fit by real bounds instead of a guessed scale. A glTF rifle can
            // import at any size, and a guessed scale put it across half the
            // screen. Target length is 62 cm, sitting in the lower right.
            var rends = m.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float len = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float k = len > 0.0001f ? 0.50f / len : 1f;
                m.transform.localScale = Vector3.one * k;

                var tex = Resources.Load<Texture2D>("tex/vm_rifle");
                foreach (var r in rends)
                {
                    var mat = new Material(Shader.Find("Standard"));
                    if (tex != null) { mat.mainTexture = tex; mat.color = Color.white; }
                    else { mat.color = new Color(0.09f, 0.09f, 0.10f); mat.SetFloat("_Metallic", 0.55f); }
                    mat.SetFloat("_Glossiness", 0.45f);
                    r.sharedMaterial = mat;
                }
                SetLayer(m, ViewLayer);
                Debug.Log("WEAPON_FIT len=" + len.ToString("F3") + " scale=" + k.ToString("F4") +
                          " tex=" + (tex != null));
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

        var hit = Physics.Raycast(camT.position, camT.forward, out RaycastHit h, 400f);
        if (hit)
        {
            var e = h.collider.GetComponentInParent<EnemyAI>();
            if (e != null) e.Hurt(damage, h.point);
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
        recoilKick = Mathf.Lerp(recoilKick, 0f, Time.deltaTime * 9f);
        flash.intensity = Mathf.Lerp(flash.intensity, 0f, Time.deltaTime * 26f);
        if (model != null)
            model.localPosition = Vector3.Lerp(model.localPosition,
                new Vector3(0f, 0f, -recoilKick * 0.05f), Time.deltaTime * 18f);
        if (camT != null)
            camT.localRotation *= Quaternion.Euler(-recoilKick * 0.4f, 0f, 0f);
    }
}
