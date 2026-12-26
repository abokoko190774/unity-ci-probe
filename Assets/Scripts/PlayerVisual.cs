using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

// Loads the rigged Quaternius character (body plus clothing meshes bound to the
// same skeleton) once, clones it for the six players, and drives its locomotion
// clips: Running_A while he moves, Idle_A when he stands, and a leg swing for
// the kick, since the animation library has no kick clip.
public class PlayerVisual : MonoBehaviour
{
    static GameObject template;
    static AnimationClip[] clips;
    static bool loading;
    static bool failed;

    static readonly string[] Clothing = { "tee.glb", "shorts.glb", "boots.glb", "hair.glb" };

    PlayerController controller;
    GameObject fallback;
    GameObject model;
    Animation anim;
    Transform upperLegR, lowerLegR, upperLegL, lowerLegL, headBone;
    Transform footL, footR;

    // Kit detail. The asset pack has no socks, and bare legs from the shorts
    // into the boots were the strongest "doll" cue at this camera distance, so
    // the socks are our own geometry: a tapered cylinder rigidly parented to
    // each lower-leg bone, which follows the knee without skinning.
    GameObject sockRoot;
    readonly List<GameObject> sockParts = new List<GameObject>();
    bool socksOn;
    // Off by default: the first build with them on replaced the players with
    // a red capsule, so the geometry is wrong somewhere and it does not ship
    // until a frame says what it actually measures. The X toggle still builds
    // them, and SOCKS_SIZE logs the world size, so one run gives the number.
    const bool SocksOnByDefault = false;
    Color sockKit;
    int kitSeed;
    GameObject shadow;
    static Texture2D shadowTex;
    static bool shadowFailed;
    static int shadowCount;
    // The rig's head is nearly two fifths of the body, which at this camera
    // distance reads as a blob with a shirt. Shrinking it brings the legs and
    // the run cycle back into view.
    const float HeadScale = 0.62f;
    string playing;
    float kickTimer;
    Quaternion kickFrom;

    int rosterIndex;
    Color accent = Color.white;

    public void Init(PlayerController pc, GameObject fallbackBody, Color kit, bool faceRight, int roster)
    {
        controller = pc;
        fallback = fallbackBody;
        sockKit = kit;
        rosterIndex = roster;
        accent = Roster.AccentFor(roster);
        kitSeed = Mathf.Abs(gameObject.name.GetHashCode());
        Roster.Entry who = Roster.For(roster);
        if (who != null)
            Debug.Log("ROSTER idx=" + roster + " name=" + who.Name + " archetype=" + who.Archetype +
                      " zone=" + who.Accent);
        Load(kit, faceRight);
    }

    async void Load(Color kit, bool faceRight)
    {
        bool ok = await EnsureTemplate();
        if (!ok || this == null || gameObject == null) return;

        model = Instantiate(template, transform);
        model.name = "Model";
        model.SetActive(true);

        // The model's own forward is +Z; turn him to face the goal he attacks.
        model.transform.localRotation = Quaternion.Euler(0f, faceRight ? 90f : -90f, 0f);

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float height = Mathf.Max(0.1f, b.size.y);
            float scale = GameBootstrap.HumanHeight / height;
            model.transform.localScale = Vector3.one * scale;
            // Where the feet end up once the model is scaled about the player root,
            // then drop the model so the feet stand on the pitch.
            float pivotY = transform.position.y;
            float feetWorldY = pivotY + (b.min.y - pivotY) * scale;
            model.transform.localPosition = new Vector3(0f, -feetWorldY, 0f);
            Debug.Log("MODEL_FIT height=" + height.ToString("F2") + " scale=" + scale.ToString("F2") +
                      " feet=" + feetWorldY.ToString("F2"));
        }

        // The glTF importer's own shader is not in the build, which leaves the
        // characters magenta. Build plain Standard materials from the glTF base
        // colours instead, with the shirt and shorts in the team kit colour.
        for (int i = 0; i < renderers.Length; i++)
        {
            string matName = renderers[i].sharedMaterial != null ? renderers[i].sharedMaterial.name : "";
            // The importer leaves material names empty, so the mesh name is what
            // identifies skin, hair, shirt, trousers and boots.
            string key = (matName + " " + renderers[i].gameObject.name).ToLower();
            Shader sh = Shader.Find("Legacy Shaders/Diffuse");
            if (sh == null) sh = Shader.Find("Diffuse");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null)
            {
                Debug.Log("MODEL_NO_SHADER");
                continue;
            }
            Material m = new Material(sh);
            m.color = ColorFor(key, kit, kitSeed, accent);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            renderers[i].material = m;
            if (i < 8) Debug.Log("MODEL_MAT " + key + " -> " + m.color);
        }

        headBone = FindBone("head");
        upperLegR = FindBone("upperleg.r");
        lowerLegR = FindBone("lowerleg.r");
        upperLegL = FindBone("upperleg.l");
        lowerLegL = FindBone("lowerleg.l");
        footR = FindBone("foot.r");
        footL = FindBone("foot.l");
        BuildShadow();
        if (SocksOnByDefault) BuildSocks();

        if (clips != null && clips.Length > 0)
        {
            // Clip paths start at the "Rig_Medium" node, so the Animation component
            // must sit on its parent for the paths to resolve.
            Transform rig = null;
            Transform[] all = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "Rig_Medium") { rig = all[i]; break; }
            }
            Transform host = (rig != null && rig.parent != null) ? rig.parent : model.transform;
            anim = host.gameObject.AddComponent<Animation>();
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                anim.AddClip(clips[i], clips[i].name);
            }
            anim.playAutomatically = false;
            Play("Idle_A");
        }

        if (fallback != null) fallback.SetActive(false);
        Debug.Log("MODEL_BONES upperleg=" + (upperLegR != null) + " clips=" + (clips == null ? 0 : clips.Length));
    }

    static async Task<bool> EnsureTemplate()
    {
        if (template != null) return true;
        if (failed) return false;
        if (loading)
        {
            while (loading) await Task.Yield();
            return template != null;
        }
        loading = true;
        string dir = Application.streamingAssetsPath;
        // Build the template hidden. While it loads it holds the glTF importer's
        // own materials, whose shader is not in the build, so a visible template
        // draws as a magenta unscaled body standing at the world origin.
        GameObject root = new GameObject("CharacterTemplate");
        root.SetActive(false);

        GltfImport body = new GltfImport();
        bool ok = await body.Load(Combine(dir, "body.glb"));
        if (ok) ok = await body.InstantiateMainSceneAsync(root.transform);
        if (!ok)
        {
            Debug.Log("MODEL_LOAD_FAILED body");
            failed = true;
            loading = false;
            Object.Destroy(root);
            return false;
        }

        for (int i = 0; i < Clothing.Length; i++)
        {
            GltfImport cloth = new GltfImport();
            if (!await cloth.Load(Combine(dir, Clothing[i])))
            {
                Debug.Log("MODEL_CLOTHING_FAILED " + Clothing[i]);
                continue;
            }
            GameObject temp = new GameObject(Clothing[i]);
            temp.SetActive(false);
            if (await cloth.InstantiateMainSceneAsync(temp.transform)) AttachClothing(root, temp, Clothing[i]);
            else Object.Destroy(temp);
        }

        List<AnimationClip> all = new List<AnimationClip>();
        string[] animFiles = { "move.glb", "general.glb" };
        for (int i = 0; i < animFiles.Length; i++)
        {
            GltfImport a = new GltfImport();
            ImportSettings settings = new ImportSettings { AnimationMethod = AnimationMethod.Legacy };
            if (!await a.Load(Combine(dir, animFiles[i]), importSettings: settings))
            {
                Debug.Log("MODEL_ANIM_FAILED " + animFiles[i]);
                continue;
            }
            AnimationClip[] c = a.GetAnimationClips();
            if (c != null) all.AddRange(c);
        }
        clips = all.ToArray();
        Debug.Log("MODEL_CLIPS " + clips.Length);

        root.SetActive(false);
        Object.DontDestroyOnLoad(root);
        template = root;
        loading = false;
        return true;
    }

    static string Combine(string dir, string file)
    {
        return dir + "/" + file;
    }

    // The clothing files each carry their own copy of the same skeleton. Rebind
    // their meshes onto the body's bones so they move with the body.
    static void AttachClothing(GameObject bodyRoot, GameObject temp, string tag)
    {
        Dictionary<string, Transform> map = new Dictionary<string, Transform>();
        Transform[] bodyBones = bodyRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bodyBones.Length; i++) map[bodyBones[i].name] = bodyBones[i];

        SkinnedMeshRenderer[] smrs = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        List<GameObject> keep = new List<GameObject>();
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            Transform[] bones = smr.bones;
            Transform[] rebind = new Transform[bones.Length];
            for (int b = 0; b < bones.Length; b++)
            {
                Transform t = bones[b];
                rebind[b] = (t != null && map.ContainsKey(t.name)) ? map[t.name] : t;
            }
            smr.bones = rebind;
            if (smr.rootBone != null && map.ContainsKey(smr.rootBone.name)) smr.rootBone = map[smr.rootBone.name];
            GameObject go = smr.gameObject;
            go.name = tag + "_" + go.name;
            keep.Add(go);
        }
        for (int i = 0; i < keep.Count; i++)
        {
            keep[i].transform.SetParent(bodyRoot.transform, false);
            keep[i].transform.localPosition = Vector3.zero;
            keep[i].transform.localRotation = Quaternion.identity;
            keep[i].transform.localScale = Vector3.one;
        }
        Object.Destroy(temp);
    }

    static Color ColorFor(string matName, Color kit, int seed)
    {
        return ColorFor(matName, kit, seed, Color.white);
    }

    static Color ColorFor(string matName, Color kit, int seed, Color accent)
    {
        if (matName.Contains("eyeshine")) return new Color(0.96f, 0.94f, 0.90f);
        if (matName.Contains("eye")) return new Color(0.02f, 0.012f, 0.008f);
        if (matName.Contains("leglower")) return Color.Lerp(kit, new Color(0.03f, 0.03f, 0.05f), 0.25f);
        if (matName.Contains("skin")) return new Color(0.87f, 0.58f, 0.35f);
        if (matName.Contains("hair")) return new Color(0.11f, 0.045f, 0.02f);
        if (matName.Contains("mouth")) return new Color(0.38f, 0.07f, 0.05f);
        if (matName.Contains("belt")) return new Color(0.15f, 0.07f, 0.03f);
        // Boots vary per player, which costs nothing here and stops the team
        // reading as one kit sheet: four near-white and near-black pairs.
        // The colour zone. Three small surfaces carry the player's own colour and
        // the kit keeps the team's: the collar band at the neck, the belt at the
        // waist, and the boots. Small on purpose - an accent as loud as the shirt
        // would make the two teams read as four.
        if (matName.Contains("boot")) return Color.Lerp(accent, new Color(0.06f, 0.06f, 0.07f), 0.25f);
        if (matName.Contains("belt")) return Color.Lerp(accent, new Color(0.05f, 0.04f, 0.03f), 0.45f);
        if (matName.Contains("linen") || matName.Contains("collar")) return accent;
        if (matName.Contains("brow")) return new Color(0.11f, 0.045f, 0.02f);
        if (matName.Contains("shirt") || matName.Contains("tee")) return kit;
        // Shorts near white rather than a darker shade of the shirt: at this
        // camera distance a red-on-red or blue-on-blue kit reads as one blob,
        // while red-and-white against blue-and-white reads as two teams.
        // Dark shorts in the kit's own colour, never white ones. Red shirt with
        // white shorts is another club's identity; a shade of our own kit is not.
        if (matName.Contains("trouser") || matName.Contains("short")) return Color.Lerp(kit, new Color(0.03f, 0.03f, 0.05f), 0.45f);
        return new Color(0.8f, 0.8f, 0.8f);
    }

    Transform FindBone(string name)
    {
        if (model == null) return null;
        Transform[] all = model.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == name) return all[i];
        }
        return null;
    }

    static bool loggedPlay;

    void Play(string name)
    {
        if (anim == null || playing == name) return;
        if (anim.GetClip(name) == null) return;
        anim.Play(name);
        playing = name;
        if (!loggedPlay)
        {
            loggedPlay = true;
            Debug.Log("MODEL_PLAY " + name + " isPlaying=" + anim.isPlaying);
        }
    }

    // ---------- kit detail ----------

    void ToggleSocks()
    {
        if (sockParts.Count == 0) BuildSocks();
        socksOn = !socksOn;
        for (int i = 0; i < sockParts.Count; i++)
        {
            if (sockParts[i] != null) sockParts[i].SetActive(socksOn);
        }
        Debug.Log("SOCKS_STATE on=" + socksOn + " parts=" + sockParts.Count);
    }

    // A sock from just below the knee down over the boot top, in the kit
    // colour, with a pale turnover band at the top. Parented to the lower-leg
    // bone so it follows the knee without being skinned, which is why it stops
    // short of the joint: a rigid tube through a bending knee creases.
    void BuildSocks()
    {
        if (socksOn) return;
        Shader sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Diffuse");
        if (sh == null) sh = Shader.Find("Standard");
        if (sh == null)
        {
            Debug.Log("SOCKS_NO_SHADER");
            return;
        }

        Material sock = new Material(sh);
        sock.color = Color.Lerp(sockKit, Color.white, 0.08f);
        Material band = new Material(sh);
        band.color = new Color(0.94f, 0.94f, 0.95f);

        if (sockRoot == null)
        {
            sockRoot = new GameObject("Socks");
            sockRoot.transform.SetParent(model.transform, false);
        }

        bool a = BuildSockLeg(lowerLegR, footR, sock, band, "r");
        bool b = BuildSockLeg(lowerLegL, footL, sock, band, "l");
        socksOn = a && b;
        for (int i = 0; i < sockParts.Count; i++)
        {
            if (sockParts[i] != null) sockParts[i].SetActive(socksOn);
        }
        Debug.Log("SOCKS_STATE on=" + socksOn + " r=" + a + " l=" + b);
    }

    bool BuildSockLeg(Transform knee, Transform foot, Material sock, Material band, string tag)
    {
        if (knee == null || foot == null)
        {
            Debug.Log("SOCKS_NO_BONE " + tag);
            return false;
        }
        // Sized from the player rather than from the bone distance: knee to foot
        // measured 11 cm on a 1.8 m player, which put a 9 cm sock at his ankle
        // and made the whole pass invisible. A sock is a fifth of his height and
        // a little wider than his calf, and that does not depend on where the
        // rig happens to put its joints.
        Bounds pb = ModelBounds();
        float height = pb.size.y;
        if (height < 0.5f)
        {
            Debug.Log("SOCKS_NO_BOUNDS " + tag + " h=" + height.ToString("F3"));
            return false;
        }
        float sockLen = height * 0.22f;
        float radius = height * 0.032f;

        Vector3 up = knee.position - foot.position;
        if (up.sqrMagnitude < 0.0001f) up = Vector3.up;
        up.Normalize();

        // Anchored at the ankle and rising up the leg, so it starts inside the
        // boot and stops well below the knee where the joint bends.
        Vector3 bottom = foot.position + up * (height * 0.035f);
        Vector3 top = bottom + up * sockLen;
        Vector3 mid = (bottom + top) * 0.5f;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, up);
        Vector3 parentScale = knee.lossyScale;

        GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tube.name = "Sock" + tag;
        Collider c = tube.GetComponent<Collider>();
        if (c != null) Destroy(c);
        tube.transform.SetParent(knee, true);
        tube.transform.position = mid;
        tube.transform.rotation = rot;
        tube.transform.localScale = new Vector3(radius * 2f / Mathf.Max(0.0001f, parentScale.x),
                                               sockLen * 0.5f / Mathf.Max(0.0001f, parentScale.y),
                                               radius * 2f / Mathf.Max(0.0001f, parentScale.z));
        Renderer tr = tube.GetComponent<Renderer>();
        if (tr != null)
        {
            tr.sharedMaterial = sock;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        sockParts.Add(tube);

        float bandLen = sockLen * 0.22f;
        GameObject turn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        turn.name = "SockBand" + tag;
        Collider bc = turn.GetComponent<Collider>();
        if (bc != null) Destroy(bc);
        turn.transform.SetParent(knee, true);
        turn.transform.position = top - up * (bandLen * 0.5f);
        turn.transform.rotation = rot;
        turn.transform.localScale = new Vector3(radius * 2.12f / Mathf.Max(0.0001f, parentScale.x),
                                                bandLen * 0.5f / Mathf.Max(0.0001f, parentScale.y),
                                                radius * 2.12f / Mathf.Max(0.0001f, parentScale.z));
        Renderer br = turn.GetComponent<Renderer>();
        if (br != null)
        {
            br.sharedMaterial = band;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        sockParts.Add(turn);

        return true;
    }

    // A soft contact shadow under the feet. There is no shadow-casting light in
    // this scene, and without something on the ground the players read as
    // hovering; a baked radial gradient costs one draw call and cannot go wrong
    // the way a real-time shadow can.
    void BuildShadow()
    {
        if (shadow != null || shadowFailed) return;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Transparent/Diffuse");
        if (sh == null)
        {
            shadowFailed = true;
            Debug.Log("SHADOW_NO_SHADER");
            return;
        }
        if (shadowTex == null) shadowTex = RadialTexture(64);

        Material m = new Material(sh);
        m.mainTexture = shadowTex;
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);

        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "ContactShadow";
        Collider c = q.GetComponent<Collider>();
        if (c != null) Destroy(c);
        Renderer r = q.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        q.transform.SetParent(transform, false);
        q.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
        shadow = q;
        shadowCount++;
        Debug.Log("SHADOW_ON shader=" + sh.name + " n=" + shadowCount);
    }

    static Texture2D RadialTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color(0f, 0f, 0f, a * 0.55f);
            }
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    static string Fmt3(Vector3 v)
    {
        return v.x.ToString("F3") + "," + v.y.ToString("F3") + "," + v.z.ToString("F3");
    }

    // What the game is actually drawing for this player, so the sock's size has
    // something to be compared against.
    Bounds ModelBounds()
    {
        Renderer[] rs = model != null ? model.GetComponentsInChildren<Renderer>() : null;
        if (rs == null || rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    void LateUpdate()
    {
        if (model == null || controller == null) return;
        // The sock pass is judged from two frames of the same build, so the
        // harness flips it with a key event rather than needing a rebuild.
        if (Input.GetKeyDown(KeyCode.X)) ToggleSocks();
        if (headBone != null && Mathf.Abs(headBone.localScale.x - HeadScale) > 0.001f)
            headBone.localScale = Vector3.one * HeadScale;
        float speed = controller.PlanarSpeed();

        if (kickTimer > 0f)
        {
            kickTimer -= Time.deltaTime;
            float k = Mathf.Clamp01(1f - kickTimer / 0.34f);
            float swing = Mathf.Sin(k * Mathf.PI);
            if (upperLegR != null) upperLegR.localRotation = kickFrom * Quaternion.Euler(-70f * swing, 0f, 0f);
            if (lowerLegR != null) lowerLegR.localRotation = Quaternion.Euler(35f * swing, 0f, 0f);
            if (kickTimer <= 0f) playing = null;
            return;
        }

        if (controller.JustKicked)
        {
            controller.JustKicked = false;
            kickTimer = 0.34f;
            if (upperLegR != null) kickFrom = upperLegR.localRotation;
            return;
        }

        // Turn to face the way he is actually going, at his own maximum rate.
        // This was one slerp factor for everybody, which is not a turn rate: a
        // fixed fraction per frame turns a big angle fast and a small one slow,
        // so "slow to turn" could not exist. A degrees-per-second cap means
        // صخرة at 210 is visibly still coming round while نحلة at 330 has already
        // planted his feet.
        Vector3 dir = controller.FacingDir();
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float turnRate = controller.Stats != null ? controller.Stats.Turn : 240f;
        model.transform.localRotation = Quaternion.RotateTowards(model.transform.localRotation,
            Quaternion.Euler(0f, targetYaw, 0f), turnRate * Time.deltaTime);

        GameBootstrap g = GameBootstrap.I;
        if (g != null && g.celebrating && controller.IsAi == g.celebratePlayerTeam) Play("Throw");
        else if (controller.IsAirborne()) Play("Jump_Full_Short");
        else if (speed > 0.6f)
        {
            Play("Running_A");
            if (anim != null)
            {
                AnimationState st = anim["Running_A"];
                if (st != null)
                {
                    float rate = Mathf.Clamp(speed / 4.2f, 0.55f, 1.8f);
                    if (controller.Dashing) rate = 2.6f;
                    st.speed = rate;
                }
            }
        }
        else Play("Idle_A");
    }
}
