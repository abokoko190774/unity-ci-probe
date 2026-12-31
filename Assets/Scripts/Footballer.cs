using System.Collections.Generic;
using UnityEngine;

// A footballer, built here rather than imported.
//
// The man on the pitch used to be a Mixamo body with kit parts parented onto it: a
// shirt colour on the torso, two cylinders for socks, bare shoulders. The owner's
// verdict was exact - "neither a footballer's look, nor a footballer's kit, nor a
// footballer model" - and he was right: a mannequin with parts stuck on it reads as a
// mannequin with parts stuck on it.
//
// So this builds the body: one skinned mesh, a footballer's proportions (broad
// shoulders, narrow waist, long legs, a head the right size for the body), and a kit
// that is a kit - a shirt with sleeves and a collar, football shorts, socks that taper
// from the knee to the ankle with a turnover at the top, boots, and a number on the
// back. It is skinned to the same humanoid rig the animation already drives, so the
// run, the knee fold and the arm swing are untouched.
//
// Nothing here is bought or borrowed: it is vertices generated in code.
public static class Footballer
{
    public struct Look
    {
        public Color shirt, shorts, socks, skin, hair, boots, trim, number;
        public int numberValue;
        public bool keeper;
    }

    const int Seg = 10;          // radial segments round a limb
    const int HeadSeg = 14;

    class Mesh
    {
        public List<Vector3> v = new List<Vector3>();
        public List<int>[] tris;
        public List<BoneWeight> w = new List<BoneWeight>();
        public List<Vector2> uv = new List<Vector2>();
        public Dictionary<Transform, int> bone = new Dictionary<Transform, int>();
        public List<Transform> bones = new List<Transform>();

        public Mesh(int submeshes)
        {
            tris = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) tris[i] = new List<int>();
        }

        public int Bone(Transform t)
        {
            if (t == null) return 0;
            int i;
            if (bone.TryGetValue(t, out i)) return i;
            i = bones.Count;
            bones.Add(t);
            bone[t] = i;
            return i;
        }

        public int Vert(Vector3 p, BoneWeight bw, Vector2 uv0)
        {
            v.Add(p);
            w.Add(bw);
            uv.Add(uv0);
            return v.Count - 1;
        }

        public void Tri(int sub, int a, int b, int c)
        {
            tris[sub].Add(a); tris[sub].Add(b); tris[sub].Add(c);
        }
    }

    // Submesh order. One material each, so a colour costs a draw call and nothing else.
    public const int Shirt = 0, Shorts = 1, Skin = 2, Socks = 3, Boots = 4, Hair = 5, Trim = 6, Number = 7;

    public static SkinnedMeshRenderer Build(Transform modelRoot, Animator anim, Look look)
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

        // Built in world space, deliberately. The first version built in the model's own
        // space and divided by its rotation and its scale through the bind poses; the men
        // came out invisible, which is what a wrong bind pose looks like. World space has
        // no such matrix to get wrong: the vertices are where the bones are, and the bind
        // pose is simply the bone's own world-to-local.
        Vector3 P(Transform t) { return t.position; }

        Vector3 hipsP = P(hips), chestP = P(chest), neckP = neck != null ? P(neck) : chestP, headP = P(head);
        Vector3 shLp = shL != null ? P(shL) : P(uaL), shRp = shR != null ? P(shR) : P(uaR);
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
        if (shoulderWidth < 1e-5f) shoulderWidth = Vector3.Distance(shLp, shRp);
        float legLen = Vector3.Distance(ulLp, ftLp);
        float armLen = Vector3.Distance(uaLp, hdLp);
        float torsoLen = Vector3.Distance(hipsP, chestP);
        float headR = Mathf.Max(Vector3.Distance(headP, neckP) * 0.92f, shoulderWidth * 0.20f);

        // A footballer, not a mannequin: shoulders half again the width of the waist, and
        // the head small against the shoulders.
        float chestX = shoulderWidth * 0.46f;
        float chestZ = chestX * 0.62f;
        float waistX = chestX * 0.74f;
        float waistZ = chestZ * 0.86f;
        float hipX = chestX * 0.80f;
        float hipZ = chestZ * 0.92f;
        float thighR = legLen * 0.085f;
        float kneeR = legLen * 0.062f;
        float ankleR = legLen * 0.042f;
        float armR = armLen * 0.075f;
        float elbowR = armLen * 0.062f;
        float wristR = armLen * 0.042f;

        Mesh m = new Mesh(8);
        int bHips = m.Bone(hips), bSpine = m.Bone(spine), bChest = m.Bone(chest);
        int bNeck = m.Bone(neck != null ? neck : chest), bHead = m.Bone(head);
        int bShL = m.Bone(shL != null ? shL : uaL), bShR = m.Bone(shR != null ? shR : uaR);
        int bUaL = m.Bone(uaL), bUaR = m.Bone(uaR), bLaL = m.Bone(laL), bLaR = m.Bone(laR);
        int bHdL = m.Bone(hdL != null ? hdL : laL), bHdR = m.Bone(hdR != null ? hdR : laR);
        int bUlL = m.Bone(ulL), bUlR = m.Bone(ulR), bLlL = m.Bone(llL), bLlR = m.Bone(llR);
        int bFtL = m.Bone(ftL), bFtR = m.Bone(ftR);

        // ---------- torso: shirt ----------
        // Three rings of the spine so the waist bends with the body rather than swinging
        // as one block, with the chest ring the widest.
        Torso(m, hipsP, spine != null ? P(spine) : Vector3.Lerp(hipsP, chestP, 0.5f), chestP,
              hipX, hipZ, waistX, waistZ, chestX, chestZ, bHips, bSpine, bChest, look.shirt);

        // Collar: a short band round the neck in the trim colour, so the shirt reads as a
        // shirt rather than as a painted chest.
        Band(m, chestP, neckP, chestX * 0.42f, chestZ * 0.52f, bChest, bNeck, Trim);

        // ---------- shorts ----------
        Vector3 shortHem = Vector3.Lerp(ulLp, llLp, 0.42f);
        Vector3 shortHemR = Vector3.Lerp(ulRp, llRp, 0.42f);
        ShortsMesh(m, hipsP, (shortHem + shortHemR) * 0.5f, hipX * 1.06f, hipZ * 1.02f,
               hipX * 0.92f, hipZ * 0.95f, bHips, bUlL, bUlR, look.shorts);

        // ---------- legs ----------
        Leg(m, ulLp, llLp, ftLp, thighR, kneeR, ankleR, bUlL, bLlL, bFtL, look);
        Leg(m, ulRp, llRp, ftRp, thighR, kneeR, ankleR, bUlR, bLlR, bFtR, look);

        // ---------- boots ----------
        Boot(m, ftLp, toLp, ankleR, bFtL, look.boots);
        Boot(m, ftRp, toRp, ankleR, bFtR, look.boots);

        // ---------- arms ----------
        Arm(m, shLp, uaLp, laLp, hdLp, armR, elbowR, wristR, bShL, bUaL, bLaL, bHdL, look);
        Arm(m, shRp, uaRp, laRp, hdRp, armR, elbowR, wristR, bShR, bUaR, bLaR, bHdR, look);

        // Which way the man faces, taken from his feet rather than assumed: the toes are
        // in front of the ankles. The hair and the number both need it.
        Vector3 forward = (toLp + toRp) * 0.5f - (ftLp + ftRp) * 0.5f;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
        forward.Normalize();

        // ---------- head ----------
        Vector3 up = (chestP - hipsP).normalized;
        Ball(m, headP, headR, bHead, look.skin, Skin, Vector3.one);
        // A cap of hair, squashed and pushed up and back: a sphere the same size as the
        // head would be a helmet over the face.
        Ball(m, headP + up * headR * 0.34f - forward * headR * 0.10f, headR * 1.02f, bHead, look.hair, Hair,
             new Vector3(1f, 0.66f, 1f));
        Ball(m, neckP, headR * 0.42f, bNeck, look.skin, Skin, Vector3.one);

        // ---------- the number ----------
        // On the back, found from the feet rather than assumed: the toes are in front of
        // the ankles, so the back is the other way. A quad with a digit drawn into a
        // texture, skinned to the chest so it goes where the shirt goes.
        Vector3 back = -forward;
        Vector3 across = Vector3.Cross(up, back).normalized;
        Vector3 numCentre = Vector3.Lerp(hipsP, chestP, 0.72f) + back * (chestZ * 0.99f);
        float numW = chestX * 0.62f, numH = numW * 1.25f;
        Quad(m, numCentre, across, up, numW, numH, bChest, Number, look.numberValue);

        // ---------- assemble ----------
        UnityEngine.Mesh mesh = new UnityEngine.Mesh();
        mesh.name = "Footballer";
        mesh.SetVertices(m.v);
        mesh.SetUVs(0, m.uv);
        for (int i = 0; i < m.tris.Length; i++)
        {
            if (m.tris[i].Count == 0) continue;
            mesh.SetTriangles(m.tris[i], i);
        }
        mesh.boneWeights = m.w.ToArray();
        mesh.bindposes = new Matrix4x4[m.bones.Count];
        for (int i = 0; i < m.bones.Count; i++)
            mesh.bindposes[i] = m.bones[i].worldToLocalMatrix;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        // At the world origin and not parented: with world-space vertices and world-to-local
        // bind poses, the renderer's own transform plays no part in the deformation, and
        // leaving it out means there is one less matrix that can be wrong.
        GameObject go = new GameObject("Kit");
        SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = m.bones.ToArray();
        smr.rootBone = hips;
        smr.sharedMaterials = Materials(look);
        smr.updateWhenOffscreen = true;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        smr.receiveShadows = true;
        Debug.Log("FOOTBALLER bounds centre=" + smr.bounds.center + " size=" + smr.bounds.size +
                  " v0=" + m.v[0] + " hips=" + hips.position);
        Debug.Log("FOOTBALLER verts=" + m.v.Count + " tris=" +
                  (m.tris[0].Count / 3 + m.tris[1].Count / 3 + m.tris[2].Count / 3 + m.tris[3].Count / 3 +
                   m.tris[4].Count / 3 + m.tris[5].Count / 3 + m.tris[6].Count / 3 + m.tris[7].Count / 3) +
                  " shoulder=" + shoulderWidth.ToString("F3") + " leg=" + legLen.ToString("F3") +
                  " number=" + look.numberValue);
        return smr;
    }

    // ---------- parts ----------

    static void Torso(Mesh m, Vector3 hips, Vector3 waist, Vector3 chest,
                      float hx, float hz, float wx, float wz, float cx, float cz,
                      int bHips, int bSpine, int bChest, Color c)
    {
        int rings = 3;
        int[] start = new int[rings + 1];
        Vector3[] axis = { hips, waist, chest };
        float[] rx = { hx, wx, cx };
        float[] rz = { hz, wz, cz };
        int[] boneOf = { bHips, bSpine, bChest };
        int count = 0;
        for (int r = 0; r < rings; r++)
        {
            start[r] = count;
            for (int i = 0; i < Seg; i++)
            {
                float a = Mathf.PI * 2f * i / Seg;
                Vector3 p = axis[r] + new Vector3(Mathf.Cos(a) * rx[r], 0f, Mathf.Sin(a) * rz[r]);
                m.Vert(p, W(boneOf[r], 1f), Vector2.zero);
                count++;
            }
        }
        start[rings] = count;
        for (int r = 0; r < rings - 1; r++)
            for (int i = 0; i < Seg; i++)
            {
                int a0 = start[r] + i, a1 = start[r] + (i + 1) % Seg;
                int b0 = start[r + 1] + i, b1 = start[r + 1] + (i + 1) % Seg;
                m.Tri(Shirt, a0, b0, a1);
                m.Tri(Shirt, a1, b0, b1);
            }
        // cap the top and the bottom so a man is not a tube with holes in him
        Cap(m, chest, cx, cz, start[rings - 1], true, Shirt, c);
        Cap(m, hips, hx, hz, start[0], false, Shirt, c);
    }

    static void ShortsMesh(Mesh m, Vector3 top, Vector3 hem, float tx, float tz, float bx, float bz,
                       int bHips, int bLegL, int bLegR, Color c)
    {
        int topStart = m.v.Count;
        for (int i = 0; i < Seg; i++)
        {
            float a = Mathf.PI * 2f * i / Seg;
            m.Vert(top + new Vector3(Mathf.Cos(a) * tx, 0f, Mathf.Sin(a) * tz), W(bHips, 1f), Vector2.zero);
        }
        int hemStart = m.v.Count;
        for (int i = 0; i < Seg; i++)
        {
            float a = Mathf.PI * 2f * i / Seg;
            float side = Mathf.Sin(a);
            int b = side >= 0f ? bLegL : bLegR;
            BoneWeight bw = W(bLegL, 0.5f);
            bw = Blend(bHips, 0.55f, b, 0.45f);
            m.Vert(hem + new Vector3(Mathf.Cos(a) * bx, 0f, side * bz), bw, Vector2.zero);
        }
        for (int i = 0; i < Seg; i++)
        {
            int a0 = topStart + i, a1 = topStart + (i + 1) % Seg;
            int b0 = hemStart + i, b1 = hemStart + (i + 1) % Seg;
            m.Tri(Shorts, a0, b0, a1);
            m.Tri(Shorts, a1, b0, b1);
        }
        Cap(m, top, tx, tz, topStart, true, Shorts, c);
    }

    static void Leg(Mesh m, Vector3 hip, Vector3 knee, Vector3 ankle,
                    float thighR, float kneeR, float ankleR,
                    int bUpper, int bLower, int bFoot, Look look)
    {
        // thigh: skin from the shorts hem down to the knee
        Tube(m, Vector3.Lerp(hip, knee, 0.42f), knee, thighR * 0.92f, kneeR, bUpper, bLower, Skin, 0.30f);
        // sock: knee to ankle, with a turnover band at the top in the trim colour
        Tube(m, knee, Vector3.Lerp(knee, ankle, 0.86f), kneeR * 1.06f, ankleR * 1.10f, bLower, bFoot, Socks, 0.18f);
        Tube(m, knee, Vector3.Lerp(knee, ankle, 0.14f), kneeR * 1.14f, kneeR * 1.12f, bLower, bLower, Trim, 0f);
    }

    static void Boot(Mesh m, Vector3 ankle, Vector3 toe, float ankleR, int bFoot, Color c)
    {
        Vector3 dir = (toe - ankle);
        if (dir.sqrMagnitude < 1e-8f) dir = Vector3.forward;
        Vector3 mid = ankle + dir * 0.45f;
        float len = dir.magnitude * 1.15f;
        Vector3 side = Vector3.Cross(Vector3.up, dir.normalized).normalized;
        float halfW = ankleR * 1.05f;
        int start = m.v.Count;
        Vector3[] corners =
        {
            mid - dir.normalized * len * 0.5f - side * halfW,
            mid - dir.normalized * len * 0.5f + side * halfW,
            mid + dir.normalized * len * 0.5f + side * halfW,
            mid + dir.normalized * len * 0.5f - side * halfW
        };
        for (int i = 0; i < 4; i++)
        {
            m.Vert(corners[i] + Vector3.down * ankleR * 0.85f, W(bFoot, 1f), Vector2.zero);
            m.Vert(corners[i] + Vector3.up * ankleR * 0.55f, W(bFoot, 1f), Vector2.zero);
        }
        // sole: the four bottom corners are every other vertex
        m.Tri(Boots, start + 0, start + 4, start + 2);
        m.Tri(Boots, start + 0, start + 6, start + 4);
        // sides and top
        for (int i = 0; i < 4; i++)
        {
            int a = start + i * 2, b = start + ((i + 1) % 4) * 2;
            m.Tri(Boots, a, b, a + 1);
            m.Tri(Boots, a + 1, b, b + 1);
        }
        m.Tri(Boots, start + 1, start + 3, start + 5);
        m.Tri(Boots, start + 5, start + 3, start + 7);
    }

    static void Arm(Mesh m, Vector3 shoulder, Vector3 upperArm, Vector3 lowerArm, Vector3 hand,
                    float armR, float elbowR, float wristR,
                    int bSh, int bUpper, int bLower, int bHand, Look look)
    {
        // sleeve: a short shirt sleeve over the top of the arm, then bare arm
        Tube(m, shoulder, Vector3.Lerp(upperArm, lowerArm, 0.30f), armR * 1.22f, armR * 1.10f, bSh, bUpper, Shirt, 0.25f);
        Tube(m, Vector3.Lerp(upperArm, lowerArm, 0.28f), lowerArm, armR * 1.02f, elbowR, bUpper, bLower, Skin, 0.22f);
        Tube(m, lowerArm, hand, elbowR * 0.98f, wristR, bLower, bHand, Skin, 0.25f);
        Ball(m, hand, wristR * 1.35f, bHand, look.skin, Skin, Vector3.one);
    }

    static void Band(Mesh m, Vector3 a, Vector3 b, float rx, float rz, int boneA, int boneB, int sub)
    {
        Tube(m, a, b, rx, rx, boneA, boneB, sub, 0.5f, rz);
    }

    // A tube between two points, elliptical cross-section, with the weight shifting from
    // boneA to boneB over the last stretch so a knee and an elbow bend instead of snapping.
    static void Tube(Mesh m, Vector3 a, Vector3 b, float ra, float rb, int boneA, int boneB, int sub, float blend, float zScale = 1f)
    {
        int rings = 4;
        Vector3 dir = b - a;
        if (dir.sqrMagnitude < 1e-9f) return;
        Vector3 axis = dir.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, axis);
        if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
        side.Normalize();
        Vector3 other = Vector3.Cross(axis, side).normalized;

        int start = m.v.Count;
        for (int r = 0; r < rings; r++)
        {
            float u = (float)r / (rings - 1);
            Vector3 centre = Vector3.Lerp(a, b, u);
            float rad = Mathf.Lerp(ra, rb, u);
            float t = blend > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - blend, 1f, u)) * 0.5f : 0f;
            BoneWeight bw = Blend(boneA, 1f - t, boneB, t);
            for (int i = 0; i < Seg; i++)
            {
                float ang = Mathf.PI * 2f * i / Seg;
                Vector3 p = centre + side * (Mathf.Cos(ang) * rad) + other * (Mathf.Sin(ang) * rad * zScale);
                m.Vert(p, bw, Vector2.zero);
            }
        }
        for (int r = 0; r < rings - 1; r++)
            for (int i = 0; i < Seg; i++)
            {
                int a0 = start + r * Seg + i, a1 = start + r * Seg + (i + 1) % Seg;
                int b0 = start + (r + 1) * Seg + i, b1 = start + (r + 1) * Seg + (i + 1) % Seg;
                m.Tri(sub, a0, b0, a1);
                m.Tri(sub, a1, b0, b1);
            }
    }

    static void Ball(Mesh m, Vector3 centre, float r, int bone, Color c, int sub, Vector3 squash)
    {
        int rings = 7;
        int start = m.v.Count;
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
                m.Vert(p, W(bone, 1f), Vector2.zero);
            }
        }
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < HeadSeg; i++)
            {
                int a0 = start + j * HeadSeg + i, a1 = start + j * HeadSeg + (i + 1) % HeadSeg;
                int b0 = start + (j + 1) * HeadSeg + i, b1 = start + (j + 1) * HeadSeg + (i + 1) % HeadSeg;
                m.Tri(sub, a0, b0, a1);
                m.Tri(sub, a1, b0, b1);
            }
    }

    static void Cap(Mesh m, Vector3 centre, float rx, float rz, int ringStart, bool up, int sub, Color c)
    {
        int centreIndex = m.Vert(centre, m.w[ringStart], Vector2.zero);
        for (int i = 0; i < Seg; i++)
        {
            int a = ringStart + i, b = ringStart + (i + 1) % Seg;
            if (up) m.Tri(sub, centreIndex, a, b);
            else m.Tri(sub, centreIndex, b, a);
        }
    }

    static void Quad(Mesh m, Vector3 centre, Vector3 across, Vector3 up, float w, float h, int bone, int sub, int digit)
    {
        Vector3 right = across.normalized * (w * 0.5f);
        Vector3 top = up.normalized * (h * 0.5f);
        BoneWeight bw = W(bone, 1f);
        int a = m.Vert(centre - right - top, bw, new Vector2(0f, 0f));
        int b = m.Vert(centre + right - top, bw, new Vector2(1f, 0f));
        int c = m.Vert(centre + right + top, bw, new Vector2(1f, 1f));
        int d = m.Vert(centre - right + top, bw, new Vector2(0f, 1f));
        m.Tri(sub, a, b, c);
        m.Tri(sub, a, c, d);
    }

    static BoneWeight W(int bone, float weight)
    {
        BoneWeight bw = new BoneWeight();
        bw.boneIndex0 = bone; bw.weight0 = weight;
        return bw;
    }

    static BoneWeight Blend(int b0, float w0, int b1, float w1)
    {
        BoneWeight bw = new BoneWeight();
        bw.boneIndex0 = b0; bw.weight0 = w0;
        bw.boneIndex1 = b1; bw.weight1 = w1;
        return bw;
    }

    // ---------- materials ----------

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
        mats[Number] = NumberMat(look.number, look.numberValue);
        return mats;
    }

    static Material Mat(Color c, float gloss)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    static Material NumberMat(Color ink, int value)
    {
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Transparent");
        Material m = new Material(sh);
        m.mainTexture = DigitTexture(value, ink);
        m.color = Color.white;
        return m;
    }

    // A digit drawn into a texture rather than imported, five by seven like a scoreboard.
    // Ten patterns, no font, nothing to license.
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

    static Texture2D DigitTexture(int value, Color ink)
    {
        int size = 64;
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = clear;

        string digits = Mathf.Clamp(value, 0, 99).ToString();
        int cellW = 5, cellH = 7;
        int totalW = digits.Length * cellW + (digits.Length - 1);
        float scale = Mathf.Min(size * 0.62f / totalW, size * 0.62f / cellH);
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
}
