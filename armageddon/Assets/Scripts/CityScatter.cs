using UnityEngine;
using System.Collections.Generic;

public static class CityScatter
{
    static readonly string[] Models = { "building_a", "building_c", "building_e", "building_g", "building_k", "building_n" };
    static readonly string[] Props = { "barrel", "box", "box_large", "fence_fortified", "rock_a", "rock_b" };

    static int CollidersMeshed;
    static int CollidersBoxed;
    static Material roofMat;

    public const float HalfW = 180f;
    public const float HalfL = 400f;
    static readonly Vector3 Spawn = new Vector3(0f, 0f, -6f);

    static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
    static readonly List<GameObject> BlockBuildings = new List<GameObject>();

    public static void Build()
    {
        var root = new GameObject("City");
        var rng = new System.Random(20261223);
        var placed = new List<Vector3>();

        int modelsLoaded = 0, fallbacks = 0, instances = 0, tries = 0;

        while (instances < 110 && tries < 4000)
        {
            tries++;
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfW - 18f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfL - 18f);

            // Keep the spawn clear so the player never starts inside a wall.
            if (new Vector2(x - Spawn.x, z - Spawn.z).magnitude < 32f) continue;

            bool clash = false;
            foreach (var p in placed)
                if (Mathf.Abs(p.x - x) < 15f && Mathf.Abs(p.z - z) < 15f) { clash = true; break; }
            if (clash) continue;

            string name0 = Models[rng.Next(Models.Length)];
            var prefab0 = Resources.Load<GameObject>("models/" + name0);
            if (prefab0 != null) modelsLoaded++; else fallbacks++;

            float h = HeightFor(rng);
            var go = PlaceBuilding(root.transform, rng, new Vector3(x, 0f, z), h, "_o", instances);

            placed.Add(new Vector3(x, 0f, z));
            instances++;
        }

        int props = 0;
        for (int i = 0; i < 110; i++)
        {
            string name = Props[rng.Next(Props.Length)];
            var prefab = Resources.Load<GameObject>("models/" + name);
            if (prefab == null) continue;
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfW - 10f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfL - 10f);
            if (new Vector2(x - Spawn.x, z - Spawn.z).magnitude < 14f) continue;
            var go = Object.Instantiate(prefab, root.transform);
            go.name = name + "_p" + i;
            go.transform.position = new Vector3(x, 0f, z);
            go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            ApplyModelMaterial(go, name);
            props++;
        }

        BuildGround(root.transform);
        int block = BuildSpawnBlock(root.transform, rng, placed);
        BuildLights(root.transform, placed);
        BuildWall(root.transform);
        BuildSkyline(root.transform);

        Debug.Log("BUILDING_COLLIDERS mesh=" + CollidersMeshed + " total=" + (CollidersMeshed + CollidersBoxed));
        Debug.Log("CITY instances=" + instances + " props=" + props + " models_loaded=" + modelsLoaded +
                  " fallbacks=" + fallbacks + " tries=" + tries +
                  " mapsize=" + (HalfW * 2f) + "x" + (HalfL * 2f) + " spawnblock=" + block);
    }


    // Places one building. Height is driven by intended metres, never by the
    // import's own bounds: scale is uniform so proportions survive, and the
    // collider is taken from the mesh bounds before the building is rotated.
    static Material RoofMat()
    {
        if (roofMat != null) return roofMat;
        roofMat = new Material(Shader.Find("Standard"));
        var t = Resources.Load<Texture2D>("tex/concrete_diff");
        if (t != null)
        {
            roofMat.mainTexture = t;
            roofMat.mainTextureScale = new Vector2(3f, 3f);
            roofMat.color = new Color(0.55f, 0.55f, 0.57f);
        }
        else roofMat.color = new Color(0.22f, 0.22f, 0.24f);
        roofMat.SetFloat("_Glossiness", 0.08f);
        return roofMat;
    }

    static GameObject PlaceBuilding(Transform parent, System.Random rng, Vector3 pos, float targetH, string tag, int idx)
    {
        string name = Models[rng.Next(Models.Length)];
        var prefab = Resources.Load<GameObject>("models/" + name);
        GameObject go;
        if (prefab != null)
        {
            go = Object.Instantiate(prefab, parent);
            go.name = name + tag + idx;
            ApplyModelMaterial(go, name);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent);
            go.name = "fallback" + tag + idx;
            go.GetComponent<Renderer>().sharedMaterial = PlainMat();
        }

        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;

        var r = go.GetComponentInChildren<Renderer>();
        Vector3 size0 = r != null ? r.bounds.size : new Vector3(10f, 18f, 10f);
        float k = targetH / Mathf.Max(0.01f, size0.y);
        go.transform.localScale = Vector3.one * k;

        // The collider must be the drawn geometry, not a box around it. A
        // bounds box is bigger than the facade and sits off its centre, and
        // everything that asks the physics a question has been getting the
        // wrong answer ever since: a spawn direction reads 120 m clear while
        // the screen shows a wall 1.5 m away, an enemy walks into a building,
        // and a ray to a soldier standing behind a facade reports clear. A
        // MeshCollider on the same mesh cannot disagree with what is drawn.
        bool meshed = false;
        var mf = go.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
            meshed = true;
        }
        if (!meshed)
        {
            CollidersBoxed++;
            var b = go.AddComponent<BoxCollider>();
            b.size = size0 / k;
            b.center = new Vector3(0f, b.size.y * 0.5f, 0f);
            if (r != null)
            {
                // Use the mesh's real footprint, not an assumed base-centred pivot.
                Vector3 c = go.transform.InverseTransformPoint(r.bounds.center);
                b.center = c;
            }
        }
        CollidersMeshed++;

        // Urban roof. The carried-over models have dome roofs, which read as a
        // village rather than a city. A flat cap at the building's own top gives
        // a skyline of flat roofs, hides the dome behind it, and costs two
        // boxes. Tall buildings get a rooftop unit so the silhouette varies.
        if (r != null)
        {
            Bounds wb = r.bounds;
            float fx = wb.size.x * 1.03f;
            float fz = wb.size.z * 1.03f;
            float top = wb.max.y;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = go.name + "_cap";
            cap.transform.SetParent(parent);
            cap.transform.position = new Vector3(pos.x, top + 0.25f, pos.z);
            cap.transform.localScale = new Vector3(fx, 0.5f, fz);
            cap.GetComponent<Renderer>().sharedMaterial = RoofMat();
            Object.Destroy(cap.GetComponent<Collider>());

            var parapet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            parapet.name = go.name + "_parapet";
            parapet.transform.SetParent(parent);
            parapet.transform.position = new Vector3(pos.x, top + 0.85f, pos.z);
            parapet.transform.localScale = new Vector3(fx * 0.94f, 0.7f, fz * 0.94f);
            parapet.GetComponent<Renderer>().sharedMaterial = RoofMat();
            Object.Destroy(parapet.GetComponent<Collider>());

            if (targetH > 24f)
            {
                var unit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                unit.name = go.name + "_roofunit";
                unit.transform.SetParent(parent);
                unit.transform.position = new Vector3(pos.x + fx * 0.18f, top + 2.1f, pos.z - fz * 0.15f);
                unit.transform.localScale = new Vector3(fx * 0.28f, 2.2f, fz * 0.28f);
                unit.GetComponent<Renderer>().sharedMaterial = RoofMat();
                Object.Destroy(unit.GetComponent<Collider>());
            }
        }

        go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
        return go;
    }

    // Streets, kerbs, pavements and street-level geometry. A correct-height
    // city on a bare plane still reads as a test scene.
    static void BuildGround(Transform parent)
    {
        var asphalt = new Material(Shader.Find("Standard"));
        var at = Resources.Load<Texture2D>("tex/asphalt_diff");
        if (at != null) { asphalt.mainTexture = at; asphalt.mainTextureScale = new Vector2(4f, 40f); }
        else asphalt.color = new Color(0.16f, 0.16f, 0.17f);
        asphalt.SetFloat("_Glossiness", 0.18f);

        var concrete = new Material(Shader.Find("Standard"));
        var ct = Resources.Load<Texture2D>("tex/concrete_diff");
        if (ct != null) { concrete.mainTexture = ct; concrete.mainTextureScale = new Vector2(2f, 12f); }
        else concrete.color = new Color(0.32f, 0.32f, 0.33f);
        concrete.SetFloat("_Glossiness", 0.08f);

        var kerbMat = new Material(Shader.Find("Standard"));
        kerbMat.color = new Color(0.42f, 0.42f, 0.43f);

        void Slab(string nm, Vector3 pos, Vector3 size, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
            q.name = nm;
            q.transform.SetParent(parent);
            q.transform.position = pos;
            q.transform.localScale = size;
            q.GetComponent<Renderer>().sharedMaterial = m;
            var col = q.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
        }

        // Main street through the spawn, plus one cross street.
        Slab("RoadNS", new Vector3(Spawn.x, 0.02f, Spawn.z), new Vector3(9f, 0.04f, 240f), asphalt);
        Slab("RoadEW", new Vector3(Spawn.x, 0.03f, Spawn.z + 26f), new Vector3(180f, 0.04f, 9f), asphalt);

        // Pavements either side, and kerbs between pavement and road.
        Slab("WalkNS_L", new Vector3(Spawn.x - 6.2f, 0.10f, Spawn.z), new Vector3(3.2f, 0.20f, 240f), concrete);
        Slab("WalkNS_R", new Vector3(Spawn.x + 6.2f, 0.10f, Spawn.z), new Vector3(3.2f, 0.20f, 240f), concrete);
        Slab("WalkEW_L", new Vector3(Spawn.x, 0.10f, Spawn.z + 26f - 6.2f), new Vector3(180f, 0.20f, 3.2f), concrete);
        Slab("WalkEW_R", new Vector3(Spawn.x, 0.10f, Spawn.z + 26f + 6.2f), new Vector3(180f, 0.20f, 3.2f), concrete);

        Slab("KerbNS_L", new Vector3(Spawn.x - 4.6f, 0.11f, Spawn.z), new Vector3(0.35f, 0.22f, 240f), kerbMat);
        Slab("KerbNS_R", new Vector3(Spawn.x + 4.6f, 0.11f, Spawn.z), new Vector3(0.35f, 0.22f, 240f), kerbMat);
        Slab("KerbEW_L", new Vector3(Spawn.x, 0.11f, Spawn.z + 26f - 4.6f), new Vector3(180f, 0.22f, 0.35f), kerbMat);
        Slab("KerbEW_R", new Vector3(Spawn.x, 0.11f, Spawn.z + 26f + 4.6f), new Vector3(180f, 0.22f, 0.35f), kerbMat);

        // Scale reference within ten metres of the camera: barriers, low walls, debris.
        var barrier = new Material(Shader.Find("Standard"));
        barrier.color = new Color(0.46f, 0.46f, 0.44f);
        var rng = new System.Random(99);
        int street = 0;
        for (int i = 0; i < 26; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = 5.5f + (float)rng.NextDouble() * 6.5f;
            Vector3 p = new Vector3(Spawn.x + Mathf.Cos(a) * r, 0f, Spawn.z + Mathf.Sin(a) * r);
            if (rng.NextDouble() < 0.5)
                Slab("Barrier" + i, p + Vector3.up * 0.45f, new Vector3(2.0f, 0.9f, 0.45f), barrier);
            else
                Slab("LowWall" + i, p + Vector3.up * 0.35f, new Vector3(2.6f, 0.7f, 0.35f), concrete);
            street++;
        }
        Debug.Log("CITY_GROUND roads=2 kerbs=4 street_props=" + street);
    }

    // A dense block around the spawn, so the first thing the player sees is a
    // place and not a horizon. Grid with jitter, streets left between rows.
    static float minClear = 999f;

    static float FootprintRadius(GameObject go)
    {
        var col = go.GetComponent<BoxCollider>();
        if (col == null) return 0f;
        Vector3 s = Vector3.Scale(col.size, go.transform.lossyScale);
        return 0.5f * Mathf.Sqrt(s.x * s.x + s.z * s.z);
    }

    static int BuildSpawnBlock(Transform parent, System.Random rng, List<Vector3> placed)
    {
        const float cell = 16f;
        int n = 0;
        minClear = 999f;
        for (int gx = -5; gx <= 5; gx++)
        {
            for (int gz = -5; gz <= 5; gz++)
            {
                float x = Spawn.x + gx * cell + (float)(rng.NextDouble() * 3.0 - 1.5);
                float z = Spawn.z + gz * cell + (float)(rng.NextDouble() * 3.0 - 1.5);
                float d = new Vector2(x - Spawn.x, z - Spawn.z).magnitude;
                if (d < 15f) continue;                       // never on the player
                if (d > 105f) continue;                      // this is the near block only
                if (rng.NextDouble() < 0.22) continue;        // gaps and cross streets
                if ((gx % 2 == 0) && (gz % 2 == 0)) continue; // keep a street grid

                bool clash = false;
                foreach (var p in placed)
                    if (Mathf.Abs(p.x - x) < 11f && Mathf.Abs(p.z - z) < 11f) { clash = true; break; }
                if (clash) continue;

                float h = 18f + (float)rng.NextDouble() * 16f;   // 18-34 m: urban massing, not a village
                var go = PlaceBuilding(parent, rng, new Vector3(x, 0f, z), h, "_b", n);

                // The cell may be far enough while the footprint reaches back to
                // the spawn. Measure the real footprint and drop it if it does.
                float rad = FootprintRadius(go);
                float clear = Mathf.Sqrt((x - Spawn.x) * (x - Spawn.x) + (z - Spawn.z) * (z - Spawn.z)) - rad;
                if (clear < 10f)
                {
                    Object.Destroy(go);
                    continue;
                }
                minClear = Mathf.Min(minClear, clear);
                placed.Add(new Vector3(x, 0f, z));
                BlockBuildings.Add(go);
                n++;
            }
        }

        // Street furniture in the gaps so the block is not just boxes.
        for (int i = 0; i < 46; i++)
        {
            string name = Props[rng.Next(Props.Length)];
            var prefab = Resources.Load<GameObject>("models/" + name);
            if (prefab == null) continue;
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = 16f + (float)rng.NextDouble() * 78f;
            var go = Object.Instantiate(prefab, parent);
            go.name = name + "_s" + i;
            go.transform.position = new Vector3(Spawn.x + Mathf.Cos(a) * r, 0f, Spawn.z + Mathf.Sin(a) * r);
            go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            ApplyModelMaterial(go, name);
        }
        return n;
    }

    // A night scene still needs a light source. Street lamps near the spawn and
    // lit windows on the near block, so buildings read as buildings instead of
    // black silhouettes.
    static void BuildLights(Transform parent, List<Vector3> placed)
    {
        var warm = new Color(1.0f, 0.82f, 0.55f);
        var poleMat = new Material(Shader.Find("Standard"));
        poleMat.color = new Color(0.10f, 0.10f, 0.11f);

        int lamps = 0;
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            float r = 24f + i * 4f;
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(parent);
            pole.transform.position = new Vector3(Spawn.x + Mathf.Cos(a) * r, 3f, Spawn.z + Mathf.Sin(a) * r);
            pole.transform.localScale = new Vector3(0.18f, 3f, 0.18f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;
            var col = pole.GetComponent<Collider>(); if (col != null) Object.Destroy(col);

            var lampGo = new GameObject("Lamp" + i);
            lampGo.transform.SetParent(parent);
            lampGo.transform.position = new Vector3(pole.transform.position.x, 6.1f, pole.transform.position.z);
            var lt = lampGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 26f;
            lt.intensity = 2.6f;
            lt.color = warm;
            lt.shadows = LightShadows.None;
            lamps++;
        }

        // Two lamps over the spawn street. The opening frame is the one the
        // player judges the whole game by, and at night the street he opens onto
        // had no light on it at all: depth that is really there read as a void.
        // Pools of warm light down the spawn street. Five small-radius lamps
        // cost less than two big ones and do the thing that matters: the ground
        // leads away from him in steps, so the frame reads as a street and he
        // can see which way to walk. No shadows on any of them.
        for (int i = 0; i < 5; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float z = Spawn.z + 9f + i * 15f;
            var lampGo = new GameObject("SpawnLamp" + i);
            lampGo.transform.SetParent(parent);
            lampGo.transform.position = new Vector3(Spawn.x + side * 4.6f, 4.6f, z);
            var lt = lampGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 17f;
            lt.intensity = 4.5f;
            lt.color = warm;
            lt.shadows = LightShadows.None;
            lamps++;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(parent);
            pole.transform.position = new Vector3(Spawn.x + side * 4.6f, 2.3f, z);
            pole.transform.localScale = new Vector3(0.16f, 2.3f, 0.16f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;
            var pc = pole.GetComponent<Collider>(); if (pc != null) Object.Destroy(pc);
        }

        // Lit windows: quads parented to their own building, placed in the
        // building's local space and clamped inside its height. A window that
        // cannot be proven inside its building is not drawn at all.
        var winMat = new Material(Shader.Find("Standard"));
        winMat.color = new Color(0.62f, 0.50f, 0.33f);
        winMat.EnableKeyword("_EMISSION");
        winMat.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.38f) * 0.55f);

        int wins = 0, outside = 0, attempts = 0;
        var rng = new System.Random(4242);
        foreach (var bgo in BlockBuildings)
        {
            if (bgo == null) continue;
            var col = bgo.GetComponent<BoxCollider>();
            if (col == null) continue;
            if (rng.NextDouble() < 0.35) continue;

            Vector3 half = col.size * 0.5f;
            Vector3 centreLocal = col.center;
            Vector3 toSpawnLocal = bgo.transform.InverseTransformDirection(Spawn - bgo.transform.position);
            toSpawnLocal.y = 0f;
            if (toSpawnLocal.sqrMagnitude < 0.0001f) toSpawnLocal = Vector3.forward;

            // Dominant face of the box that looks back at the player.
            bool faceX = Mathf.Abs(toSpawnLocal.x) > Mathf.Abs(toSpawnLocal.z);
            float sign = faceX ? Mathf.Sign(toSpawnLocal.x) : Mathf.Sign(toSpawnLocal.z);

            int count = 3 + rng.Next(6);
            for (int i = 0; i < count; i++)
            {
                float y01 = 0.15f + (float)rng.NextDouble() * 0.70f;   // clamped in the box
                float across = (float)(rng.NextDouble() * 1.4 - 0.7);
                Vector3 lp = centreLocal;
                if (faceX)
                {
                    lp.x += sign * (half.x + 0.045f);   // fully proud: no coplanar faces
                    lp.z += across * half.z;
                }
                else
                {
                    lp.z += sign * (half.z + 0.045f);
                    lp.x += across * half.x;
                }
                lp.y = centreLocal.y - half.y + col.size.y * y01;

                // A thin box rather than a quad: a quad is only visible from one
                // side, and a back-facing window would simply vanish.
                attempts++;
                var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
                q.name = "win";
                q.transform.SetParent(bgo.transform, false);
                q.transform.localPosition = lp;
                q.transform.localRotation = faceX
                    ? Quaternion.Euler(0f, sign > 0 ? 90f : -90f, 0f)
                    : Quaternion.Euler(0f, sign > 0 ? 0f : 180f, 0f);
                var s = bgo.transform.localScale;
                q.transform.localScale = new Vector3(0.85f / Mathf.Max(0.01f, s.x),
                                                     1.25f / Mathf.Max(0.01f, s.y),
                                                     0.06f / Mathf.Max(0.01f, s.z));
                var qc = q.GetComponent<Collider>(); if (qc != null) Object.Destroy(qc);

                // Same-space invariant: the window is placed from the collider's
                // local numbers, so the test runs on those numbers too. A world
                // AABB of a rotated, scaled box was the wrong space and rejected
                // most windows for no real reason.
                Vector3 lpMin = centreLocal - half;
                Vector3 lpMax = centreLocal + half;
                const float tol = 0.06f;
                bool okX = lp.x >= lpMin.x - tol && lp.x <= lpMax.x + tol;
                bool okY = lp.y >= lpMin.y - tol && lp.y <= lpMax.y + tol;
                bool okZ = lp.z >= lpMin.z - tol && lp.z <= lpMax.z + tol;
                if (!(okX && okY && okZ))
                {
                    Object.Destroy(q);
                    outside++;
                    if (outside <= 3)
                    {
                        string axis = !okX ? "x" : (!okY ? "y" : "z");
                        Debug.Log("WINDOW_REJECT axis=" + axis + " lp=" + lp.x.ToString("F2") + "," + lp.y.ToString("F2") + "," + lp.z.ToString("F2") +
                                  " min=" + lpMin.x.ToString("F2") + "," + lpMin.y.ToString("F2") + "," + lpMin.z.ToString("F2") +
                                  " max=" + lpMax.x.ToString("F2") + "," + lpMax.y.ToString("F2") + "," + lpMax.z.ToString("F2"));
                    }
                    continue;
                }
                var qr = q.GetComponent<Renderer>();
                qr.sharedMaterial = winMat;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // no acne from thin boxes
                qr.receiveShadows = false;
                wins++;
            }
        }
        Debug.Log("CITY_LIGHT lamps=" + lamps + " windows=" + wins + " outside=" + outside +
                  " attempts=" + attempts);
        ReportScale();
        Debug.Log("SPAWN_CLEAR min_footprint_gap=" + minClear.ToString("F1") + " (want >= 10)");
    }

    // What the frames cannot tell me: how far and how tall the near buildings
    // actually are, and how high the eye sits. Logged at build time.
    static void ReportScale()
    {
        var cam = Camera.main;
        if (cam != null)
            Debug.Log("SCALE_EYE y=" + cam.transform.position.y.ToString("F2") +
                      " x=" + cam.transform.position.x.ToString("F2") +
                      " z=" + cam.transform.position.z.ToString("F2") +
                      " fov=" + cam.fieldOfView.ToString("F0"));

        var list = new List<KeyValuePair<float, string>>();
        foreach (var b in BlockBuildings)
        {
            if (b == null) continue;
            var r = b.GetComponentInChildren<Renderer>();
            float h = r != null ? r.bounds.size.y : 0f;
            float d = Vector3.Distance(new Vector3(Spawn.x, 0f, Spawn.z), new Vector3(b.transform.position.x, 0f, b.transform.position.z));
            list.Add(new KeyValuePair<float, string>(d, "d=" + d.ToString("F1") + " h=" + h.ToString("F1")));
        }
        list.Sort((a, b) => a.Key.CompareTo(b.Key));
        string s = "";
        for (int i = 0; i < Mathf.Min(5, list.Count); i++) s += " [" + list[i].Value + "]";
        Debug.Log("SCALE_NEAREST" + s + " block_count=" + BlockBuildings.Count);
    }

    // The building GLBs carry no embedded texture; their colormaps shipped as
    // separate files in the Godot build. Without this they import as grey slabs.
    static void ApplyModelMaterial(GameObject go, string name)
    {
        Material mat;
        if (!MatCache.TryGetValue(name, out mat))
        {
            mat = new Material(Shader.Find("Standard"));
            var tex = Resources.Load<Texture2D>("tex/" + name + "_colormap");
            if (tex != null) { mat.mainTexture = tex; mat.color = Color.white; }
            else { mat.color = new Color(0.30f, 0.30f, 0.31f); }
            mat.SetFloat("_Glossiness", 0.12f);
            MatCache[name] = mat;
        }
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
    }

    static Material PlainMat()
    {
        Material m;
        if (!MatCache.TryGetValue("__plain", out m))
        {
            m = new Material(Shader.Find("Standard"));
            m.color = new Color(0.26f, 0.26f, 0.27f);
            MatCache["__plain"] = m;
        }
        return m;
    }

    // Bimodal skyline carried over from the Godot build: 30% low, 50% mid, 20% tall.
    static float HeightFor(System.Random rng)
    {
        double r = rng.NextDouble();
        if (r < 0.30) return Mathf.Lerp(5.5f, 11f, (float)rng.NextDouble());
        if (r < 0.80) return Mathf.Lerp(12f, 26f, (float)rng.NextDouble());
        return Mathf.Lerp(28f, 44f, (float)rng.NextDouble());
    }

    // Distant silhouettes outside the wall so the horizon is not empty sky.
    static void BuildSkyline(Transform parent)
    {
        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(0.085f, 0.095f, 0.11f);
        var rng = new System.Random(771);
        int n = 0;
        for (int i = 0; i < 70; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = 430f + (float)rng.NextDouble() * 170f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float h = 18f + (float)rng.NextDouble() * 62f;
            go.transform.localScale = new Vector3(14f + (float)rng.NextDouble() * 26f, h, 14f + (float)rng.NextDouble() * 26f);
            go.transform.position += Vector3.up * h * 0.5f;
            go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 90.0), 0f);
            var col = go.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            n++;
        }
        Debug.Log("CITY skyline=" + n);
    }

    static void BuildWall(Transform parent)
    {
        var wallMat = new Material(Shader.Find("Standard"));
        wallMat.color = new Color(0.16f, 0.16f, 0.17f);
        void Seg(Vector3 pos, Vector3 scale)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.transform.SetParent(parent);
            w.transform.position = pos;
            w.transform.localScale = scale;
            w.GetComponent<Renderer>().sharedMaterial = wallMat;
        }
        Seg(new Vector3(0f, 3f, HalfL), new Vector3(HalfW * 2f, 6f, 1.2f));
        Seg(new Vector3(0f, 3f, -HalfL), new Vector3(HalfW * 2f, 6f, 1.2f));
        Seg(new Vector3(HalfW, 3f, 0f), new Vector3(1.2f, 6f, HalfL * 2f));
        Seg(new Vector3(-HalfW, 3f, 0f), new Vector3(1.2f, 6f, HalfL * 2f));
    }
}
