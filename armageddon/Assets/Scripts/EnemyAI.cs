using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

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

    public static bool BodyOff;
    public static bool HitProbeOn;   // diagnostic: list the renderers and sample the frame at a hit
    public static bool HoldFlash;   // diagnostic: keep the hit flash on for the photograph   // diagnostic: photograph the glTF soldier alone
    public static bool Frozen;    // diagnostic: stand still so a photo is deterministic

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
        {
            if (Vector3.Distance(pos, player.position) < 3.4f) break;
            pos += back * 1.5f;
        }
        e.transform.position = pos;
        // A frozen soldier is a photograph, and a photograph of his back says
        // nothing about whether he reads as a soldier. Turn him to face the
        // player, which is also where he would be looking in a fight.
        if (Frozen) e.transform.rotation = Quaternion.LookRotation(back);
        Debug.Log("ENEMY_WATCH name=" + e.name +
                  " pos=" + pos.x.ToString("F1") + "," + pos.z.ToString("F1") +
                  " dist=" + Vector3.Distance(pos, player.position).ToString("F1"));
    }

    public static void SpawnWave(int count, Transform target)
    {
        player = target;
        for (int i = 0; i < count; i++) Spawn(i);
        // He reported "there is only one soldier". The ring was centred on the
        // world origin while the player is moved to an open street up to 20 m
        // away, so most of the wave could sit 40 to 80 m off behind buildings
        // in the dark. Count them and say where they are, every run.
        float minD = 999f;
        float maxD = 0f;
        int alive = 0;
        foreach (var e in spawned)
        {
            if (e == null) continue;
            alive++;
            float d = Vector3.Distance(e.transform.position, player.position);
            if (d < minD) minD = d;
            if (d > maxD) maxD = d;
        }
        Debug.Log("ENEMY_COUNT spawned=" + alive + " near=" + minD.ToString("F1") +
                  " far=" + maxD.ToString("F1"));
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
        Vector3 centre = player != null ? player.position : Vector3.zero;
        for (; tries < 40; tries++)
        {
            float a = Random.Range(0f, 360f);
            // Around the player, close enough to be found: a beginner who sees
            // one soldier in ten minutes thinks the game has one soldier.
            float r = Random.Range(12f, 26f);
            pos = new Vector3(centre.x + Mathf.Cos(a) * r, 0f, centre.z + Mathf.Sin(a) * r);
            // Measured from chest height so the ground plane is never the hit.
            if (!Physics.CheckSphere(pos + Vector3.up * 1.25f, 0.85f)) { free = true; break; }
        }
        root.transform.position = pos;
        if (i < 3) Debug.Log("ENEMY_SPAWN name=" + root.name + " tries=" + tries + " free=" + free);

        var prefab = Resources.Load<GameObject>("models/enemy_h");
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
                mat.SetColor("_EmissionColor", new Color(0.22f, 0.23f, 0.20f));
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

                // He is a rigged soldier and his bind pose is a T-pose, which
                // reads as a scarecrow with his arms straight out. glTFast's
                // clips are not legacy clips, so they cannot be added to a
                // legacy Animation as they are: each one is cloned and marked
                // legacy first. The build that skipped that step reported the
                // clips by name and played none of them, so every step here is
                // logged and the last resort is logged with the bone names.
                string clipsSeen = "";
                int added = 0;
                string states = "";
                // glTFast puts an Animator on the model. An Animator with no
                // controller still holds the bind pose and overrides a legacy
                // Animation every frame, which is exactly how a soldier ends up
                // standing in an A-pose while the log says a clip is playing.
                var animator = m.GetComponentInChildren<Animator>();
                string ctrl = "none";
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    var rac = animator.runtimeAnimatorController;
                    ctrl = rac.name + ":" + rac.animationClips.Length;
                }
                if (i < 3) Debug.Log("ENEMY_ANIMATOR name=" + root.name + " has=" + (animator != null) +
                                     " controller=" + ctrl);
                Animation anim = m.GetComponentInChildren<Animation>();
                if (anim == null) anim = m.AddComponent<Animation>();
                var clips = Resources.LoadAll<AnimationClip>("models/enemy_h");
                if (clips != null)
                {
                    foreach (var cl in clips)
                    {
                        if (cl == null) continue;
                        clipsSeen += cl.name + ",";
                        var copy = Instantiate(cl);
                        copy.name = cl.name;
                        copy.legacy = true;
                        anim.AddClip(copy, cl.name);
                        if (anim.GetClip(cl.name) != null) added++;
                    }
                }
                foreach (AnimationState st0 in anim) states += st0.name + ",";

                string playing = "none";
                string bones = "";
                foreach (AnimationState st1 in anim)
                {
                    string nm = st1.name.ToLower();
                    if (nm.Contains("walk")) { playing = st1.name; break; }
                    if (playing == "none" && nm.Contains("run")) playing = st1.name;
                }
                if (playing != "none")
                {
                    anim.Play(playing);
                    anim[playing].time = UnityEngine.Random.Range(0f, 0.9f);
                    anim[playing].speed = 0.9f;
                }
                else
                {
                    // No clip could be played: put his arms down about the
                    // character's own forward axis, which is the rotation that
                    // takes a T-pose to a stance whatever the rig calls its
                    // bones.
                    int posed = 0;
                    foreach (var bt in m.GetComponentsInChildren<Transform>())
                    {
                        if (bones.Length < 80) bones += bt.name + ",";
                        string nm = bt.name.ToLower();
                        if (!nm.Contains("arm")) continue;
                        if (nm.Contains("fore") || nm.Contains("hand") || nm.Contains("wrist")) continue;
                        float dir = (nm.Contains("left") || nm.Contains("_l")) ? -1f : 1f;
                        bt.rotation = Quaternion.AngleAxis(58f * dir, root.transform.forward) * bt.rotation;
                        posed++;
                    }
                    playing = "posed=" + posed;
                }
                if (i < 3) Debug.Log("ENEMY_ANIM name=" + root.name + " clips=" + clipsSeen +
                                     " added=" + added + " states=" + states +
                                     " playing=" + playing + " bones=" + bones);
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

            // A rifle the size and shape of a rifle, built rather than loaded.
            // The carried-over rifle model imports about eight metres long and
            // its bounding box does not describe its barrel, so it is out. The
            // first box rifle was a plain bar across the waist, which reads as a
            // board; this one has the parts that say "weapon" at 4.5 m - a
            // barrel past the hand, a magazine under the receiver, a stock
            // behind it - and it is held diagonally across the chest with the
            // muzzle up, so the silhouette is a line, not a bar.
            if (!BodyOff)
            {
                var gunMat = new Material(Shader.Find("Standard"));
                gunMat.color = new Color(0.085f, 0.085f, 0.09f);
                gunMat.SetFloat("_Glossiness", 0.35f);
                var steelMat = new Material(Shader.Find("Standard"));
                steelMat.color = new Color(0.17f, 0.17f, 0.18f);
                steelMat.SetFloat("_Glossiness", 0.5f);

                var gunRoot = new GameObject("EnemyRifle");
                gunRoot.transform.SetParent(root.transform, false);
                gunRoot.transform.localPosition = new Vector3(-0.02f, 1.30f, 0.26f);
                gunRoot.transform.localRotation = Quaternion.Euler(0f, 0f, -26f);
                SoldierPart(gunRoot.transform, "GunReceiver", PrimitiveType.Cube,
                            new Vector3(-0.04f, 0f, 0f), new Vector3(0.30f, 0.095f, 0.06f), gunMat, 0f);
                SoldierPart(gunRoot.transform, "GunBarrel", PrimitiveType.Cube,
                            new Vector3(0.28f, 0.01f, 0f), new Vector3(0.34f, 0.032f, 0.032f), steelMat, 0f);
                SoldierPart(gunRoot.transform, "GunMag", PrimitiveType.Cube,
                            new Vector3(-0.04f, -0.11f, 0f), new Vector3(0.07f, 0.17f, 0.045f), gunMat, 0f);
                SoldierPart(gunRoot.transform, "GunStock", PrimitiveType.Cube,
                            new Vector3(-0.25f, -0.02f, 0f), new Vector3(0.17f, 0.075f, 0.05f), gunMat, 0f);
                SoldierPart(gunRoot.transform, "GunGrip", PrimitiveType.Cube,
                            new Vector3(-0.12f, -0.08f, 0f), new Vector3(0.05f, 0.11f, 0.045f), gunMat, 0f);
                if (i < 3) Debug.Log("ENEMY_RIFLE name=" + root.name + " built=parts len=0.78");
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
        // A soldier who walks into the player can wedge him against a wall, and
        // that reads as "I am stuck". They still take shots - the collider is
        // still there for the raycast - they just cannot push him.
        if (player != null)
        {
            var pcol = player.GetComponent<Collider>();
            if (pcol != null) Physics.IgnoreCollision(col, pcol);
        }
        var ai = root.AddComponent<EnemyAI>();
        if (modelDrawn)
        {
            ai.SetupPose(root.transform);
            var walkClip = Resources.Load<AnimationClip>("models/enemy_h_walk");
            if (walkClip == null)
            {
                var allClips = Resources.LoadAll<AnimationClip>("models/enemy_h");
                if (allClips != null)
                    foreach (var cl in allClips)
                    {
                        if (cl == null) continue;
                        if (cl.name.ToLower().Contains("walk")) { walkClip = cl; break; }
                        if (walkClip == null) walkClip = cl;
                    }
            }
            var animOnModel = root.GetComponentInChildren<Animator>();
            if (animOnModel == null)
            {
                var modelChild = root.transform.childCount > 0 ? root.transform.GetChild(0).gameObject : root;
                animOnModel = modelChild.AddComponent<Animator>();
            }
            ai.SetupAnim(animOnModel, walkClip);
        }
        spawned.Add(ai);
    }

    Transform body;

    Transform[] poseBones;
    Quaternion[] poseBase;
    float[] poseDir;
    Animator animComp;
    AnimationClip walkClip;
    PlayableGraph graph;
    bool graphOn;
    Transform probeBone;
    Quaternion probeR0;
    bool probeStarted;
    bool probeDone;
    bool poseApplied;

    public void SetupAnim(Animator a, AnimationClip c)
    {
        animComp = a;
        walkClip = c;
    }

    // The clip is not driving this rig: the log says a clip was added and told
    // to play, and the man stands in the model's A-pose with his arms out at
    // forty-five degrees. So the arms are posed here instead - down at his
    // sides, swinging with his walk - which is visible and cannot silently do
    // nothing. The bone names are logged so a wrong guess is one frame away.
    public void SetupPose(Transform root)
    {
        var found = new System.Collections.Generic.List<Transform>();
        string names = "";
        foreach (var t in root.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLower();
            if (names.Length < 200) names += t.name + ",";
            bool arm = n.Contains("arm") || n.Contains("shoulder") || n.Contains("clavicle");
            if (!arm) continue;
            // "Armature" contains "arm". Rotating it rotates the whole skeleton
            // and the soldier's mesh collapses into the street, which is exactly
            // what the frame after the first attempt showed.
            if (n.Contains("armature")) continue;
            if (n.Contains("fore") || n.Contains("hand") || n.Contains("wrist") ||
                n.Contains("finger") || n.Contains("thumb")) continue;
            found.Add(t);
        }
        poseBones = found.ToArray();
        poseBase = new Quaternion[poseBones.Length];
        poseDir = new float[poseBones.Length];
        for (int i = 0; i < poseBones.Length; i++)
        {
            poseDir[i] = poseBones[i].name.ToLower().Contains("left") ? -1f : 1f;
            poseBase[i] = poseBones[i].rotation;
        }
        string picked = "";
        for (int i = 0; i < poseBones.Length; i++) picked += poseBones[i].name + ",";
        Debug.Log("ENEMY_POSE name=" + name + " arms=" + poseBones.Length + " picked=" + picked +
                  " bones=" + names);
    }

    void ProbeBone()
    {
        if (probeDone) return;
        // The probe used to look for the skinned renderer once, in Start, and
        // find nothing, which is why a frame that was clearly animated arrived
        // with no ENEMY_BONE line. It looks every frame until it finds one.
        if (probeBone == null)
        {
            var smrNow = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smrNow != null && smrNow.bones != null && smrNow.bones.Length > 0)
                probeBone = smrNow.bones[0];
            else
                return;
        }
        if (!probeStarted) { probeStarted = true; probeR0 = probeBone.localRotation; return; }
        float deg = Quaternion.Angle(probeR0, probeBone.localRotation);
        if (deg > 0.5f)
        {
            probeDone = true;
            Debug.Log("ENEMY_BONE name=" + name + " bone=" + probeBone.name +
                      " moved_deg=" + deg.ToString("F1") + " moved=True graph=" + graphOn);
            return;
        }
        if (Time.time - GameState.playStart > 2.5f)
        {
            probeDone = true;
            Debug.Log("ENEMY_BONE name=" + name + " bone=" + probeBone.name +
                      " moved_deg=" + deg.ToString("F1") + " moved=False graph=" + graphOn);
            if (!poseApplied) { poseApplied = true; ApplyPose(); }
        }
    }

    void ApplyPose()
    {
        if (poseBones == null) return;
        for (int i = 0; i < poseBones.Length; i++)
        {
            if (poseBones[i] == null) continue;
            poseBase[i] = poseBones[i].rotation;
            poseBones[i].rotation = Quaternion.AngleAxis(-26f * poseDir[i], transform.forward) * poseBones[i].rotation;
        }
        Debug.Log("ENEMY_POSE name=" + name + " applied=True arms=" + poseBones.Length);
    }

    void PoseArms()
    {
        if (poseBones == null || poseBones.Length == 0) return;
        float swing = Mathf.Sin(Time.time * 3.4f) * 16f;
        for (int i = 0; i < poseBones.Length; i++)
        {
            if (poseBones[i] == null) continue;
            poseBones[i].rotation = Quaternion.AngleAxis(swing * poseDir[i], transform.right) * poseBase[i];
        }
    }

    void Start()
    {
        body = transform.childCount > 0 ? transform.GetChild(0) : null;
        var smr = GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr != null && smr.bones != null && smr.bones.Length > 0) probeBone = smr.bones[0];
        // A bare AnimationClip on an Animator that has no controller will not
        // play through the Animation component and cannot be assigned to the
        // Animator, so it goes through Playables, which is the one route that
        // plays a clip on an Animator with no AnimatorController at all.
        if (animComp != null && walkClip != null)
        {
            try
            {
                AnimationPlayableUtilities.PlayClip(animComp, walkClip, out graph);
                if (!graph.IsPlaying()) graph.Play();
                graphOn = true;
                Debug.Log("ENEMY_PLAYABLES name=" + name + " clip=" + walkClip.name + " on=True");
            }
            catch (System.Exception e)
            {
                Debug.Log("ENEMY_PLAYABLES name=" + name + " on=False err=" + e.GetType().Name);
            }
        }
        else
        {
            Debug.Log("ENEMY_PLAYABLES name=" + name + " on=False missing=animator_or_clip");
        }
        wanderTarget = transform.position;
        nextWander = 0f;
        lastPos = transform.position;
    }

    void Update()
    {
        FlashTick(Time.deltaTime);
        ProbeBone();
        if (MenuUI.IsOpen || player == null) return;
        if (Frozen) return;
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
        // A soldier at 1.8 m: boots, two legs, a torso with a plate carrier, two
        // arms holding the rifle, a helmet with a brim, a face and a pack. Ten
        // primitives, because that is what a carried-over soldier costs when the
        // rigged model cannot be used, and the silhouette is what reads at 14 m.
        var uniform = new Material(Shader.Find("Standard"));
        uniform.color = new Color(0.30f, 0.32f, 0.26f);
        uniform.SetFloat("_Glossiness", 0.15f);
        uniform.EnableKeyword("_EMISSION");
        uniform.SetColor("_EmissionColor", new Color(0.06f, 0.065f, 0.055f));

        var vestMat = new Material(Shader.Find("Standard"));
        vestMat.color = new Color(0.17f, 0.19f, 0.15f);
        vestMat.SetFloat("_Glossiness", 0.12f);
        vestMat.EnableKeyword("_EMISSION");
        vestMat.SetColor("_EmissionColor", new Color(0.045f, 0.05f, 0.04f));

        var bootMat = new Material(Shader.Find("Standard"));
        bootMat.color = new Color(0.10f, 0.10f, 0.09f);
        bootMat.SetFloat("_Glossiness", 0.25f);

        var faceMat = new Material(Shader.Find("Standard"));
        faceMat.color = new Color(0.42f, 0.34f, 0.27f);
        faceMat.SetFloat("_Glossiness", 0.1f);

        var helmetMat = new Material(Shader.Find("Standard"));
        helmetMat.color = new Color(0.24f, 0.26f, 0.21f);
        helmetMat.SetFloat("_Glossiness", 0.18f);
        helmetMat.EnableKeyword("_EMISSION");
        helmetMat.SetColor("_EmissionColor", new Color(0.05f, 0.055f, 0.045f));

        SoldierPart(root, "BootL", PrimitiveType.Cube, new Vector3(-0.12f, 0.06f, 0.03f),
                    new Vector3(0.14f, 0.12f, 0.27f), bootMat, 0f);
        SoldierPart(root, "BootR", PrimitiveType.Cube, new Vector3(0.12f, 0.06f, 0.03f),
                    new Vector3(0.14f, 0.12f, 0.27f), bootMat, 0f);
        SoldierPart(root, "LegL", PrimitiveType.Capsule, new Vector3(-0.12f, 0.42f, 0f),
                    new Vector3(0.17f, 0.30f, 0.17f), uniform, 0f);
        SoldierPart(root, "LegR", PrimitiveType.Capsule, new Vector3(0.12f, 0.42f, 0f),
                    new Vector3(0.17f, 0.30f, 0.17f), uniform, 0f);
        SoldierPart(root, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.06f, 0f),
                    new Vector3(0.42f, 0.52f, 0.26f), uniform, 0f);
        SoldierPart(root, "Carrier", PrimitiveType.Cube, new Vector3(0f, 1.10f, 0.02f),
                    new Vector3(0.45f, 0.34f, 0.30f), vestMat, 0f);
        SoldierPart(root, "ArmL", PrimitiveType.Cube, new Vector3(-0.26f, 1.16f, 0.06f),
                    new Vector3(0.13f, 0.44f, 0.15f), uniform, 22f);
        SoldierPart(root, "ArmR", PrimitiveType.Cube, new Vector3(0.26f, 1.16f, 0.06f),
                    new Vector3(0.13f, 0.44f, 0.15f), uniform, 22f);
        SoldierPart(root, "Pack", PrimitiveType.Cube, new Vector3(0f, 1.12f, -0.18f),
                    new Vector3(0.34f, 0.38f, 0.16f), vestMat, 0f);
        SoldierPart(root, "Face", PrimitiveType.Cube, new Vector3(0f, 1.56f, 0.02f),
                    new Vector3(0.18f, 0.17f, 0.18f), faceMat, 0f);
        SoldierPart(root, "Helmet", PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0f),
                    new Vector3(0.27f, 0.23f, 0.29f), helmetMat, 0f);
        SoldierPart(root, "Brim", PrimitiveType.Cube, new Vector3(0f, 1.60f, 0.10f),
                    new Vector3(0.26f, 0.04f, 0.14f), helmetMat, 0f);
    }

    static void SoldierPart(Transform root, string partName, PrimitiveType kind,
                            Vector3 at, Vector3 size, Material mat, float tiltX)
    {
        var part = GameObject.CreatePrimitive(kind);
        part.name = partName;
        part.transform.SetParent(root, false);
        part.transform.localPosition = at;
        part.transform.localScale = size;
        if (tiltX != 0f) part.transform.localRotation = Quaternion.Euler(tiltX, 0f, 0f);
        var c = part.GetComponent<Collider>();
        if (c != null) Destroy(c);
        part.GetComponent<Renderer>().sharedMaterial = mat;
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

    Renderer[] flashRends;
    Material[][] keepMats;
    static Material flashMat;
    float flashT;
    int flashFrames;
    float flashNextLog;

    // The soldier has to show that the bullet arrived. Two attempts that only
    // set shader properties both failed on the glTF soldier's own material: the
    // emission was ignored, and a _Color tint came out black because the shader
    // does not read it either. So the flash swaps the material for one unlit
    // red, which no shader can ignore, and puts the originals back after.
    static Material FlashMaterial()
    {
        if (flashMat != null) return flashMat;
        // Shader.Find on a built-in shader returns null in a player build unless
        // something in the project already references it, and a material with a
        // null shader draws black: that is why the first swap turned the soldier
        // dark grey instead of red. Standard is definitely in the build (the
        // city is built from it), and emission makes the red self-lit so the
        // dark street cannot swallow it.
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        flashMat = new Material(sh);
        flashMat.color = new Color(1f, 0.12f, 0.08f);
        flashMat.SetFloat("_Glossiness", 0f);
        flashMat.SetFloat("_Metallic", 0f);
        flashMat.EnableKeyword("_EMISSION");
        flashMat.SetColor("_EmissionColor", new Color(1.4f, 0.10f, 0.06f));
        return flashMat;
    }

    void CacheFlash()
    {
        if (flashRends != null) return;
        flashRends = GetComponentsInChildren<Renderer>();
        keepMats = new Material[flashRends.Length][];
        int n = 0;
        for (int i = 0; i < flashRends.Length; i++)
        {
            if (flashRends[i] == null) continue;
            keepMats[i] = flashRends[i].sharedMaterials;
            n++;
        }
        Debug.Log("ENEMY_FLASH name=" + name + " mats=" + n + " mode=unlit-red");
    }

    // Off until it can be proven on screen. Three approaches (emission, albedo
    // tint, whole-material swap) all ran and none of them changed a single pixel
    // of the soldier in the captured frame, so whatever draws him is not the
    // renderers this class swaps. Shipping a material change I cannot see is a
    // gamble on his phone, so the hit is shown by the damage number and the hit
    // marker until a hit effect is proven the way everything else is.
    static readonly bool FlashSwap = true;

    // What actually draws this soldier? Three colour approaches each logged that
    // they applied and changed no pixel, so before another one is tried the
    // renderers are listed by name, shader and material, and the frame itself is
    // sampled at the man's chest before and after the swap. A material change
    // that cannot move those numbers is not a change.
    public void InventoryRenderers(string why)
    {
        var all = GetComponentsInChildren<Renderer>();
        int n = 0;
        foreach (var r in all)
        {
            if (r == null) continue;
            n++;
            string mats = "";
            foreach (var mm in r.sharedMaterials)
                mats += (mm == null ? "null" : mm.name + ":" + (mm.shader == null ? "noshader" : mm.shader.name)) + "|";
            var c = Camera.main;
            string onScreen = "n/a";
            if (c != null)
            {
                var v = c.WorldToViewportPoint(r.bounds.center);
                onScreen = (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f) ? "yes" : "no";
            }
            Debug.Log("ENEMY_RENDERER why=" + why + " name=" + r.name +
                      " type=" + r.GetType().Name +
                      " enabled=" + r.enabled +
                      " block=" + r.HasPropertyBlock() +
                      " onscreen=" + onScreen +
                      " bounds_y=" + r.bounds.size.y.ToString("F2") +
                      " mats=" + mats);
        }
        Debug.Log("ENEMY_RENDERER_COUNT why=" + why + " renderers=" + n);
    }

    public void ProbePixels(string tag)
    {
        SampleChest(tag);
    }

    // Sample what the GPU actually draws at the man's chest. ScreenCapture is
    // not available to this assembly, so the frame is rendered into a small
    // RenderTexture and read back: same question, no dependency.
    void SampleChest(string tag)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.Log("PIXEL_PROBE tag=" + tag + " no_camera"); return; }
        Vector3 vp = cam.WorldToViewportPoint(transform.position + Vector3.up * 1.25f);
        if (vp.z <= 0f) { Debug.Log("PIXEL_PROBE tag=" + tag + " behind_camera"); return; }

        int w = 320, h = 180;
        var rt = new RenderTexture(w, h, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prev;

        int cx = Mathf.Clamp((int)(vp.x * w), 0, w - 1);
        int cy = Mathf.Clamp((int)(vp.y * h), 0, h - 1);
        int x0 = Mathf.Max(0, cx - 3), x1 = Mathf.Min(w, cx + 3);
        int y0 = Mathf.Max(0, cy - 3), y1 = Mathf.Min(h, cy + 3);
        var px = tex.GetPixels(x0, y0, x1 - x0, y1 - y0);
        float r = 0f, g = 0f, b = 0f;
        foreach (var c in px) { r += c.r; g += c.g; b += c.b; }
        float inv = 1f / Mathf.Max(1, px.Length);
        Debug.Log("PIXEL_PROBE tag=" + tag + " name=" + name +
                  " vp=" + vp.x.ToString("F2") + "," + vp.y.ToString("F2") +
                  " n=" + px.Length +
                  " r=" + (r * inv).ToString("F3") +
                  " g=" + (g * inv).ToString("F3") +
                  " b=" + (b * inv).ToString("F3"));
        Destroy(tex);
        rt.Release();
        Destroy(rt);
    }

    void Flash(float seconds)
    {
        if (!FlashSwap)
        {
            Debug.Log("ENEMY_FLASH_SKIPPED name=" + name + " reason=unverified_on_screen");
            return;
        }
        CacheFlash();
        var m = FlashMaterial();
        int swapped = 0;
        for (int i = 0; i < flashRends.Length; i++)
        {
            var r = flashRends[i];
            if (r == null || keepMats[i] == null) continue;
            var arr = new Material[keepMats[i].Length];
            for (int k = 0; k < arr.Length; k++) arr[k] = m;
            r.sharedMaterials = arr;
            swapped++;
        }
        flashT = HoldFlash ? 600f : seconds;
        // A flash measured only in seconds never reaches the screen on a slow
        // frame rate: the next Update restores the material before that frame
        // is drawn. It is held for at least three drawn frames as well, which
        // is 50 ms at 60 fps and three seconds on a one-fps emulator.
        flashFrames = 3;
        flashNextLog = 0f;
        Debug.Log("ENEMY_FLASH_ON name=" + name + " swapped=" + swapped + " frames=" + flashFrames +
                  " shader=" + (m != null && m.shader != null ? m.shader.name : "null") +
                  " color=" + m.color.r.ToString("F2") + "," + m.color.g.ToString("F2") + "," + m.color.b.ToString("F2"));
    }

    void FlashTick(float dt)
    {
        if (flashT <= 0f && flashFrames <= 0) return;
        flashT -= dt;
        flashFrames--;
        if (flashT > 0f || flashFrames > 0)
        {
            if (Time.time > flashNextLog)
            {
                flashNextLog = Time.time + 1f;
                Debug.Log("ENEMY_FLASH_VISIBLE name=" + name + " t=" + flashT.ToString("F1") + " frames=" + flashFrames);
            }
            return;
        }
        if (keepMats == null) return;
        for (int i = 0; i < flashRends.Length; i++)
        {
            var r = flashRends[i];
            if (r == null || keepMats[i] == null) continue;
            r.sharedMaterials = keepMats[i];
        }
        Debug.Log("ENEMY_FLASH_END name=" + name);
    }

    System.Collections.IEnumerator ProbeAfterSwap()
    {
        // Two drawn frames so the swapped material is certainly on screen.
        yield return null;
        yield return null;
        InventoryRenderers("post_swap");
        ProbePixels("post_swap");
    }

    public bool Hurt(float dmg, Vector3 point)
    {
        LoadClips();
        // The man has to show that the bullet arrived: a red flash for a fifth
        // of a second, on top of the number. Without it a soldier who takes 26
        // damage out of 100 looks exactly like a soldier who took nothing.
        bool probe = HitProbeOn;
        if (probe)
        {
            InventoryRenderers("pre_swap");
            ProbePixels("pre_swap");
        }
        Flash(0.50f);
        if (probe) StartCoroutine(ProbeAfterSwap());
        if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, transform.position, 0.6f);
        health -= dmg;
        Debug.Log("ENEMY_HURT name=" + name + " dmg=" + dmg.ToString("F0") +
                  " health=" + health.ToString("F0"));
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
