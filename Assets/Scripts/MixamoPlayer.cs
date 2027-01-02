using System.Collections.Generic;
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
        // Loaded by path, not by name. Unity names a clip after the take inside the
        // FBX and Mixamo names every take the same thing, so a filter on the clip name
        // found nothing at all. The asset path is the file name, which is ours.
        string[] files = { "anim_Remy_Idle", "anim_Remy_JogForward", "anim_Remy_Sprint",
                           "anim_Remy_SoccerPenaltyKick", "anim_Remy_Jump", "anim_Remy_Victory" };
        AnimationClip[] byPath = new AnimationClip[6];
        for (int i = 0; i < files.Length; i++)
        {
            byPath[i] = Resources.Load<AnimationClip>("anims/" + files[i]);
            if (byPath[i] != null) Debug.Log("MIXAMO_CLIP slot=" + i + " path=" + files[i] + " take=" + byPath[i].name +
                " length=" + byPath[i].length.ToString("F3") +
                " frames=" + Mathf.RoundToInt(byPath[i].length * byPath[i].frameRate) +
                " legacy=" + byPath[i].legacy + " humanoid=" + byPath[i].isHumanMotion);
        }
        clips = byPath;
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

    // Which of the six he is, -1 for a keeper. The lineup lens sorts the squad by this so
    // the row runs in roster order, and the log names him with it.
    public int RosterIndex { get { return rosterIndex; } }
    Animator anim;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] plays;
    float[] weight;
    int action = -1;
    float actionUntil;
    // Once a second, for one man, everything needed to tell a frozen graph from a
    // frozen clip from a speed that never arrives. A player reported that the men
    // glide across the pitch in one pose, which is a fault that still frames cannot
    // show and this line can.
    float animLog = 1.0f;
    // Direct sampling: the graph's time advances but the pose does not - twenty seconds of
    // jogging with the right upper leg reading the same value on seventeen of nineteen
    // samples. Sampling the clip onto the model is the shortest path from a clip to a moving
    // skeleton, and it is also the test: if the leg still does not move, the clip has no
    // curves and the fault is in the asset rather than in the playback.
    float locoPhase;
    float boneLog = 0.2f;
    float runPhase;
    // The lens reads this to take its frames at known points in the stride rather
    // than wherever a fixed timer happens to land.
    public float Phase { get { return runPhase; } }
    public bool IsRunning { get { return running; } }
    float runAmp;
    // The arms carry their own amplitude. Tying them to the thigh swing put five degrees
    // on them, which moved the hand four centimetres through a whole stride.
    float armAmp;
    bool running;
    // What the swing actually applied this frame, and where his toes ended up. Read by the
    // CI lens so the picture and the number beside it are the same frame.
    float runThighR, runThighL, runKneeR, runKneeL;
    Transform toeR, toeL;
    // Head and hips, so the lean is a number and not an impression. A man running
    // straight who has his head out past his hips is falling over, and at match distance
    // that is indistinguishable from a wide stride.
    Transform headBone, hipsBone;

    // Read by the CI portrait lens: a man's height on the screen is measured from his head
    // bone to his toe, not estimated from a picture.
    public Transform HeadBone { get { return headBone; } }
    public Transform ToeBone { get { return toeR != null ? toeR : toeL; } }
    Transform handR, lowerArmR;
    // The shoulders. Turning them against the legs is the loudest cue a run has at match
    // distance: without it the torso stays square to the camera however hard the legs work.
    Transform spineBone;
    // The arc the thigh actually travels in a second, measured, not the amplitude that was
    // asked for. The clip contributes some of it and the swing the rest.
    float legXmin = 999f, legXmax = -999f;
    float postureLog;
    bool swingWasOn;
    Transform[] swingBones;
    Quaternion[] swingRest;
    Transform[] armBones;
    Quaternion[] armRest;
    // One bone, watched directly. A playable time that advances while the pose does
    // not is a clip with no motion; a bone that moves is a body that moves, whatever
    // the numbers say. This is the fact the player actually reported.
    Transform probeBone;
    GameObject modelRoot;
    Vector3 lastProbePos;
    Renderer[] renderers;
    Transform kitRoot;
    float groundY;
    float buildWidth = 1f;
    float manHeight = 1.8f;
    // The shootout dive. The graph writes every bone before LateUpdate, so a pose set there
    // is the last word on the frame; set in Update it would be overwritten before the
    // picture is drawn. Nothing here touches the body or the collider: the save is still
    // the collider, and this is only how the man looks getting there.
    [System.NonSerialized] public float diveAmount;
    [System.NonSerialized] public float diveSide;
    Vector3 modelRestLocalPos;
    Quaternion restWorldRot;
    bool diveWasOn;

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
        modelRoot = model;
        model.transform.localRotation = Quaternion.Euler(0f, faceRight ? 90f : -90f, 0f);
        // Scale varies a little per man so two bodies do not read as one clone army,
        // and every one of them is exactly HumanHeight tall so the collider matches.
        // How tall and how broad this man is comes from the roster, not from a hash of his
        // index: the six are meant to be six different men, and a big centre half and a
        // small winger have to read as that at ten metres.
        float shapeH, shapeB;
        Roster.Shape(rosterIndex, out shapeH, out shapeB);
        float vary = shapeH;
        buildWidth = shapeB;
        renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Debug.Log("MIXAMO_NO_RENDERER"); return; }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        float height = Mathf.Max(0.1f, b.size.y);
        float scale = GameBootstrap.HumanHeight / height * vary;
        // Width and depth take the build multiplier, height takes the height one.
        model.transform.localScale = new Vector3(scale * buildWidth, scale, scale * buildWidth);
        float feetWorldY = transform.position.y + (b.min.y - transform.position.y) * scale;
        model.transform.localPosition = new Vector3(0f, -feetWorldY, 0f);
        modelRestLocalPos = model.transform.localPosition;
        // The collider on the root is what the physics sees, so the line prints that and
        // not the base height it was derived from: a man's size has to be true to the
        // physics as well as to the eye, and this is the number that says whether it is.
        Collider col = GetComponent<Collider>();
        float colH = col != null ? col.bounds.size.y : 0f;
        float colR = 0f;
        CapsuleCollider cap = col as CapsuleCollider;
        if (cap != null) colR = cap.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        Debug.Log("BODY_SHAPE idx=" + rosterIndex + " h=" + shapeH.ToString("F2") +
                  " build=" + shapeB.ToString("F2") +
                  " scale=" + model.transform.lossyScale.x.ToString("F3") +
                  " collider=" + colH.ToString("F2") + " radius=" + colR.ToString("F3"));
        // Where the imported man's own feet are, so the kit stands on the same grass he
        // does, and how tall he is, so the kit is not a smaller man inside his collider.
        float gmin = float.MaxValue, gmax = float.MinValue;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            gmin = Mathf.Min(gmin, renderers[i].bounds.min.y);
            gmax = Mathf.Max(gmax, renderers[i].bounds.max.y);
        }
        if (gmin < float.MaxValue && gmax > float.MinValue) { groundY = gmin; manHeight = Mathf.Max(0.5f, gmax - gmin); }
        Debug.Log("MODEL_FIT height=" + height.ToString("F2") + " scale=" + scale.ToString("F2") +
                  " feet=" + feetWorldY.ToString("F2"));

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // Not receive: the man is two metres from the lens at his closest and the blotchy
            // patches on his shorts and shirt are his own shadow landing on himself, which is
            // shadow acne, not fabric. A kit is one colour.
            renderers[i].receiveShadows = false;
        }

        // Remy is seven separate parts, not one skinned mesh: colouring only the first
        // one left the other six on the imported material, which is why the whole man
        // came out one colour.
        SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
        for (int i = 0; i < skins.Length; i++) BuildMaterials(skins[i]);
        MeshRenderer[] meshes = model.GetComponentsInChildren<MeshRenderer>();
        for (int i = 0; i < meshes.Length; i++) BuildMaterials(meshes[i]);
        BuildContactShadow();

        anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // Staggered, so fourteen men do not all write their line on the same frame. Set
        // before the human check below, so a rig that is not human still logs a posture
        // line once a second instead of one per frame.
        postureLog = 1.2f + (Mathf.Abs(rosterIndex) % 14) * 0.07f;
        BuildGraph();
        if (anim != null && anim.isHuman)
        {
            probeBone = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            // The lowest point on the body is the toe, and this editor's HumanBodyBones has
            // no toe member: it is taken off the foot, which does exist, so the check for a
            // foot under the turf has a bone to read either way.
            Transform footR = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            toeR = footR != null && footR.childCount > 0 ? footR.GetChild(0) : footR;
            toeL = footL != null && footL.childCount > 0 ? footL.GetChild(0) : footL;
            headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            hipsBone = anim.GetBoneTransform(HumanBodyBones.Hips);
            handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
            lowerArmR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            spineBone = anim.GetBoneTransform(HumanBodyBones.Spine);
            // The clips carry about nineteen degrees of thigh swing, which is a shuffle. A
            // jog swings thirty-five to forty. The rest pose of each limb is recorded here
            // so the swing can be widened by scaling the deviation from it, rather than by
            // authoring anything: legs double, arms by 1.6, which keeps the arms opposite
            // the legs and roughly half their amplitude.
            swingBones = new Transform[]
            {
                anim.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                anim.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg)
            };
            swingRest = new Quaternion[swingBones.Length];
            for (int i = 0; i < swingBones.Length; i++)
                swingRest[i] = swingBones[i] != null ? swingBones[i].localRotation : Quaternion.identity;
            armBones = new Transform[]
            {
                anim.GetBoneTransform(HumanBodyBones.RightUpperArm),
                anim.GetBoneTransform(HumanBodyBones.LeftUpperArm)
            };
            armRest = new Quaternion[armBones.Length];
            for (int i = 0; i < armBones.Length; i++)
                armRest[i] = armBones[i] != null ? armBones[i].localRotation : Quaternion.identity;
            BuildBody();
        }
    }

    // A stride, put on top of the clip's pose rather than instead of it.
    //
    // Two things were wrong in turn. The graph played the clip with its time advancing but
    // the pose never changed - the right thigh read one value on seventeen of nineteen
    // samples - so the men slid. Sampling the clip straight onto the model did move the
    // bones, but it applies the clip in the clip's own space, and the men came out lying
    // down: a moving skeleton in a broken pose is worse than a still one in a good pose.
    // So the graph keeps the pose and this swings the limbs on top of it, which is the crude
    // two-frame run the owner asked for - legs alternating, arms opposite - rather than a
    // locomotion blend tree.
    void Swing()
    {
        if (swingBones == null || armBones == null) return;
        if (!running) return;
        float s = Mathf.Sin(runPhase);
        float a = runAmp;
        // The knee is what separates a run from a walk, and it was folding twenty-four
        // degrees where a running knee folds seventy. The thigh arc was already at the
        // number the owner asked for and the lens frames still read as a walk, because a
        // walk's knee barely bends and its foot never leaves the ground.
        float kAmp = a * 4f;
        float flexR = kAmp * (0.5f + 0.5f * Mathf.Cos(runPhase - 0.3f));
        float flexL = kAmp * (0.5f + 0.5f * Mathf.Cos(runPhase + Mathf.PI - 0.3f));
        runThighR = a * s;
        runThighL = -a * s;
        runKneeR = -flexR;
        runKneeL = -flexL;
        // On top of the pose the clip wrote THIS frame. It used to go on top of a rest pose
        // captured once in Load, before the graph had ever written a clip onto the
        // skeleton, and that rest pose is the bind pose: a T-pose. So the arms were pinned
        // straight out sideways at shoulder height with locked elbows, which is the
        // scarecrow the owner saw, and the legs were pinned straight down with no hip
        // flexion at all. Reading the bone here cannot go stale.
        Bend(swingBones[0], runThighR);
        Bend(swingBones[1], runThighL);
        Bend(swingBones[2], runKneeR);
        Bend(swingBones[3], runKneeL);
        // The arms turn about the man's own lateral axis, not the bone's local X. Local X
        // on a Mixamo upper arm is not the sagittal axis, so a swing about it goes up and
        // down at his side instead of fore and aft. This axis is horizontal and square to
        // his facing, so the arm swings the way an arm swings whatever the bone's frame is.
        Vector3 lateral = modelRoot != null ? modelRoot.transform.right : Vector3.right;
        BendWorld(armBones[0], -armAmp * s, lateral);
        BendWorld(armBones[1], armAmp * s, lateral);
        // Two more cues, both of them things the eye reads at forty pixels and neither of
        // them a wider stride:
        //  - the shoulders turn against the legs. Right leg forward puts the right shoulder
        //    back, about twelve degrees at pace.
        //  - the body rises and falls twice per stride, highest with the legs at their
        //    widest and lowest at mid-stance. Five and a half centimetres at pace.
        // Without these the cycle is metronomic however wide the arc is.
        float scale = Mathf.Clamp01(a / 18f);
        BendWorld(spineBone, -12f * scale * s, Vector3.up);
        // The drop is the body giving at the planted foot, not a bounce on top of him: he
        // is lowest at mid-stance and highest with the legs at their widest, twice per
        // stride, and the curve is a cosine rather than |sin| so there is no cusp at the
        // bottom. Two and three quarter centimetres either side of his rest height.
        if (modelRoot != null)
            modelRoot.transform.localPosition = modelRestLocalPos +
                new Vector3(0f, -0.0275f * scale * Mathf.Cos(2f * runPhase), 0f);
    }

    static void Bend(Transform b, float deg)
    {
        if (b == null) return;
        b.localRotation = b.localRotation * Quaternion.AngleAxis(deg, Vector3.right);
    }

    static void BendWorld(Transform b, float deg, Vector3 axis)
    {
        if (b == null) return;
        b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation;
    }

    // One frame of the swing, as the numbers the swing used plus where the toes are. A
    // still cannot say what the amplitude is; this can, and the two together are the
    // claim.
    public string RunSample()
    {
        string fr = toeR != null ? toeR.position.y.ToString("F2") : "na";
        string fl = toeL != null ? toeL.position.y.ToString("F2") : "na";
        return "running=" + (running ? 1 : 0) + " phase=" + runPhase.ToString("F2") +
               " amp=" + runAmp.ToString("F1") +
               " thighR=" + runThighR.ToString("F0") + " thighL=" + runThighL.ToString("F0") +
               " kneeR=" + runKneeR.ToString("F0") + " kneeL=" + runKneeL.ToString("F0") +
               " toeR_y=" + fr + " toeL_y=" + fl + LeanSample() + ArmSample();
    }

    // How far off vertical the line from his hips to his head is, split into the way he is
    // travelling and across it. Five to ten degrees forward is a runner; forty is a man
    // falling over, and a still frame cannot tell them apart at forty pixels.
    // What the arms are doing, as numbers. handFwd is how far the right hand is ahead of his
    // hips along the way he is going, handSide across it, and elbow is the angle at the
    // elbow: 180 is a straight arm, 90 a right angle. A runner's arms swing in handFwd and
    // his elbow is bent; a scarecrow has a large handSide and an elbow near 180.
    string ArmSample()
    {
        if (handR == null || hipsBone == null) return " hand=na";
        Vector3 dir = pc != null ? pc.VelocityDir() : Vector3.zero;
        if (dir.sqrMagnitude < 0.01f)
            dir = modelRoot != null ? modelRoot.transform.forward : Vector3.forward;
        Vector3 d = handR.position - hipsBone.position;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        float fwd = Vector3.Dot(flat, dir);
        float side = Vector3.Dot(flat, new Vector3(-dir.z, 0f, dir.x));
        string elbow = " elbow=na";
        if (lowerArmR != null)
        {
            Vector3 toShoulder = lowerArmR.position - (armBones != null && armBones[0] != null ? armBones[0].position : lowerArmR.position);
            Vector3 toHand = handR.position - lowerArmR.position;
            elbow = " elbow=" + Vector3.Angle(-toShoulder, toHand).ToString("F0");
        }
        return " handFwd=" + fwd.ToString("F2") + " handSide=" + side.ToString("F2") +
               " handY=" + (handR.position.y - hipsBone.position.y).ToString("F2") + elbow;
    }

    string LeanSample()
    {
        if (headBone == null || hipsBone == null) return " lean=na";
        Vector3 up = headBone.position - hipsBone.position;
        string head = " head_y=" + headBone.position.y.ToString("F2") +
                      " hips_y=" + hipsBone.position.y.ToString("F2");
        Vector3 dir = pc != null ? pc.VelocityDir() : Vector3.zero;
        if (dir.sqrMagnitude < 0.01f) return " lean=standing" + head;
        Vector3 flat = new Vector3(up.x, 0f, up.z);
        float fwd = Vector3.Dot(flat, dir);
        float side = Vector3.Dot(flat, new Vector3(-dir.z, 0f, dir.x));
        return " leanFwd=" + (Mathf.Atan2(fwd, up.y) * Mathf.Rad2Deg).ToString("F0") +
               " leanSide=" + (Mathf.Atan2(side, up.y) * Mathf.Rad2Deg).ToString("F0") + head;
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

    // The body is the imported man again.
    //
    // It was a code-built body for a day: sixteen pieces of geometry assembled in code and
    // driven from the rig, because the owner's verdict on the mannequin was that it is not
    // a footballer. That body rendered, and then it rendered at a third of its size with
    // its legs missing, and a night went on trying to find out why. The mannequin renders,
    // it has a man's proportions, and its skeleton and clips were never the complaint. So
    // the body is imported again and the kit is what gets built: sleeves, shorts, socks,
    // boots and a number, as pieces on this rig, with the man himself underneath them.
    //
    // The imported mesh keeps its renderers on. A piece that lands in the wrong place now
    // lands in the wrong place against a body that is known good, which is the only way to
    // see it.
    void BuildBody()
    {
        Footballer.Look look = new Footballer.Look();
        look.shirt = Roster.Shirt(rosterIndex, isAway);
        look.shorts = Roster.Shorts(rosterIndex, isAway);
        look.socks = look.shirt;
        look.skin = SkinTone();
        look.hair = HairTone();
        look.boots = Hex("#14100e");
        look.trim = Hex("#f2ebdd");
        // The number has to read on the shirt it sits on, so it is chosen from the shirt's
        // own brightness rather than fixed.
        float lum = look.shirt.r * 0.30f + look.shirt.g * 0.59f + look.shirt.b * 0.11f;
        look.number = lum > 0.55f ? Hex("#1a1a20") : Hex("#f7f3ea");
        bool keeper = rosterIndex < 0;
        look.numberValue = keeper ? 1 : Mathf.Abs(rosterIndex) + 1;
        look.keeper = keeper;

        // The bare body is the first checkpoint, so the kit can be switched off from the
        // intent: a portrait of the man as the importer made him, and a portrait of him
        // dressed, out of one installed build.
        if (GameBootstrap.IntentFlag("bare"))
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = true;
            kitRoot = null;
            Debug.Log("BODY bare idx=" + rosterIndex + " renderers=" + renderers.Length +
                      " modelScale=" + modelRoot.transform.lossyScale.x.ToString("F3"));
            return;
        }

        // No kit geometry. The imported man already wears a shirt and shorts and they are
        // already the team's colours - that is what BuildMaterials did before any of this -
        // so the only things missing from a footballer are the two the body does not have:
        // socks, and a number on the back. Both are added here and nothing else is built.
        Socks(look.socks);
        NumberDecal(look.numberValue, look.number);
        kitRoot = null;
        Debug.Log("FOOTBALLER built idx=" + rosterIndex + " keeper=" + keeper +
                  " shirt=#" + ColorUtility.ToHtmlStringRGB(look.shirt) +
                  " number=" + look.numberValue);
    }

    Material FlatMat(Color c)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.SetFloat("_Glossiness", 0.12f);
        m.SetFloat("_Smoothness", 0.12f);
        return m;
    }

    void BuildMaterials(SkinnedMeshRenderer skin)
    {
        if (skin == null) return;
        BuildMaterials(skin.sharedMesh, skin);
    }

    void BuildMaterials(MeshRenderer mr)
    {
        if (mr == null) return;
        MeshFilter mf = mr.GetComponent<MeshFilter>();
        BuildMaterials(mf != null ? mf.sharedMesh : null, mr);
    }

    // ---------- socks ----------
    // The one piece the imported body does not have. Sized from the man's own height, not
    // from the knee-to-ankle distance: that distance measured 11 cm on a 1.8 m player in an
    // earlier pass, which put a 9 cm sock at his ankle and made the whole thing invisible.
    // A sock is a fifth of a man and a little wider than his calf.
    void Socks(Color sockColour)
    {
        if (anim == null) return;
        Transform kneeL = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform kneeR = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform footR = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        float height = manHeight > 0.5f ? manHeight : 1.75f;
        Material sock = SockMat(sockColour, 0.10f);
        Material band = SockMat(Hex("#f2ebdd"), 0.10f);
        int made = 0;
        if (SockLeg(kneeL, footL, sock, band, height)) made++;
        if (SockLeg(kneeR, footR, sock, band, height)) made++;
        Debug.Log("SOCKS built=" + made + " h=" + height.ToString("F2") +
                  " colour=#" + ColorUtility.ToHtmlStringRGB(sockColour));
    }

    bool SockLeg(Transform knee, Transform foot, Material sock, Material band, float height)
    {
        if (knee == null || foot == null) return false;
        float sockLen = height * 0.24f;
        float radius = height * 0.034f;
        Vector3 up = knee.position - foot.position;
        if (up.sqrMagnitude < 0.0001f) up = Vector3.up;
        up.Normalize();
        // Anchored at the ankle and rising up the leg, so it starts inside the boot and
        // stops below the knee where the joint bends.
        Vector3 bottom = foot.position + up * (height * 0.035f);
        Vector3 top = bottom + up * sockLen;
        Vector3 mid = (bottom + top) * 0.5f;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, up);
        Vector3 ps = knee.lossyScale;

        GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tube.name = "Sock";
        Collider c = tube.GetComponent<Collider>();
        if (c != null) Destroy(c);
        tube.transform.SetParent(knee, true);
        tube.transform.position = mid;
        tube.transform.rotation = rot;
        tube.transform.localScale = new Vector3(radius * 2f / Mathf.Max(0.0001f, ps.x),
                                               sockLen * 0.5f / Mathf.Max(0.0001f, ps.y),
                                               radius * 2f / Mathf.Max(0.0001f, ps.z));
        Renderer tr = tube.GetComponent<Renderer>();
        if (tr != null) { tr.sharedMaterial = sock; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        float bandLen = sockLen * 0.20f;
        GameObject turn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        turn.name = "SockBand";
        Collider bc = turn.GetComponent<Collider>();
        if (bc != null) Destroy(bc);
        turn.transform.SetParent(knee, true);
        turn.transform.position = top - up * (bandLen * 0.5f);
        turn.transform.rotation = rot;
        turn.transform.localScale = new Vector3(radius * 2.10f / Mathf.Max(0.0001f, ps.x),
                                                bandLen * 0.5f / Mathf.Max(0.0001f, ps.y),
                                                radius * 2.10f / Mathf.Max(0.0001f, ps.z));
        Renderer br = turn.GetComponent<Renderer>();
        if (br != null) { br.sharedMaterial = band; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        return true;
    }

    Material SockMat(Color c, float gloss)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    // ---------- the number ----------
    // A digit drawn into a texture and laid on the back of the shirt, a centimetre off it,
    // so it is a print on the shirt rather than a piece of geometry floating behind him.
    void NumberDecal(int value, Color ink)
    {
        if (spineBone == null || modelRoot == null) { Debug.Log("NUMBER no_spine"); return; }
        string digits = Mathf.Clamp(value, 0, 99).ToString();
        int cellW = 5, cellH = 7;
        int totalW = digits.Length * cellW + (digits.Length - 1);
        float cell = 0.030f;
        float totalH = cellH * cell;

        Transform spine = spineBone;
        Vector3 back = -modelRoot.transform.forward;
        back.y = 0f;
        if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
        back.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, back).normalized;
        Vector3 centre = spine.position + back * 0.175f + Vector3.up * 0.10f;

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        for (int d = 0; d < digits.Length; d++)
        {
            int g = digits[d] - '0';
            if (g < 0 || g > 9) continue;
            string[] rows = Glyphs[g].Split(' ');
            for (int y = 0; y < cellH; y++)
            {
                string row = rows[y];
                for (int x = 0; x < cellW; x++)
                {
                    if (row[x] != '1') continue;
                    float cx = (d * (cellW + 1) + x + 0.5f) * cell - totalW * cell * 0.5f;
                    float cy = totalH * 0.5f - (y + 0.5f) * cell;
                    Vector3 c = centre + right * cx + Vector3.up * cy;
                    float h = cell * 0.46f;
                    int b = verts.Count;
                    verts.Add(c - right * h - Vector3.up * h);
                    verts.Add(c + right * h - Vector3.up * h);
                    verts.Add(c + right * h + Vector3.up * h);
                    verts.Add(c - right * h + Vector3.up * h);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
        }
        if (verts.Count == 0) { Debug.Log("NUMBER empty value=" + value); return; }

        GameObject go = new GameObject("Number");
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Mesh m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        mf.sharedMesh = m;
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material mat = new Material(sh);
        mat.color = ink;
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.05f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // The cells are authored in world space around the spine, so they are rotated into
        // the bone's frame and the bone's own scale is cancelled, the same way the socks are.
        go.transform.SetParent(spine, true);
        go.transform.position = spine.position;
        go.transform.rotation = spine.rotation;
        Vector3 ps = spine.lossyScale;
        Vector3[] shifted = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++)
            shifted[i] = Quaternion.Inverse(spine.rotation) * (verts[i] - spine.position);
        m.SetVertices(new List<Vector3>(shifted));
        m.RecalculateBounds();
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, ps.x),
                                              1f / Mathf.Max(0.0001f, ps.y),
                                              1f / Mathf.Max(0.0001f, ps.z));
        Debug.Log("NUMBER value=" + value + " cells=" + (tris.Count / 6) + " at=" + centre +
                  " back=" + back);
    }

    // A digit drawn into a texture: five by seven cells per digit, ten patterns, no font and
    // nothing to license. Transparent everywhere except the ink.
    static readonly string[] Glyphs =
    {
        "01110 10001 10011 10101 11001 10001 01110", // 0
        "00100 01100 00100 00100 00100 00100 01110", // 1
        "01110 10001 00001 00110 01000 10000 11111", // 2
        "11111 00010 00100 00110 00001 10001 01110", // 3
        "00010 00110 01010 10010 11111 00010 00010", // 4
        "11111 10000 11110 00001 00001 10001 01110", // 5
        "00110 01000 10000 11110 10001 10001 01110", // 6
        "11111 00001 00010 00100 01000 01000 01000", // 7
        "01110 10001 10001 01110 10001 10001 01110", // 8
        "01110 10001 10001 01111 00001 00010 01100"  // 9
    };

    static Texture2D DigitTex(int value, Color ink)
    {
        int size = 128;
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = clear;

        string digits = Mathf.Clamp(value, 0, 99).ToString();
        int cellW = 5, cellH = 7;
        int totalW = digits.Length * cellW + (digits.Length - 1);
        float scale = Mathf.Min(size * 0.68f / totalW, size * 0.68f / cellH);
        float originX = (size - totalW * scale) * 0.5f;
        float originY = (size - cellH * scale) * 0.5f;

        for (int d = 0; d < digits.Length; d++)
        {
            int g = digits[d] - '0';
            if (g < 0 || g > 9) continue;
            string[] rows = Glyphs[g].Split(' ');
            for (int y = 0; y < cellH; y++)
            {
                string row = rows[y];
                for (int x = 0; x < cellW; x++)
                {
                    if (row[x] != '1') continue;
                    int px0 = Mathf.RoundToInt(originX + (d * (cellW + 1) + x) * scale);
                    int py0 = Mathf.RoundToInt(originY + (cellH - 1 - y) * scale);
                    int pw = Mathf.CeilToInt(scale);
                    for (int yy = 0; yy < pw; yy++)
                        for (int xx = 0; xx < pw; xx++)
                        {
                            int fx = px0 + xx, fy = py0 + yy;
                            if (fx < 0 || fy < 0 || fx >= size || fy >= size) continue;
                            px[fy * size + fx] = ink;
                        }
                }
            }
        }
        t.SetPixels(px);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        return t;
    }

    void BuildMaterials(Mesh mesh, Renderer renderer)
    {
        if (mesh == null) { Debug.Log("MIXAMO_NO_MESH"); return; }
        int n = mesh.subMeshCount;
        Material[] mats = new Material[n];
        Material[] imported = renderer.sharedMaterials;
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
        renderer.sharedMaterials = mats;
        Debug.Log("MIXAMO_MATS part=" + renderer.gameObject.name + " submeshes=" + n + map);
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
        if (slot.Contains("body")) { role = "body"; return SkinTone(); }
        if (slot.Contains("shoe") || slot.Contains("boot")) { role = "boots"; return Hex("#14100e"); }
        if (slot.Contains("hair")) { role = "hair"; return HairTone(); }
        if (slot.Contains("lash") || slot.Contains("eye")) { role = "face"; return Hex("#120e0c"); }

        if (tris == TrisBody) { role = "body"; return SkinTone(); }
        if (tris == TrisShirt) { role = "shirt"; return Roster.Shirt(rosterIndex, isAway); }
        if (tris == TrisShorts) { role = "shorts"; return Roster.Shorts(rosterIndex, isAway); }
        if (tris == TrisBoots) { role = "boots"; return Hex("#14100e"); }
        if (tris == TrisHair) { role = "hair"; return HairTone(); }
        if (tris == TrisEyes || tris == TrisLashes) { role = "face"; return Hex("#120e0c"); }
        role = "other";
        return Color.Lerp(kit, Color.black, 0.15f);
    }

    // Six tones, one per roster slot, so a team reads as six people rather than six
    // copies of one man. It costs nothing - it is the colour already being written into
    // the material - and at forty pixels the difference is the thing that separates two
    // men standing next to each other in the same shirt.
    static readonly string[] SkinTones = { "#d9a882", "#c08a5e", "#8d5a3b", "#e8c3a0", "#6f4630", "#b97a52" };
    static readonly string[] HairTones = { "#1b1410", "#2a1a10", "#0f0b09", "#3a2417", "#120d0a", "#241610" };

    Color SkinTone()
    {
        int i = rosterIndex < 0 ? 3 : Mathf.Abs(rosterIndex) % SkinTones.Length;
        return Hex(SkinTones[i]);
    }

    Color HairTone()
    {
        int i = rosterIndex < 0 ? 2 : Mathf.Abs(rosterIndex * 5 + 1) % HairTones.Length;
        return Hex(HairTones[i]);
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

    // The dive, as a pose on the model root and the two upper arms. He leans over the side
    // he is going, drops off his feet and throws his arms out; the body still only slides,
    // so no shot can be saved or missed differently because of anything here.
    void LateUpdate()
    {
        if (modelRoot == null) return;
        // After the graph has written the pose for this frame, and before the dive pose,
        // which is a pose on the root rather than on the limbs.
        Swing();
        float a = Mathf.Clamp01(diveAmount);
        if (a <= 0.001f)
        {
            if (diveWasOn)
            {
                modelRoot.transform.localPosition = modelRestLocalPos;
                diveWasOn = false;
            }
            // Not diving: track the rest facing so a change of end between shots is not
            // baked into the next dive.
            restWorldRot = modelRoot.transform.rotation;
            return;
        }
        diveWasOn = true;
        // A roll about the world X axis tips the top of him toward +Z, which is the way he
        // is travelling, whatever end he is facing.
        // A dive is a lean plus a little drop, not a sink. The drop was 34 cm, which put his
        // feet under the turf the moment he went the right way - he was always diving at the
        // wrong place, so nobody had seen it. Ten centimetres keeps the lowest point above
        // the ground and the lean is what says "off his feet", so the lean carries more of
        // it now than the drop does.
        modelRoot.transform.rotation = Quaternion.AngleAxis(diveSide * 74f * a, Vector3.right) * restWorldRot;
        modelRoot.transform.localPosition = modelRestLocalPos + new Vector3(0f, -0.10f * a, 0f);
        if (anim != null && anim.isHuman)
        {
            Transform armR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform armL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            // Additive on top of the clip: the graph rewrites the bone every frame, so this
            // is a delta for this frame only and never compounds.
            if (armR != null) armR.rotation = Quaternion.AngleAxis(-diveSide * 70f * a, Vector3.right) * armR.rotation;
            if (armL != null) armL.rotation = Quaternion.AngleAxis(-diveSide * 70f * a, Vector3.right) * armL.rotation;
        }
    }

    void Update()
    {
        if (plays == null || !graph.IsValid()) return;
        float dt = Time.deltaTime;
        if (pc != null && pc.JustKicked && clips[3] != null && plays[3].IsValid())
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
        // The clip's own time, for the procedural swing below: the graph holds the pose and
        // this decides how far through a stride he is.
        if (pc != null)
        {
            float sp = pc.PlanarSpeed();
            if (sp > 0.7f) runPhase += dt * Mathf.Lerp(6.5f, 11f, Mathf.InverseLerp(0.7f, 7.5f, sp));
            else runPhase = 0f;
            // A small swing on top of the clip, not instead of it. Until this build the
            // swing was the only thing moving the legs, because the base pose was the bind
            // pose and the clip's own motion was being thrown away; now the clip carries
            // its own stride and this only widens it. legArc in the posture line is the
            // measured total, which is what decides whether it is wide enough.
            // Measured on the last build: the clip plus a five to nine degree swing gave a
            // thigh arc of twenty-six to thirty-one degrees, and the hand moved four
            // centimetres through a stride. The arc wants to be thirty-five to forty and an
            // arm wants to travel most of half a metre, so both go up and both are printed.
            float pace = Mathf.InverseLerp(0.7f, 7.5f, sp);
            runAmp = Mathf.Lerp(14f, 18f, pace);
            armAmp = Mathf.Lerp(32f, 40f, pace);
            running = sp > 0.7f;
        }
        boneLog -= dt;
        // Every man, once a second, staggered so fourteen of them do not land on the same
        // frame: where his head is against his hips. The wide frame is judged by eye for
        // whether anyone is on the ground; this is the same question as a number for all
        // of them, which is the only way a still cannot lie about it.
        if (probeBone != null)
        {
            float x = Mathf.DeltaAngle(0f, probeBone.localEulerAngles.x);
            if (x < legXmin) legXmin = x;
            if (x > legXmax) legXmax = x;
        }
        postureLog -= dt;
        if (postureLog <= 0f)
        {
            postureLog = 1.0f;
            float arc = legXmax > -900f ? legXmax - legXmin : 0f;
            legXmin = 999f;
            legXmax = -999f;
            Debug.Log("PLAYER_UPRIGHT who=" + gameObject.name +
                      " speed=" + (pc != null ? pc.PlanarSpeed().ToString("F2") : "na") +
                      " legArc=" + arc.ToString("F0") +
                      LeanSample() + ArmSample());
        }
        if (boneLog <= 0f && probeBone != null)
        {
            boneLog = 0.1f;
            Vector3 lb = probeBone.localEulerAngles;
            Debug.Log("MIXAMO_BONE want=" + want + " phase=" + locoPhase.ToString("F3") +
                      " legX=" + lb.x.ToString("F1") + " legY=" + lb.y.ToString("F1") +
                      " legZ=" + lb.z.ToString("F1"));
        }
        for (int i = 0; i < 6; i++)
        {
            if (!plays[i].IsValid()) continue;
            float target = i == want ? 1f : 0f;
            weight[i] = Mathf.MoveTowards(weight[i], target, dt * (action >= 0 ? 10f : 6f));
            mixer.SetInputWeight(i, weight[i]);
        }

        // The diagnostic. One man, once a second: what clip he is on, what time that
        // clip is at, how long it is, the three locomotion weights, whether the graph
        // is playing, whether the animator is enabled and has an avatar, and the speed
        // the graph is being fed. If t never moves the graph is not advancing; if t
        // moves and the pose does not, the clip is static; if spd is zero, nothing is
        // ever asking for a locomotion clip.
        // The body turns to face the way he is actually going. This yaw used to be set
        // once at spawn and never touched again, so every man on both sides faced the
        // same fixed way however he ran: the reported "all the players move in one
        // direction". A body that faces one way while its position goes another cannot
        // read as running, whatever the run cycle is doing.
        if (modelRoot != null && pc != null)
        {
            Vector3 face = pc.FacingDir();
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
                modelRoot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        animLog -= dt;
        // Both sides, one man each. Everything looked at so far was the controlled
        // player, and the CPU bodies looked just as frozen, but nobody had proved it:
        // if he animates and they do not, the fault is not in the graph at all.
        if (animLog <= 0f && rosterIndex == 0)
        {
            animLog = 1.0f;
            Vector3 b = probeBone != null ? probeBone.localEulerAngles : Vector3.zero;
            Debug.Log("MIXAMO_ANIM side=" + (isAway ? "away" : "home") +
                      " who=" + (pc != null ? pc.gameObject.name : "none") +
                      " bone=" + b.x.ToString("F0") + "," + b.y.ToString("F0") + "," + b.z.ToString("F0") +
                      " want=" + want +
                      " spd=" + (pc != null ? pc.PlanarSpeed().ToString("F2") : "norigidbody") +
                      " t=" + (plays[want].IsValid() ? plays[want].GetTime().ToString("F3") : "invalid") +
                      " len=" + (clips[want] != null ? clips[want].length.ToString("F3") : "noclip") +
                      " w0=" + weight[0].ToString("F2") + " w1=" + weight[1].ToString("F2") +
                      " w2=" + weight[2].ToString("F2") +
                      " playing=" + graph.IsPlaying() +
                      " animOn=" + (anim != null && anim.enabled) +
                      " avatar=" + (anim != null && anim.avatar != null) +
                      " pos=" + transform.position.x.ToString("F2") + "," + transform.position.z.ToString("F2") +
                      // The control question, on the same line: what the stick says, where
                      // the camera points, the world direction that becomes, where he
                      // actually went in the last second, and which way his body faces.
                      // If the stick and the delta disagree, or the body and the delta
                      // disagree, the animation is the symptom and this is the disease.
                      // Degrees, not vectors: a body running backwards is a 180 that
                      // is obvious in degrees and invisible in a sign you have to read
                      // twice. All three angles are measured at the same instant as the
                      // delta they are compared with.
                      " faceDeg=" + (modelRoot != null ? modelRoot.transform.eulerAngles.y.ToString("F0") : "-1") +
                      " velDeg=" + (pc != null && pc.VelocityDir().sqrMagnitude > 0.01f
                                    ? (Mathf.Atan2(pc.VelocityDir().x, pc.VelocityDir().z) * Mathf.Rad2Deg).ToString("F0") : "-999") +
                      " dltDeg=" + (new Vector3(transform.position.x - lastProbePos.x, 0f, transform.position.z - lastProbePos.z).sqrMagnitude > 0.01f
                                    ? (Mathf.Atan2(transform.position.x - lastProbePos.x, transform.position.z - lastProbePos.z) * Mathf.Rad2Deg).ToString("F0") : "-999") +
                      " stick=" + Controls.Joy.x.ToString("F2") + "," + Controls.Joy.y.ToString("F2") +
                      " camyaw=" + (GameBootstrap.I != null && GameBootstrap.I.cam != null
                                    ? GameBootstrap.I.cam.transform.eulerAngles.y.ToString("F0") : "0") +
                      " move=" + Controls.Joy.x.ToString("F2") + "," + Controls.Joy.y.ToString("F2") +
                      " delta=" + (transform.position.x - lastProbePos.x).ToString("F2") + "," +
                                  (transform.position.z - lastProbePos.z).ToString("F2") +
                      " face=" + (pc != null ? pc.FacingDir().x.ToString("F2") + "," + pc.FacingDir().z.ToString("F2") : "none"));
            lastProbePos = transform.position;
        }
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
