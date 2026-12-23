using UnityEngine;
using System.Collections.Generic;

public static class CityScatter
{
    static readonly string[] Models = { "building_a", "building_c", "building_e", "building_g", "building_k", "building_n" };
    static readonly string[] Props = { "barrel", "box", "box_large", "fence_fortified", "rock_a", "rock_b" };

    public const float HalfW = 180f;
    public const float HalfL = 400f;
    static readonly Vector3 Spawn = new Vector3(0f, 0f, -6f);

    static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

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

            string name = Models[rng.Next(Models.Length)];
            var prefab = Resources.Load<GameObject>("models/" + name);
            GameObject go;

            if (prefab != null)
            {
                modelsLoaded++;
                go = Object.Instantiate(prefab, root.transform);
                go.name = name + "_" + instances;
                go.transform.position = new Vector3(x, 0f, z);
                go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                ApplyModelMaterial(go, name);
            }
            else
            {
                fallbacks++;
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(root.transform);
                go.name = "fallback_" + instances;
                go.transform.position = new Vector3(x, 0f, z);
                go.GetComponent<Renderer>().sharedMaterial = PlainMat();
            }

            float h = HeightFor(rng);
            var r = go.GetComponentInChildren<Renderer>();
            Vector3 size = r != null ? r.bounds.size : new Vector3(10f, 20f, 10f);
            float sy = Mathf.Clamp(h / Mathf.Max(1f, size.y), 0.35f, 3.5f);
            go.transform.localScale = new Vector3(go.transform.localScale.x, go.transform.localScale.y * sy, go.transform.localScale.z);

            var b = go.AddComponent<BoxCollider>();
            b.size = new Vector3(size.x, size.y, size.z);
            b.center = new Vector3(0f, size.y * 0.5f, 0f);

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

        BuildWall(root.transform);
        BuildSkyline(root.transform);

        Debug.Log("CITY instances=" + instances + " props=" + props + " models_loaded=" + modelsLoaded +
                  " fallbacks=" + fallbacks + " tries=" + tries +
                  " mapsize=" + (HalfW * 2f) + "x" + (HalfL * 2f));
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
