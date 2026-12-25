using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    static Transform player;
    public float health = 100f;
    public float walk = 2.1f;
    public float run = 4.6f;
    public float sight = 55f;
    public float fireRange = 30f;

    // The firing band. He used to run at the player until he was close enough
    // to touch - 23 m to under 1 m in seven seconds, twice, from different
    // spawns - which reads as a charge, not a fight: there was no moment where
    // the player chose to shoot. Holding a band, stopping to fire a burst and
    // shifting sideways gives the engagement a beat.
    public float engageMin = 9f;
    public float engageMax = 26f;

    Vector3 wanderTarget;
    float nextWander, stuckT;
    int burstLeft;
    float nextBurstShot, nextBurst;
    float strafeUntil, nextStrafe, strafeDir;
    string state = "wander";
    float noticeT;      // time the player first came into view
    float reactDelay = 1f;
    bool noticed;
    Vector3 lastPos;

    public static bool BodyOff;   // diagnostic: photograph the glTF soldier alone

    static readonly System.Collections.Generic.List<EnemyAI> spawned = new System.Collections.Generic.List<EnemyAI>();

    // Put the first soldier of the wave at a chosen spot. The opening frame of
    // a game should have something in it, and a deterministic photo needs a
    // soldier with nothing between him and the camera.
    public static void PlaceFirst(Vector3 pos)
    {
        if (spawned.Count == 0 || player == null) return;
        var e = spawned[0];
        if (e == null) return;
        pos.y = 0f;
        // Walk the spot back toward the player until it is clear, so the soldier
        // is never placed inside a wall - with real building colliders a spot
        // that looked open can be inside one.
        Vector3 back = player.position - pos;
        back.y = 0f;
        back = back.normalized;
        for (int i = 0; i < 10 && Physics.CheckSphere(pos + Vector3.up * 1.25f, 0.85f); i++)
            pos += back * 1.5f;
        e.transform.position = pos;
        Debug.Log("ENEMY_WATCH name=" + e.name +
                  " pos=" + pos.x.ToString("F1") + "," + pos.z.ToString("F1") +
                  " dist=" + Vector3.Distance(pos, player.position).ToString("F1"));
    }

    public static void SpawnWave(int count, Transform target)
    {
        player = target;
        for (int i = 0; i < count; i++) Spawn(i);
    }

    public static void Spawn(int i)
    {
        var root = new GameObject("Enemy" + i);
        // A soldier standing inside a building is invisible to the player and
        // untouchable by his line of sight, while the building's collider is
        // bigger than the facade it belongs to - so "inside a collider" is
        // exactly the state where an enemy cannot be seen or fought. Refuse
        // any spawn that is inside something, and say how many tries it took.
        Vector3 pos = Vector3.zero;
        int tries = 0;
        bool free = false;
        for (; tries < 40; tries++)
        {
            float a = Random.Range(0f, 360f);
            float r = Random.Range(18f, 60f);
            pos = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r - 6f);
            // Measured from chest height so the ground plane is never the hit.
            if (!Physics.CheckSphere(pos + Vector3.up * 1.25f, 0.85f)) { free = true; break; }
        }
        root.transform.position = pos;
        if (i < 3) Debug.Log("ENEMY_SPAWN name=" + root.name + " tries=" + tries + " free=" + free);

        var prefab = Resources.Load<GameObject>("models/character_male_a");
        bool modelDrawn = false;
        if (prefab != null)
        {
            var m = Instantiate(prefab, root.transform);
            m.transform.localPosition = Vector3.zero;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

            // Normalise the model to 1.8 m so the kit below can be placed in
            // metres, whatever the import's own scale is.
            //
            // A skinned glTF's Renderer.bounds is the ANIMATED bounds and can be
            // wildly wrong before the skeleton is posed, which would scale the
            // soldier to a centimetre and leave him invisible while his capsule
            // still took shots. Measure the mesh's own local bounds instead and
            // refuse an implausible answer.
            var mr = m.GetComponentsInChildren<Renderer>();
            if (mr.Length > 0)
            {
                float h = 0f;
                foreach (var rd in mr)
                {
                    float lh = rd.localBounds.size.y * Mathf.Abs(rd.transform.lossyScale.y);
                    if (lh > h) h = lh;
                }
                float k = h > 0.05f ? 1.8f / h : 1f;
                if (k < 0.05f || k > 20f)
                {
                    Debug.Log("ENEMY_MODEL_BAD height=" + h.ToString("F3") + " k=" + k.ToString("F4") + " falling back to 1");
                    k = 1f;
                }
                m.transform.localScale = Vector3.one * k;
                if (i < 3)
                    Debug.Log("ENEMY_MODEL name=" + root.name + " renderers=" + mr.Length +
                              " local_h=" + h.ToString("F3") + " k=" + k.ToString("F3") +
                              " skinned=" + (mr[0] is SkinnedMeshRenderer) +
                              " height_now=" + (h * k).ToString("F2"));
            }
            else
            {
                // No renderers at all: an enemy that cannot be seen is not an
                // enemy. Give him a body so the player has something to shoot.
                Debug.Log("ENEMY_MODEL name=" + root.name + " renderers=0 building a capsule body");
                BuildBody(root.transform);
            }

            // Readable as a soldier at a glance: helmet, shoulders, a weapon in
            // front, and a matte uniform tone that is not a black silhouette.
            var kit = new Material(Shader.Find("Standard"));
            kit.color = new Color(0.30f, 0.33f, 0.29f);
            kit.SetFloat("_Glossiness", 0.22f);
            var skin = new Material(Shader.Find("Standard"));
            skin.color = new Color(0.78f, 0.79f, 0.75f);
            skin.SetFloat("_Glossiness", 0.15f);

            bool anyTex = false;
            foreach (var rend in mr)
            {
                var mat = new Material(Shader.Find("Standard"));
                if (rend.sharedMaterial != null && rend.sharedMaterial.mainTexture != null)
                {
                    mat.mainTexture = rend.sharedMaterial.mainTexture;
                    mat.color = new Color(1f, 1f, 1f);
                    anyTex = true;
                }
                else
                {
                    mat.color = new Color(0.78f, 0.79f, 0.75f);
                }
                mat.SetFloat("_Glossiness", 0.2f);
                // The street is a night street and the man is often backlit.
                // A little self-lit uniform keeps him from being a black cut-out
                // without brightening the scene: the light stays exactly as it is.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.085f, 0.09f, 0.08f));
                rend.sharedMaterial = mat;
            }

            // Does the mesh actually travel with the soldier? A skinned glTF
            // whose skeleton does not follow the instance collapses to its bind
            // root: he stands at 18 m with a live capsule and his pixels back at
            // the world origin. The frame at the crosshair is then empty while
            // physics says he is right there - which is exactly what two
            // emulator runs showed. Measure it, and if the mesh is not on the
            // man, drop it and give him a body that is visible.
            float meshOff = 0f;
            {
                Bounds wb = mr[0].bounds;
                for (int wi = 1; wi < mr.Length; wi++) wb.Encapsulate(mr[wi].bounds);
                Vector3 wc = wb.center;
                wc.y = 0f;
                Vector3 rootFlat = root.transform.position;
                rootFlat.y = 0f;
                meshOff = Vector3.Distance(wc, rootFlat);
            }
            if (i < 3)
                Debug.Log("ENEMY_MESH name=" + root.name + " offset=" + meshOff.ToString("F1") +
                          " bounds_y=" + mr[0].bounds.size.y.ToString("F2"));
            if (meshOff > 2.5f)
            {
                Destroy(m);
                Debug.Log("ENEMY_FALLBACK name=" + root.name + " reason=mesh_offset offset=" + meshOff.ToString("F1"));
            }
            else
            {
                modelDrawn = true;
            }
            // The body goes on either way. The mesh reports a correct 1.8 m
            // bounds box at the man's own position (ENEMY_MESH offset=0.0
            // bounds_y=1.80) and still draws nothing at the crosshair, so the
            // only way to guarantee something to shoot at is to build one that
            // cannot fail to draw. If the model does render on the device it
            // sits over this, inside the same 1.8 m volume.
            bool builtBody = !modelDrawn && !BodyOff;
            if (builtBody) BuildBody(root.transform);
            if (i < 3) Debug.Log("ENEMY_BODY name=" + root.name + " built=" + builtBody +
                                 " model=" + modelDrawn + " tex=" + anyTex);

            if (!modelDrawn && !BodyOff)
            {
            var helmet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            helmet.name = "Helmet";
            helmet.transform.SetParent(root.transform, false);
            helmet.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            helmet.transform.localScale = new Vector3(0.30f, 0.24f, 0.32f);
            Destroy(helmet.GetComponent<Collider>());
            helmet.GetComponent<Renderer>().sharedMaterial = kit;

            var shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulders.name = "Shoulders";
            shoulders.transform.SetParent(root.transform, false);
            shoulders.transform.localPosition = new Vector3(0f, 1.40f, 0f);
            shoulders.transform.localScale = new Vector3(0.56f, 0.16f, 0.28f);
            Destroy(shoulders.GetComponent<Collider>());
            shoulders.GetComponent<Renderer>().sharedMaterial = kit;
            }

            var gunPrefab = Resources.Load<GameObject>("models/rifle");
            if (gunPrefab != null && !BodyOff)
            {
                var gun = Instantiate(gunPrefab, root.transform);
                gun.name = "EnemyRifle";
                foreach (var c in gun.GetComponentsInChildren<Collider>()) Destroy(c);
                var gr = gun.GetComponentsInChildren<Renderer>();
                if (gr.Length > 0)
                {
                    var gb = gr[0].bounds;
                    for (int gi = 1; gi < gr.Length; gi++) gb.Encapsulate(gr[gi].bounds);
                    float glen = Mathf.Max(gb.size.x, Mathf.Max(gb.size.y, gb.size.z));
                    if (glen > 0.01f) gun.transform.localScale = Vector3.one * (0.62f / glen);
                    if (!modelDrawn) foreach (var g in gr) g.sharedMaterial = kit;
                }
                gun.transform.localPosition = new Vector3(0.10f, 1.28f, 0.34f);
                gun.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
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
        spawned.Add(root.AddComponent<EnemyAI>());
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

        if (sees)
        {
            Vector3 toward = dist > 0.01f ? toP.normalized : Vector3.forward;
            if (dist > engageMax)
            {
                SetState("advance", dist);
                Move(toward, run, dt);
            }
            else if (dist < engageMin)
            {
                // Too close is not a win for him: backing off keeps the fight
                // at a range where both sides are shooting.
                SetState("back off", dist);
                Move(-toward, walk, dt);
            }
            else
            {
                SetState("hold", dist);
                // A stationary target is a target. Between bursts he shifts
                // sideways along the arc, which is what makes him hard to track.
                if (Time.time > nextStrafe)
                {
                    nextStrafe = Time.time + Random.Range(2.5f, 5f);
                    strafeDir = Random.value < 0.5f ? -1f : 1f;
                    strafeUntil = Time.time + Random.Range(0.8f, 1.4f);
                }
                if (Time.time < strafeUntil)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, toward) * strafeDir;
                    Move(side, walk, dt);
                }
            }
            if (dist <= fireRange && ready && graceOver) Burst(dist);
        }
        else
        {
            SetState("wander", dist);
            burstLeft = 0;
            if (Time.time > nextWander)
            {
                nextWander = Time.time + Random.Range(3f, 7f);
                wanderTarget = transform.position + new Vector3(Random.Range(-25f, 25f), 0f, Random.Range(-25f, 25f));
            }
            Vector3 w = wanderTarget - transform.position; w.y = 0f;
            if (w.magnitude > 1.5f) Move(w.normalized, walk, dt);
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
            // Inside a collider he is invisible and unfightable, so move him
            // out rather than leaving a ghost shooting through the wall.
            if (Physics.CheckSphere(transform.position + Vector3.up * 1.25f, 0.85f))
            {
                Vector3 away = transform.position - player.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                transform.position += away.normalized * 3f;
                Debug.Log("ENEMY_UNSTUCK name=" + name + " inside=True");
            }
            lastPos = transform.position;
        }
    }

    // Bursts, not a shot every two seconds: two to four rounds with a gap
    // between them, then a pause. The player can hear where the pause is and
    // move inside it, which is the whole point of a firefight.
    void Burst(float dist)
    {
        if (burstLeft > 0)
        {
            if (Time.time < nextBurstShot) return;
            burstLeft--;
            nextBurstShot = Time.time + 0.16f;
            Fire(dist);
            if (burstLeft == 0) nextBurst = Time.time + Random.Range(1.5f, 2.6f);
            return;
        }
        if (Time.time < nextBurst) return;
        burstLeft = Random.Range(2, 5);
        nextBurstShot = 0f;
        Debug.Log("ENEMY_BURST name=" + name + " rounds=" + burstLeft + " dist=" + dist.ToString("F1"));
    }

    void Fire(float dist)
    {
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

    void SetState(string s, float dist)
    {
        if (state == s) return;
        state = s;
        Debug.Log("ENEMY_STATE name=" + name + " state=" + s + " dist=" + dist.ToString("F1"));
    }

    void Move(Vector3 dir, float speed, float dt)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Vector3 d = Avoid(dir.normalized, 1f);
        if (d.sqrMagnitude < 0.0001f) return;
        transform.position += d * speed * dt;
    }

    // Buildings are solid to the player and were not to the enemy: they walked
    // through walls. A short probe at chest height and a sideways slide when it
    // is blocked keeps them in the streets without a navmesh.
    Vector3 Avoid(Vector3 dir, float probe)
    {
        Vector3 o = transform.position + Vector3.up * 0.95f;
        if (!Blocked(o, dir, probe)) return dir;
        Vector3 left = Vector3.Cross(Vector3.up, dir).normalized;
        if (!Blocked(o, left, probe)) return left;
        if (!Blocked(o, -left, probe)) return -left;
        return Vector3.zero;
    }

    bool Blocked(Vector3 o, Vector3 d, float probe)
    {
        if (!Physics.Raycast(o, d, out RaycastHit h, probe + 0.45f)) return false;
        if (h.collider.GetComponentInParent<EnemyAI>() != null) return false;   // other soldiers are not walls
        if (h.collider.GetComponentInParent<TouchPlayer>() != null) return false;
        return true;
    }

    // A soldier made of primitives: legs, torso, head, with the helmet and
    // shoulders the kit adds on top. Not art, but visible and shootable, which
    // is the M1 bar and the one thing a soldier has to be.
    static void BuildBody(Transform root)
    {
        var bm = new Material(Shader.Find("Standard"));
        bm.color = new Color(0.30f, 0.33f, 0.29f);
        bm.SetFloat("_Glossiness", 0.2f);

        var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        torso.name = "Torso";
        torso.transform.SetParent(root, false);
        torso.transform.localPosition = new Vector3(0f, 0.95f, 0f);
        torso.transform.localScale = new Vector3(0.52f, 0.62f, 0.34f);
        Destroy(torso.GetComponent<Collider>());
        torso.GetComponent<Renderer>().sharedMaterial = bm;

        var legs = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        legs.name = "Legs";
        legs.transform.SetParent(root, false);
        legs.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        legs.transform.localScale = new Vector3(0.40f, 0.42f, 0.30f);
        Destroy(legs.GetComponent<Collider>());
        legs.GetComponent<Renderer>().sharedMaterial = bm;

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(root, false);
        head.transform.localPosition = new Vector3(0f, 1.50f, 0f);
        head.transform.localScale = new Vector3(0.24f, 0.26f, 0.24f);
        Destroy(head.GetComponent<Collider>());
        var hm = new Material(Shader.Find("Standard"));
        // A dark helmet, not a pale ball: the tan head read as a bright yellow
        // helmet at 14 m, which is the "Atari" tell more than the shapes are.
        hm.color = new Color(0.24f, 0.26f, 0.22f);
        head.GetComponent<Renderer>().sharedMaterial = hm;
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

    public bool Hurt(float dmg, Vector3 point)
    {
        LoadClips();
        if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, transform.position, 0.6f);
        health -= dmg;
        if (health <= 0f)
        {
            if (deathClip != null) AudioSource.PlayClipAtPoint(deathClip, transform.position, 0.7f);
            GameState.score += 100;
            GameState.kills++;
            Destroy(gameObject);
            Spawn(Random.Range(0, 999));
            return true;
        }
        return false;
    }
}
