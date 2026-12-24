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
    // The rig's head is nearly two fifths of the body, which at this camera
    // distance reads as a blob with a shirt. Shrinking it brings the legs and
    // the run cycle back into view.
    const float HeadScale = 0.62f;
    string playing;
    float kickTimer;
    Quaternion kickFrom;

    public void Init(PlayerController pc, GameObject fallbackBody, Color kit, bool faceRight)
    {
        controller = pc;
        fallback = fallbackBody;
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
            m.color = ColorFor(key, kit);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            renderers[i].material = m;
            if (i < 8) Debug.Log("MODEL_MAT " + key + " -> " + m.color);
        }

        headBone = FindBone("head");
        upperLegR = FindBone("upperleg.r");
        lowerLegR = FindBone("lowerleg.r");
        upperLegL = FindBone("upperleg.l");
        lowerLegL = FindBone("lowerleg.l");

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

    static Color ColorFor(string matName, Color kit)
    {
        if (matName.Contains("eyeshine")) return Color.white;
        if (matName.Contains("eye")) return new Color(0.02f, 0.012f, 0.008f);
        if (matName.Contains("leglower")) return Color.Lerp(kit, Color.white, 0.72f);
        if (matName.Contains("skin")) return new Color(0.87f, 0.58f, 0.35f);
        if (matName.Contains("hair")) return new Color(0.11f, 0.045f, 0.02f);
        if (matName.Contains("mouth")) return new Color(0.38f, 0.07f, 0.05f);
        if (matName.Contains("belt")) return new Color(0.15f, 0.07f, 0.03f);
        if (matName.Contains("boot")) return new Color(0.93f, 0.94f, 0.96f);
        if (matName.Contains("linen") || matName.Contains("collar")) return new Color(0.92f, 0.88f, 0.79f);
        if (matName.Contains("brow")) return new Color(0.11f, 0.045f, 0.02f);
        if (matName.Contains("shirt") || matName.Contains("tee")) return kit;
        // Shorts near white rather than a darker shade of the shirt: at this
        // camera distance a red-on-red or blue-on-blue kit reads as one blob,
        // while red-and-white against blue-and-white reads as two teams.
        if (matName.Contains("trouser") || matName.Contains("short")) return Color.Lerp(kit, Color.white, 0.86f);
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

    void LateUpdate()
    {
        if (model == null || controller == null) return;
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

        // Turn to face the way he is actually going, smoothly.
        Vector3 dir = controller.FacingDir();
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        model.transform.localRotation = Quaternion.Slerp(model.transform.localRotation,
            Quaternion.Euler(0f, targetYaw, 0f), Mathf.Clamp01(Time.deltaTime * 12f));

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
