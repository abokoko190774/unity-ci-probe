using System.Collections.Generic;
using UnityEngine;

// A footballer, built here rather than imported.
//
// The man on the pitch used to be a Mixamo body with kit parts parented onto it: a shirt
// colour on the torso, two cylinders for socks, bare shoulders. The owner's verdict was
// exact - "neither a footballer's look, nor a footballer's kit, nor a footballer model" -
// and he was right: a mannequin with parts stuck on it reads as a mannequin with parts
// stuck on it.
//
// So this builds the body: a footballer's proportions (broad shoulders, narrow waist, long
// legs, a head the right size for the body) and a kit that is a kit - a shirt with sleeves
// and a collar, football shorts, socks that taper from the knee to the ankle with a
// turnover at the top, boots, and a number on the back.
//
// Every piece is rigid geometry parented to the bone that drives it. Two earlier versions
// were one skinned mesh bound to the rig, and both came out invisible on the device - the
// bind pose is a matrix that can be wrong in a way no frame can explain. A piece parented
// to a bone cannot be got wrong: it is authored in that bone's own space, so it sits where
// the bone is and goes where the bone goes, and the joints are covered by a ball at the
// pivot. The animation itself is untouched - the run, the knee fold and the arm swing are
// the imported clip driving the same bones.
public static class Footballer
{
    public struct Look
    {
        public Color shirt, shorts, socks, skin, hair, boots, trim, number;
        public int numberValue;
        public bool keeper;
    }

    // Submesh order. One material each, so a colour costs a draw call and nothing else.
    public const int Shirt = 0, Shorts = 1, Skin = 2, Socks = 3, Boots = 4, Hair = 5, Trim = 6, Number = 7;

    const int Seg = 12;          // radial segments round a limb
    const int HeadSeg = 16;

    // ---------- one bone's worth of geometry ----------
    class Part
    {
        public Transform bone;
        public List<Vector3> v = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int>[] tris = new List<int>[8];

        public Part(Transform b)
        {
            bone = b;
            for (int i = 0; i < 8; i++) tris[i] = new List<int>();
        }

        public bool Empty()
        {
            for (int i = 0; i < 8; i++) if (tris[i].Count > 0) return false;
            return true;
        }
    }

    class Rig
    {
        Dictionary<Transform, Part> map = new Dictionary<Transform, Part>();
        public List<Part> order = new List<Part>();

        public Part Get(Transform b)
        {
            Part p;
            if (map.TryGetValue(b, out p)) return p;
            p = new Part(b);
            map[b] = p;
            order.Add(p);
            return p;
        }

        // Authored in world space at build time - the bones are where the man is - and
        // stored in the bone's own frame, which is the frame the renderer will draw it in.
        //
        // Through the rotation and the position only, never through InverseTransformPoint.
        // That call carries the bone's scale with it, and a Mixamo rig does not have the
        // same scale on every bone: the sixteen pieces came out at sixteen different sizes,
        // a shirt of 0.43 m on a spine whose scale is one, a boot of 0.38 m on a foot whose
        // scale is not. The piece cancels the bone's scale on its own transform instead, so
        // a piece is the size it was authored at whatever the bone underneath it is doing.
        public int Vert(Transform b, Vector3 world, Vector2 uv0)
        {
            Part p = Get(b);
            p.v.Add(Quaternion.Inverse(b.rotation) * (world - b.position));
            p.uv.Add(uv0);
            return p.v.Count - 1;
        }

        public void Tri(Transform b, int sub, int a, int c, int d)
        {
            Part p = Get(b);
            p.tris[sub].Add(a);
            p.tris[sub].Add(c);
            p.tris[sub].Add(d);
        }
    }

    public static Transform Build(Transform modelRoot, Animator anim, Look look, float groundY, float manHeight)
    {
        if (modelRoot == null || anim == null || !anim.isHuman) return null;

        Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        Transform neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
        Transform shL = anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
        Transform shR = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
        Transform uaL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform uaR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform laL = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform laR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        Transform hdL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform hdR = anim.GetBoneTransform(HumanBodyBones.RightHand);
        Transform ulL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform ulR = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Transform llL = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform llR = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform ftL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform ftR = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        Transform toL = anim.GetBoneTransform(HumanBodyBones.LeftToes);
        Transform toR = anim.GetBoneTransform(HumanBodyBones.RightToes);

        if (hips == null || spine == null || chest == null || head == null ||
            uaL == null || uaR == null || ulL == null || ulR == null || llL == null || llR == null ||
            ftL == null || ftR == null)
        {
            Debug.Log("FOOTBALLER missing_bones");
            return null;
        }
        if (neck == null) neck = chest;

        Vector3 P(Transform t) { return t != null ? t.position : Vector3.zero; }

        Vector3 hipsP = P(hips), chestP = P(chest), neckP = P(neck), headP = P(head);
        Vector3 uaLp = P(uaL), uaRp = P(uaR), laLp = P(laL), laRp = P(laR);
        Vector3 hdLp = hdL != null ? P(hdL) : laLp, hdRp = hdR != null ? P(hdR) : laRp;
        Vector3 ulLp = P(ulL), ulRp = P(ulR), llLp = P(llL), llRp = P(llR);
        Vector3 ftLp = P(ftL), ftRp = P(ftR);
        Vector3 toLp = toL != null ? P(toL) : ftLp + (ftLp - llLp) * 0.6f;
        Vector3 toRp = toR != null ? P(toR) : ftRp + (ftRp - llRp) * 0.6f;

        // Across the two upper-arm heads, not the two clavicles: a Mixamo shoulder bone
        // starts near the spine, so the clavicle distance is a quarter of a metre and the
        // first torso came out narrower than the man's head.
        float shoulderWidth = Vector3.Distance(uaLp, uaRp);
        if (shoulderWidth < 1e-5f) shoulderWidth = Vector3.Distance(P(shL), P(shR));
        float legLen = Vector3.Distance(ulLp, ftLp);
        float armLen = Vector3.Distance(uaLp, hdLp);
        // The head bone sits at the top of the neck, so the skull is above it: a ball on the
        // bone with the head's radius is a chin, and the first one came out the size of a
        // fist. Sized from the shoulders and lifted onto the bone.
        float headR = Mathf.Max(shoulderWidth * 0.40f, Vector3.Distance(headP, neckP) * 1.15f);
        Vector3 headC = headP + (chestP - hipsP).normalized * (headR * 0.85f);

        // Which way the man faces, taken from his feet rather than assumed: the toes are
        // in front of the ankles. Every ring below is drawn in this frame, so a man facing
        // any way round gets a body that faces that way.
        Vector3 up = (chestP - hipsP);
        if (up.sqrMagnitude < 1e-8f) up = Vector3.up;
        up.Normalize();
        Vector3 forward = (toLp + toRp) * 0.5f - (ftLp + ftRp) * 0.5f;
        forward -= up * Vector3.Dot(forward, up);
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.Cross(up, Vector3.right);
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 side = Vector3.Cross(up, forward).normalized;   // the man's own left-right
        Vector3 back = -forward;

        // A footballer, not a mannequin: shoulders half again the width of the waist, and
        // the head small against the shoulders.
        //
        // Sized off the bones and then widened, because the body under the kit is the
        // imported man and he has flesh on him: pieces built to the bone distances sat
        // inside him and the first dressed portrait was an undressed man with a kit buried
        // in his chest. Measured off that frame at 3.2 m, his shoulders are 0.46 m across
        // and his thigh 0.14 m; these are the numbers that put the kit outside him.
        const float Girth = 1.78f;      // torso and hips
        const float Limb = 1.50f;       // thigh, shin, arm
        float chestX = shoulderWidth * 0.50f * Girth;
        float chestZ = chestX * 0.62f;
        float waistX = chestX * 0.74f;
        float waistZ = chestZ * 0.86f;
        float hipX = chestX * 0.80f;
        float hipZ = chestZ * 0.92f;
        float thighR = legLen * 0.088f * Limb;
        float kneeR = legLen * 0.062f * Limb;
        float ankleR = legLen * 0.042f * Limb;
        float armR = armLen * 0.075f * Limb;
        float elbowR = armLen * 0.062f * Limb;
        float wristR = armLen * 0.042f * Limb;

        Rig rig = new Rig();
        int totalVerts = 0;

        // ---------- shirt: one piece on the spine ----------
        // Four rings, hips to shoulders, so the shirt is a shirt and not a barrel: the
        // waist comes in, the chest goes out, and the top ring is the shoulder slope.
        // Five rings: hips, waist, chest, shoulder line, collar. The shoulder line stays as
        // wide as the chest, because that is where the arms leave the body - the first
        // shirt tapered straight from the chest to the neck and left a hole at each
        // shoulder that a red ball was doing all the work of covering.
        Vector3 shoulderP = Vector3.Lerp(chestP, neckP, 0.34f);
        Vector3 collarP = Vector3.Lerp(chestP, neckP, 0.92f);
        Vector3[] tAxis = { hipsP, Vector3.Lerp(hipsP, chestP, 0.50f), chestP, shoulderP, collarP };
        float[] tX = { hipX * 1.02f, waistX, chestX, chestX * 0.90f, chestX * 0.34f };
        float[] tZ = { hipZ * 1.02f, waistZ, chestZ, chestZ * 0.88f, chestZ * 0.40f };
        Rings(rig, spine, tAxis, tX, tZ, side, forward, Shirt, true, true);
        totalVerts += Seg * tAxis.Length;

        // Collar: a short band round the neck in the trim colour, so the shirt reads as a
        // shirt rather than as a painted chest.
        Tube(rig, neck, neckP - up * (headR * 0.22f), neckP + up * (headR * 0.10f),
             chestX * 0.34f, chestX * 0.30f, side, forward, Trim, 1f);
        totalVerts += Seg * 4;

        // ---------- shorts: one piece on the hips ----------
        Vector3 shortHem = Vector3.Lerp(ulLp, llLp, 0.40f);
        Vector3 shortHemR = Vector3.Lerp(ulRp, llRp, 0.40f);
        Vector3 hemMid = (shortHem + shortHemR) * 0.5f;
        Tube(rig, hips, hipsP + up * (legLen * 0.02f), hemMid, hipX * 1.10f, hipX * 0.98f,
             side, forward, Shorts, 1f, hipZ * 1.06f / (hipX * 1.10f), hipZ * 0.96f / (hipX * 0.98f));
        totalVerts += Seg * 4;

        // ---------- legs ----------
        Leg(rig, up, side, forward, ulLp, llLp, ftLp, thighR, kneeR, ankleR, ulL, llL, ftL, look);
        Leg(rig, up, side, forward, ulRp, llRp, ftRp, thighR, kneeR, ankleR, ulR, llR, ftR, look);

        // ---------- boots ----------
        Boot(rig, ftLp, toLp, ankleR, ftL, look.boots, groundY);
        Boot(rig, ftRp, toRp, ankleR, ftR, look.boots, groundY);

        // ---------- arms ----------
        Arm(rig, side, forward, uaLp, laLp, hdLp, armR, elbowR, wristR, uaL, laL != null ? laL : uaL,
            hdL != null ? hdL : laL, look);
        Arm(rig, side, forward, uaRp, laRp, hdRp, armR, elbowR, wristR, uaR, laR != null ? laR : uaR,
            hdR != null ? hdR : laR, look);

        // ---------- head ----------
        Ball(rig, head, headC, headR, Skin, Vector3.one);
        // A cap of hair, squashed and pushed up and back: a sphere the same size as the
        // head would be a helmet over the face.
        Ball(rig, head, headC + up * (headR * 0.26f) - forward * (headR * 0.06f), headR * 1.04f, Hair,
             new Vector3(1f, 0.72f, 1f));
        Ball(rig, neck, neckP, headR * 0.42f, Skin, Vector3.one);

        // ---------- the number, on the back ----------
        Vector3 numCentre = Vector3.Lerp(hipsP, chestP, 0.70f) + back * (chestZ * 1.04f);
        BackNumber(rig, spine, numCentre, side, up, back, chestX * 0.60f, look);

        // ---------- assemble ----------
        Material[] mats = Materials(look);
        // Under the player, not under the model. The model is scaled to the man's height -
        // about two fifths - and everything under it inherits that: the pieces came out at
        // two fifths of their size, which is a torso with no legs under it and a man a
        // third as tall as the bones driving him. The player root is not scaled, so a piece
        // under it is the size it was drawn at, and the placement comes from the bones.
        Transform parent = modelRoot.parent != null ? modelRoot.parent : modelRoot;
        Transform root = new GameObject("Kit").transform;
        root.SetParent(parent, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        Bounds worldBounds = new Bounds(hipsP, Vector3.zero);
        bool first = true;
        int parts = 0, verts = 0;
        List<Transform> pieceList = new List<Transform>();
        List<Transform> boneList = new List<Transform>();

        for (int pi = 0; pi < rig.order.Count; pi++)
        {
            Part part = rig.order[pi];
            if (part.bone == null || part.Empty() || part.v.Count == 0) continue;

            UnityEngine.Mesh mesh = new UnityEngine.Mesh();
            mesh.name = "Footballer_" + part.bone.name;
            mesh.SetVertices(part.v);
            mesh.SetUVs(0, part.uv);
            for (int s = 0; s < 8; s++)
            {
                if (part.tris[s].Count == 0) continue;
                mesh.SetTriangles(part.tris[s], s);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject("P_" + part.bone.name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.transform.position = part.bone.position;
            go.transform.rotation = part.bone.rotation;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            mr.enabled = true;

            pieceList.Add(go.transform);
            boneList.Add(part.bone);

            if (first) { worldBounds = mr.bounds; first = false; }
            else worldBounds.Encapsulate(mr.bounds);
            parts++;
            verts += part.v.Count;
            Debug.Log("FOOTBALLER piece=" + part.bone.name + " c=" + mr.bounds.center +
                      " s=" + mr.bounds.size);
        }

        KitRig kit = root.gameObject.AddComponent<KitRig>();
        kit.Bind(pieceList.ToArray(), boneList.ToArray());
        Debug.Log("FOOTBALLER kitroot scale=" + root.lossyScale + " pieceScale=" +
                  (pieceList.Count > 0 ? pieceList[0].lossyScale.ToString() : "none") +
                  " under=" + parent.name + " modelScale=" + modelRoot.lossyScale.x.ToString("F3"));

        Debug.Log("FOOTBALLER bounds centre=" + worldBounds.center + " size=" + worldBounds.size +
                  " hips=" + hipsP + " head=" + headP + " facing=" + forward);
        Debug.Log("FOOTBALLER parts=" + parts + " verts=" + verts +
                  " shoulder=" + shoulderWidth.ToString("F3") + " leg=" + legLen.ToString("F3") +
                  " head=" + headR.ToString("F3") + " number=" + look.numberValue +
                  " ground=" + groundY.ToString("F2") + " manH=" + manHeight.ToString("F2"));
        return root;
    }

    // ---------- parts ----------

    // A stack of rings round one axis, capped at either end: the shirt, and anything else
    // that is a body rather than a limb.
    static void Rings(Rig rig, Transform bone, Vector3[] axis, float[] rx, float[] rz,
                      Vector3 side, Vector3 forward, int sub, bool capTop, bool capBottom)
    {
        int rings = axis.Length;
        int start = rig.Get(bone).v.Count;
        for (int r = 0; r < rings; r++)
            for (int i = 0; i < Seg; i++)
            {
                float a = Mathf.PI * 2f * i / Seg;
                Vector3 p = axis[r] + side * (Mathf.Cos(a) * rx[r]) + forward * (Mathf.Sin(a) * rz[r]);
                rig.Vert(bone, p, Vector2.zero);
            }
        for (int r = 0; r < rings - 1; r++)
            for (int i = 0; i < Seg; i++)
            {
                int a0 = start + r * Seg + i, a1 = start + r * Seg + (i + 1) % Seg;
                int b0 = start + (r + 1) * Seg + i, b1 = start + (r + 1) * Seg + (i + 1) % Seg;
                rig.Tri(bone, sub, a0, b0, a1);
                rig.Tri(bone, sub, a1, b0, b1);
            }
        if (capTop) Cap(rig, bone, axis[rings - 1], side, forward, rx[rings - 1], rz[rings - 1],
                        start + (rings - 1) * Seg, true, sub);
        if (capBottom) Cap(rig, bone, axis[0], side, forward, rx[0], rz[0], start, false, sub);
    }

    static void Cap(Rig rig, Transform bone, Vector3 centre, Vector3 side, Vector3 forward,
                    float rx, float rz, int ringStart, bool upCap, int sub)
    {
        int c = rig.Vert(bone, centre, Vector2.zero);
        for (int i = 0; i < Seg; i++)
        {
            int a = ringStart + i, b = ringStart + (i + 1) % Seg;
            if (upCap) rig.Tri(bone, sub, c, a, b);
            else rig.Tri(bone, sub, c, b, a);
        }
    }

    // A tapered tube between two points, elliptical in the man's own frame. Four rings is
    // enough to hold a taper; the joint it swings on is a ball of its own.
    static void Tube(Rig rig, Transform bone, Vector3 a, Vector3 b, float ra, float rb,
                     Vector3 side, Vector3 forward, int sub, float blend,
                     float za = 1f, float zb = 1f)
    {
        Vector3 dir = b - a;
        if (dir.sqrMagnitude < 1e-9f) return;
        int rings = 4;
        int start = rig.Get(bone).v.Count;
        for (int r = 0; r < rings; r++)
        {
            float u = (float)r / (rings - 1);
            Vector3 centre = Vector3.Lerp(a, b, u);
            float rad = Mathf.Lerp(ra, rb, u);
            float z = Mathf.Lerp(za, zb, u);
            for (int i = 0; i < Seg; i++)
            {
                float ang = Mathf.PI * 2f * i / Seg;
                Vector3 p = centre + side * (Mathf.Cos(ang) * rad) + forward * (Mathf.Sin(ang) * rad * z);
                rig.Vert(bone, p, Vector2.zero);
            }
        }
        for (int r = 0; r < rings - 1; r++)
            for (int i = 0; i < Seg; i++)
            {
                int a0 = start + r * Seg + i, a1 = start + r * Seg + (i + 1) % Seg;
                int b0 = start + (r + 1) * Seg + i, b1 = start + (r + 1) * Seg + (i + 1) % Seg;
                rig.Tri(bone, sub, a0, b0, a1);
                rig.Tri(bone, sub, a1, b0, b1);
            }
    }

    static void Ball(Rig rig, Transform bone, Vector3 centre, float r, int sub, Vector3 squash)
    {
        int rings = 7;
        int start = rig.Get(bone).v.Count;
        for (int j = 0; j <= rings; j++)
        {
            float phi = Mathf.PI * j / rings;
            for (int i = 0; i < HeadSeg; i++)
            {
                float th = Mathf.PI * 2f * i / HeadSeg;
                Vector3 p = centre + new Vector3(
                    Mathf.Sin(phi) * Mathf.Cos(th) * r * squash.x,
                    Mathf.Cos(phi) * r * squash.y,
                    Mathf.Sin(phi) * Mathf.Sin(th) * r * squash.z);
                rig.Vert(bone, p, Vector2.zero);
            }
        }
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < HeadSeg; i++)
            {
                int a0 = start + j * HeadSeg + i, a1 = start + j * HeadSeg + (i + 1) % HeadSeg;
                int b0 = start + (j + 1) * HeadSeg + i, b1 = start + (j + 1) * HeadSeg + (i + 1) % HeadSeg;
                rig.Tri(bone, sub, a0, b0, a1);
                rig.Tri(bone, sub, a1, b0, b1);
            }
    }

    static void Leg(Rig rig, Vector3 up, Vector3 side, Vector3 forward,
                    Vector3 hip, Vector3 knee, Vector3 ankle,
                    float thighR, float kneeR, float ankleR,
                    Transform bUpper, Transform bLower, Transform bFoot, Look look)
    {
        // The thigh swings on the hip, so the hip ball is on the same bone and covers the
        // gap the swing opens under the shorts.
        Ball(rig, bUpper, Vector3.Lerp(hip, knee, 0.06f), thighR * 1.10f, Shorts, Vector3.one);
        // Skin from under the shorts hem down to the knee.
        Tube(rig, bUpper, Vector3.Lerp(hip, knee, 0.30f), knee, thighR * 0.96f, kneeR * 0.98f,
             side, forward, Skin, 1f);
        // The knee bends on the shin, so the knee ball rides the shin.
        Ball(rig, bLower, knee, kneeR * 1.06f, Skin, Vector3.one);
        // Sock: knee to ankle, tapering, with a turnover band at the top in the trim colour.
        Tube(rig, bLower, knee, Vector3.Lerp(knee, ankle, 0.90f), kneeR * 1.08f, ankleR * 1.12f,
             side, forward, Socks, 1f);
        Tube(rig, bLower, knee, Vector3.Lerp(knee, ankle, 0.15f), kneeR * 1.16f, kneeR * 1.14f,
             side, forward, Trim, 1f);
        // Ankle ball on the foot, so the boot never shows a gap at the sock.
        Ball(rig, bFoot, ankle, ankleR * 1.10f, Socks, Vector3.one);
    }

    static void Boot(Rig rig, Vector3 ankle, Vector3 toe, float ankleR, Transform bone, Color c, float groundY)
    {
        // A boot is a shoe: it stands on the grass, whatever height the ankle bone is at.
        // Built from the ground up rather than from the ankle down, so no man floats.
        Vector3 dir = toe - ankle;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-8f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 sid = Vector3.Cross(Vector3.up, dir).normalized;
        float sole = groundY + 0.004f;
        float top = Mathf.Max(sole + ankleR * 1.2f, ankle.y + ankleR * 0.55f);
        float heel = ankleR * 0.95f;
        float halfLen = ankleR * 2.3f;
        float halfW = ankleR * 1.10f;
        Vector3 mid = ankle + dir * (ankleR * 1.75f);
        int start = rig.Get(bone).v.Count;
        Vector3[] c4 =
        {
            mid - dir * halfLen - sid * halfW,
            mid - dir * halfLen + sid * halfW,
            mid + dir * halfLen + sid * halfW,
            mid + dir * halfLen - sid * halfW
        };
        for (int i = 0; i < 4; i++)
        {
            rig.Vert(bone, new Vector3(c4[i].x, sole, c4[i].z), Vector2.zero);
            rig.Vert(bone, new Vector3(c4[i].x, top, c4[i].z), Vector2.zero);
        }
        rig.Tri(bone, Boots, start + 0, start + 4, start + 2);
        rig.Tri(bone, Boots, start + 0, start + 6, start + 4);
        for (int i = 0; i < 4; i++)
        {
            int a = start + i * 2, b = start + ((i + 1) % 4) * 2;
            rig.Tri(bone, Boots, a, b, a + 1);
            rig.Tri(bone, Boots, a + 1, b, b + 1);
        }
        rig.Tri(bone, Boots, start + 1, start + 3, start + 5);
        rig.Tri(bone, Boots, start + 5, start + 3, start + 7);
        // The heel, so the shoe has a back to it rather than being a box round the ankle.
        rig.Vert(bone, new Vector3(ankle.x, sole, ankle.z) - dir * heel, Vector2.zero);
        rig.Vert(bone, new Vector3(ankle.x, top, ankle.z) - dir * heel, Vector2.zero);
        int h0 = start + 8, h1 = start + 9;
        rig.Tri(bone, Boots, h0, h1, start + 0);
        rig.Tri(bone, Boots, h1, start + 4, start + 0);
        rig.Tri(bone, Boots, h0, start + 2, h1);
        rig.Tri(bone, Boots, h1, start + 2, start + 6);
    }

    static void Arm(Rig rig, Vector3 side, Vector3 forward,
                    Vector3 upperArm, Vector3 lowerArm, Vector3 hand,
                    float armR, float elbowR, float wristR,
                    Transform bUpper, Transform bLower, Transform bHand, Look look)
    {
        // The shoulder ball is the shirt's sleeve cap: it rides the upper arm, so the arm
        // can swing without opening a hole in the shirt.
        Ball(rig, bUpper, upperArm, armR * 1.12f, Shirt, Vector3.one);
        // Short sleeve, then bare arm to the elbow.
        Tube(rig, bUpper, upperArm, Vector3.Lerp(upperArm, lowerArm, 0.34f), armR * 1.20f, armR * 1.08f,
             side, forward, Shirt, 1f);
        Tube(rig, bUpper, Vector3.Lerp(upperArm, lowerArm, 0.30f), lowerArm, armR * 1.00f, elbowR * 0.98f,
             side, forward, Skin, 1f);
        Ball(rig, bLower, lowerArm, elbowR * 1.06f, Skin, Vector3.one);
        Tube(rig, bLower, lowerArm, hand, elbowR * 0.96f, wristR, side, forward, Skin, 1f);
        Ball(rig, bHand, hand, wristR * 1.45f, Skin, Vector3.one);
    }

    // ---------- the number ----------
    // Drawn as cells of a five by seven grid laid on the shirt's back, not as a texture:
    // a lit quad per cell, in the ink colour, on the same bone as the shirt so it never
    // floats off it.
    static void BackNumber(Rig rig, Transform bone, Vector3 centre, Vector3 across, Vector3 upv,
                       Vector3 back, float width, Look look)
    {
        string digits = Mathf.Clamp(look.numberValue, 0, 99).ToString();
        int cellW = 5, cellH = 7;
        float totalW = digits.Length * cellW + (digits.Length - 1);
        float cell = width / totalW;
        float totalH = cellH * cell;
        Vector3 right = Vector3.Cross(upv, back).normalized;   // so the quad faces back
        Vector3 top = upv.normalized;
        float lift = 0.006f;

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
                    Vector3 c = centre + right * cx + top * cy + back * lift;
                    Quad(rig, bone, c, right * (cell * 0.92f), top * (cell * 0.92f), Number);
                }
            }
        }
    }

    static void Quad(Rig rig, Transform bone, Vector3 centre, Vector3 across, Vector3 up, int sub)
    {
        Vector3 r = across * 0.5f;
        Vector3 t = up * 0.5f;
        int a = rig.Vert(bone, centre - r - t, new Vector2(0f, 0f));
        int b = rig.Vert(bone, centre + r - t, new Vector2(1f, 0f));
        int c = rig.Vert(bone, centre + r + t, new Vector2(1f, 1f));
        int d = rig.Vert(bone, centre - r + t, new Vector2(0f, 1f));
        rig.Tri(bone, sub, a, b, c);
        rig.Tri(bone, sub, a, c, d);
    }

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

    // ---------- materials ----------

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static Material[] Materials(Look look)
    {
        Material[] mats = new Material[8];
        mats[Shirt] = Mat(look.shirt, 0.10f);
        mats[Shorts] = Mat(look.shorts, 0.10f);
        mats[Skin] = Mat(look.skin, 0.22f);
        mats[Socks] = Mat(look.socks, 0.08f);
        mats[Boots] = Mat(look.boots, 0.55f);
        mats[Hair] = Mat(look.hair, 0.30f);
        mats[Trim] = Mat(look.trim, 0.10f);
        mats[Number] = Mat(look.number, 0.10f);
        return mats;
    }

    // The same two-step the rest of the game uses to make a flat colour: the pipeline's
    // lit shader if the project has one, the built-in one if not, and the colour set on
    // both properties so neither shader comes out white.
    static Material Mat(Color c, float gloss)
    {
        string key = ColorUtility.ToHtmlStringRGBA(c) + "/" + Mathf.RoundToInt(gloss * 100f);
        Material m;
        if (cache.TryGetValue(key, out m) && m != null) return m;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        cache[key] = m;
        return m;
    }
}
