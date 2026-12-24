using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    static Transform player;
    public float health = 100f;
    public float walk = 2.1f;
    public float run = 4.6f;
    public float sight = 55f;
    public float fireRange = 30f;

    Vector3 wanderTarget;
    float nextWander, nextShot, stuckT;
    float noticeT;      // time the player first came into view
    float reactDelay = 1f;
    bool noticed;
    Vector3 lastPos;

    public static void SpawnWave(int count, Transform target)
    {
        player = target;
        for (int i = 0; i < count; i++) Spawn(i);
    }

    public static void Spawn(int i)
    {
        var root = new GameObject("Enemy" + i);
        float a = Random.Range(0f, 360f);
        float r = Random.Range(18f, 60f);
        root.transform.position = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r - 6f);

        var prefab = Resources.Load<GameObject>("models/character_male_a");
        if (prefab != null)
        {
            var m = Instantiate(prefab, root.transform);
            m.transform.localPosition = Vector3.zero;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var rend in m.GetComponentsInChildren<Renderer>())
            {
                var mat = rend.material;
                if (mat.HasProperty("_Color")) mat.color = new Color(0.72f, 0.74f, 0.70f);
            }
        }
        else
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            Destroy(body.GetComponent<Collider>());
        }

        var col = root.AddComponent<CapsuleCollider>();
        col.height = 1.8f; col.radius = 0.35f; col.center = new Vector3(0f, 0.9f, 0f);
        root.AddComponent<EnemyAI>();
    }

    Transform body;

    void Start()
    {
        body = transform.childCount > 0 ? transform.GetChild(0) : null;
        wanderTarget = transform.position;
        nextWander = 0f;
        lastPos = transform.position;
    }

    void Update()
    {
        if (MenuUI.IsOpen || player == null) return;
        float dt = Time.deltaTime;
        Vector3 toP = player.position - transform.position;
        toP.y = 0f;
        float dist = toP.magnitude;
        // Only "see" through clear ground. Without this they shoot through
        // walls from across the map and the player dies to nothing visible.
        bool los = false;
        if (dist < sight && dist > 0.1f)
        {
            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 aim = player.position + Vector3.up * 1.1f;
            Vector3 d = aim - eye;
            if (Physics.Raycast(eye, d.normalized, out RaycastHit lh, d.magnitude - 0.25f))
            {
                los = lh.collider.GetComponentInParent<TouchPlayer>() != null;
            }
            else
            {
                los = true;
            }
        }
        bool sees = dist < sight && los;

        // Notice, then react, then shoot, and only then with range-dependent
        // accuracy. Ten enemies landing hits the instant you spawn is a broken
        // first impression, not difficulty.
        if (!noticed && sees)
        {
            noticed = true;
            noticeT = Time.time;
            reactDelay = Random.Range(0.9f, 1.8f);
        }
        if (!sees) { noticed = false; }
        bool ready = noticed && (Time.time - noticeT) > reactDelay;
        bool graceOver = (Time.time - GameState.playStart) > 4f;

        if (sees && dist < fireRange && ready && graceOver)
        {
            nextShot -= dt;
            if (nextShot <= 0f)
            {
                nextShot = Random.Range(1.2f, 2.2f);
                LoadClips();
                if (enemyShotClip != null) AudioSource.PlayClipAtPoint(enemyShotClip, transform.position, 0.35f);

                // Poor at range, better up close, never a guaranteed hit.
                float acc = Mathf.Clamp01(1f - dist / fireRange) * 0.6f + 0.12f;
                if (Random.value < acc && Time.time > GameState.godUntil)
                {
                    if (playerHurtClip != null) AudioSource.PlayClipAtPoint(playerHurtClip, transform.position, 0.3f);
                    GameState.Damage(Random.Range(5f, 9f));
                    Hud.DamageFlash();
                }
            }
            transform.position += toP.normalized * run * 0.15f * dt;
        }
        else if (sees)
        {
            transform.position += toP.normalized * run * dt;
        }
        else
        {
            if (Time.time > nextWander)
            {
                nextWander = Time.time + Random.Range(3f, 7f);
                wanderTarget = transform.position + new Vector3(Random.Range(-25f, 25f), 0f, Random.Range(-25f, 25f));
            }
            Vector3 w = wanderTarget - transform.position; w.y = 0f;
            if (w.magnitude > 1.5f) transform.position += w.normalized * walk * dt;
        }

        if (toP.sqrMagnitude > 0.01f && (sees || (wanderTarget - transform.position).sqrMagnitude > 1.5f))
        {
            Vector3 dir = sees ? toP : wanderTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(dir.normalized), dt * 6f);
        }

        Vector3 flat = transform.position; flat.y = 0f;
        flat.x = Mathf.Clamp(flat.x, -CityScatter.HalfW + 4f, CityScatter.HalfW - 4f);
        flat.z = Mathf.Clamp(flat.z, -CityScatter.HalfL + 4f, CityScatter.HalfL - 4f);
        transform.position = new Vector3(flat.x, 0f, flat.z);

        if (body != null)
        {
            float spd = (sees ? run : walk);
            float bob = Mathf.Sin(Time.time * (sees ? 9f : 5f)) * 0.045f * Mathf.Clamp01(spd / run);
            body.localPosition = new Vector3(0f, Mathf.Abs(bob), 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 4.5f) * 1.6f);
        }

        stuckT += dt;
        if (stuckT > 2f)
        {
            stuckT = 0f;
            if ((transform.position - lastPos).sqrMagnitude < 0.05f)
            {
                wanderTarget = transform.position + new Vector3(Random.Range(-18f, 18f), 0f, Random.Range(-18f, 18f));
            }
            lastPos = transform.position;
        }
    }

    static AudioClip hitClip, deathClip, enemyShotClip, playerHurtClip;

    static void LoadClips()
    {
        if (hitClip != null) return;
        hitClip = Resources.Load<AudioClip>("audio/hit");
        deathClip = Resources.Load<AudioClip>("audio/death");
        enemyShotClip = Resources.Load<AudioClip>("audio/shot");
        playerHurtClip = Resources.Load<AudioClip>("audio/hurt");
    }

    public void Hurt(float dmg, Vector3 point)
    {
        LoadClips();
        if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, transform.position, 0.6f);
        health -= dmg;
        if (health <= 0f)
        {
            if (deathClip != null) AudioSource.PlayClipAtPoint(deathClip, transform.position, 0.7f);
            GameState.score += 100;
            GameState.kills++;
            Hud.PopDamage(point, 100);
            Destroy(gameObject);
            Spawn(Random.Range(0, 999));
        }
    }
}
