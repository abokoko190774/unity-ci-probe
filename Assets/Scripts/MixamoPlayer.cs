using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// The player character: a Mixamo model on a Unity Humanoid rig, animated by real
// clips through a Playable graph.
//
// Materials are built here, not imported: the FBX comes in with no materials and no
// textures, and each submesh is identified by its triangle count against the numbers
// in the archive's README. That is why the kit can be recoloured per player without
// a texture map, and why the import carries no images at all.
public class MixamoPlayer : MonoBehaviour
{
    // Remy's parts, from README_meshes.txt: 7 parts, 6 materials, 24,323 triangles.
    const int TrisBody = 9220;
    const int TrisShirt = 3081;
    const int TrisShorts = 3208;
    const int TrisBoots = 4592;
    const int TrisHair = 3111;
    const int TrisEyes = 1040;
    const int TrisLashes = 71;

    static bool tried;
    static bool ready;
    static GameObject remy;
    static AnimationClip[] clips;   // idle, jog, sprint, kick, jump, victory

    public static bool Available { get { return EnsureAssets(); } }

    static bool EnsureAssets()
    {
        if (tried) return ready;
        tried = true;
        remy = Resources.Load<GameObject>("characters/Remy_Mesh");
        AnimationClip[] all = Resources.LoadAll<AnimationClip>("anims");
        clips = new AnimationClip[6];
        // Unity names a clip after the animation inside the FBX, not after the file,
        // so a name filter on "remy" matched nothing and every slot stayed empty.
        // Two passes: Remy's clips first, then anything else that fits the slot, so a
        // rename cannot empty the rig again.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                string n = all[i].name.ToLower();
                bool remy = n.Contains("remy");
                if (pass == 0 && !remy) continue;
                if (pass == 1 && remy) continue;
                int slot = -1;
                if (n.Contains("idle")) slot = 0;
                else if (n.Contains("jog")) slot = 1;
                else if (n.Contains("sprint")) slot = 2;
                else if (n.Contains("kick")) slot = 3;
                else if (n.Contains("jump")) slot = 4;
                else if (n.Contains("victory")) slot = 5;
                if (slot >= 0 && clips[slot] == null)
                {
                    clips[slot] = all[i];
                    Debug.Log("MIXAMO_CLIP slot=" + slot + " name=" + all[i].name);
                }
            }
        }
        int have = 0;
        for (int i = 0; i < clips.Length; i++) if (clips[i] != null) have++;
        ready = remy != null;
        Debug.Log("MIXAMO_ASSETS remy=" + (remy != null) + " clipsFound=" + all.Length +
                  " slotsFilled=" + have +
                  " idle=" + (clips[0] != null) + " jog=" + (clips[1] != null) +
                  " sprint=" + (clips[2] != null) + " kick=" + (clips[3] != null) +
                  " jump=" + (clips[4] != null) + " victory=" + (clips[5] != null));
        return ready;
    }

    PlayerController pc;
    Color kit;
    bool isAway;
    bool faceRight;
    int rosterIndex;
    Animator anim;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] plays;
    float[] weight;
    int action = -1;
    float actionUntil;
    Renderer[] renderers;

    public void Init(PlayerController controller, bool away, bool face, int roster)
    {
        pc = controller;
        isAway = away;
        kit = away ? new Color(0.18f, 0.54f, 0.76f) : new Color(0.88f, 0.29f, 0.18f);
        faceRight = face;
        rosterIndex = roster;
        Roster.Entry who = Roster.For(roster);
        Debug.Log("ROSTER idx=" + roster + " name=" + (roster < 0 ? "الجون" : (who != null ? who.Name : "")) +
                  " archetype=" + (who != null ? who.Archetype : "") +
                  " zone=" + (who != null ? who.Accent : "#ffffff"));
        Load();
    }

    void Load()
    {
        if (remy == null) return;
        GameObject model = Instantiate(remy, transform);
        model.name = "Model";
        model.transform.localRotation = Quaternion.Euler(0f, faceRight ? 90f : -90f, 0f);
        // Scale varies a little per man so two bodies do not read as one clone army,
        // and every one of them is exactly HumanHeight tall so the collider matches.
        float vary = 0.94f + (Mathf.Abs(rosterIndex * 37 % 11) / 10f) * 0.10f;
        renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Debug.Log("MIXAMO_NO_RENDERER"); return; }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        float height = Mathf.Max(0.1f, b.size.y);
        float scale = GameBootstrap.HumanHeight / height * vary;
        model.transform.localScale = Vector3.one * scale;
        float feetWorldY = transform.position.y + (b.min.y - transform.position.y) * scale;
        model.transform.localPosition = new Vector3(0f, -feetWorldY, 0f);
        Debug.Log("MODEL_FIT height=" + height.ToString("F2") + " scale=" + scale.ToString("F2") +
                  " feet=" + feetWorldY.ToString("F2"));

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderers[i].receiveShadows = true;
        }

        SkinnedMeshRenderer skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (skin != null) BuildMaterials(skin);
        BuildContactShadow();

        anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        BuildGraph();
    }

    // A soft dark blob under the feet. The realtime shadow is configured, but a
    // contact shadow is what pins a body to the ground at this camera distance, and
    // a blob cannot be culled by a shadow distance or lost under the ambient floor.
    void BuildContactShadow()
    {
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        if (sh == null) return;
        Material m = new Material(sh);
        m.mainTexture = RadialTexture(64);
        m.color = new Color(0f, 0f, 0f, 0.62f);
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Collider c = q.GetComponent<Collider>();
        if (c != null) Destroy(c);
        q.name = "ContactShadow";
        Debug.Log("CONTACT_SHADOW built=True who=" + gameObject.name);
        q.transform.SetParent(transform, false);
        q.transform.localPosition = new Vector3(0f, -GameBootstrap.HumanHeight * 0.47f, 0f);
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
        Renderer r = q.GetComponent<Renderer>();
        if (r != null)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    static Texture2D RadialTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    void BuildMaterials(SkinnedMeshRenderer skin)
    {
        Mesh mesh = skin.sharedMesh;
        if (mesh == null) { Debug.Log("MIXAMO_NO_MESH"); return; }
        int n = mesh.subMeshCount;
        Material[] mats = new Material[n];
        Material[] imported = skin.sharedMaterials;
        string map = "";
        for (int i = 0; i < n; i++)
        {
            int tris = -1;
            try { tris = mesh.GetSubMesh(i).indexCount / 3; }
            catch { tris = -1; }
            string slot = (imported != null && i < imported.Length && imported[i] != null)
                ? imported[i].name.ToLower() : "";
            string role;
            Color c = RoleColour(slot, tris, out role);
            // Standard, not a rim shader. A fresnel edge on a twenty pixel player
            // reads as a neon halo, which is the cheap look, and it costs a pass on
            // fourteen of them. The edge that separates a dark shirt from a dark floor
            // is drawn by a light from behind instead: see the rim light in the
            // lighting setup.
            Shader sh = Shader.Find("Standard");
            Material m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", role == "boots" ? 0.55f : 0.12f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            mats[i] = m;
            map += " " + i + ":" + role + "[" + slot + "]" + tris;
        }
        skin.sharedMaterials = mats;
        Debug.Log("MIXAMO_MATS submeshes=" + n + map);
    }

    // Every part is identified by its triangle count, which is the only stable name a
    // material-less import leaves. The numbers are from the archive's own README.
    // The imported material's own name is the reliable label: Topmat is the shirt,
    // Bottommat the shorts, Bodymat the skin, Shoesmat the boots. The triangle counts
    // from the archive's README are the fallback if a name ever comes through empty.
    Color RoleColour(string slot, int tris, out string role)
    {
        if (slot.Contains("top")) { role = "shirt"; return Roster.Shirt(rosterIndex, isAway); }
        if (slot.Contains("bottom")) { role = "shorts"; return Roster.Shorts(rosterIndex, isAway); }
        if (slot.Contains("body")) { role = "body"; return Hex("#d9a882"); }
        if (slot.Contains("shoe") || slot.Contains("boot")) { role = "boots"; return Hex("#14100e"); }
        if (slot.Contains("hair")) { role = "hair"; return Hex("#1b1410"); }
        if (slot.Contains("lash") || slot.Contains("eye")) { role = "face"; return Hex("#120e0c"); }

        if (tris == TrisBody) { role = "body"; return Hex("#d9a882"); }
        if (tris == TrisShirt) { role = "shirt"; return Roster.Shirt(rosterIndex, isAway); }
        if (tris == TrisShorts) { role = "shorts"; return Roster.Shorts(rosterIndex, isAway); }
        if (tris == TrisBoots) { role = "boots"; return Hex("#14100e"); }
        if (tris == TrisHair) { role = "hair"; return Hex("#1b1410"); }
        if (tris == TrisEyes || tris == TrisLashes) { role = "face"; return Hex("#120e0c"); }
        role = "other";
        return Color.Lerp(kit, Color.black, 0.15f);
    }

    static Color Hex(string h)
    {
        Color c;
        return ColorUtility.TryParseHtmlString(h, out c) ? c : Color.gray;
    }

    void BuildGraph()
    {
        if (anim == null) return;
        graph = PlayableGraph.Create("mixamo");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        AnimationPlayableOutput port = AnimationPlayableOutput.Create(graph, "anim", anim);
        mixer = AnimationMixerPlayable.Create(graph, 6);
        plays = new AnimationClipPlayable[6];
        weight = new float[6];
        AnimationClip empty = new AnimationClip();
        for (int i = 0; i < 6; i++)
        {
            AnimationClip c = clips[i] != null ? clips[i] : empty;
            plays[i] = AnimationClipPlayable.Create(graph, c);
            graph.Connect(plays[i], 0, mixer, i);
            mixer.SetInputWeight(i, 0f);
        }
        port.SetSourcePlayable(mixer);
        if (plays[0].IsValid()) { mixer.SetInputWeight(0, 1f); weight[0] = 1f; }
        graph.Play();
        Debug.Log("MIXAMO_GRAPH playing=" + graph.IsPlaying() + " clips=" + graph.GetOutputCount());
    }

    void Update()
    {
        if (plays == null || !graph.IsValid()) return;
        float dt = Time.deltaTime;
        if (pc != null && pc.JustKicked && plays[3].IsValid())
        {
            pc.JustKicked = false;
            action = 3;
            actionUntil = Time.time + (float)clips[3].length * 0.85f;
            plays[3].SetTime(0.0);
        }
        if (action >= 0 && Time.time > actionUntil) action = -1;

        int want;
        if (action >= 0)
        {
            want = action;
        }
        else
        {
            float speed = pc != null ? pc.PlanarSpeed() : 0f;
            want = speed < 0.7f ? 0 : (speed < 5.4f ? 1 : 2);
            if (!plays[want].IsValid()) want = 0;
            // Play the locomotion clip at a rate that matches the ground he is
            // covering, so the feet are not skating at one speed all match.
            if (want > 0 && clips[want] != null && clips[want].length > 0.05f)
            {
                float nominal = want == 1 ? 4.6f : 7.2f;
                plays[want].SetSpeed(Mathf.Clamp(speed / nominal, 0.65f, 1.5f));
            }
        }
        for (int i = 0; i < 6; i++)
        {
            if (!plays[i].IsValid()) continue;
            float target = i == want ? 1f : 0f;
            weight[i] = Mathf.MoveTowards(weight[i], target, dt * (action >= 0 ? 10f : 6f));
            mixer.SetInputWeight(i, weight[i]);
        }
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
