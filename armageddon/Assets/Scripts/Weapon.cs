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

    public static Weapon Build(Transform owner, Transform cam)
    {
        var root = new GameObject("Weapon");
        var w = root.AddComponent<Weapon>();
        w.camT = cam;
        root.transform.SetParent(cam, false);
        root.transform.localPosition = new Vector3(0.20f, -0.19f, 0.42f);
        root.transform.localRotation = Quaternion.Euler(0f, -3f, 0f);

        var prefab = Resources.Load<GameObject>("models/rifle");
        if (prefab != null)
        {
            var m = Instantiate(prefab, root.transform);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one * 0.9f;
            w.model = m.transform;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        }
        else
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = new Vector3(0.09f, 0.11f, 0.62f);
            box.transform.localPosition = new Vector3(0f, 0f, 0.16f);
            Destroy(box.GetComponent<Collider>());
            w.model = box.transform;
        }

        var fl = new GameObject("MuzzleFlash");
        fl.transform.SetParent(root.transform, false);
        fl.transform.localPosition = new Vector3(0f, 0.02f, 0.55f);
        w.flash = fl.AddComponent<Light>();
        w.flash.type = LightType.Point;
        w.flash.range = 7f;
        w.flash.intensity = 0f;
        w.flash.color = new Color(1f, 0.82f, 0.55f);

        w.audioSrc = root.AddComponent<AudioSource>();
        w.audioSrc.spatialBlend = 0f;
        w.audioSrc.volume = 0.5f;
        return w;
    }

    public void TryFire()
    {
        if (Time.time < nextShot) return;
        if (mag <= 0) { Reload(); return; }
        nextShot = Time.time + 60f / rpm;
        mag--;
        recoilKick = Mathf.Min(recoilKick + 0.35f, 1.2f);
        flash.intensity = 2.4f;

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
