using UnityEngine;
using System.Collections.Generic;

public static class CityScatter
{
    static readonly string[] Models = { "building_a", "building_c", "building_e", "building_g", "building_k", "building_n" };
    static readonly string[] Props = { "barrel", "box", "box_large", "fence_fortified", "rock_a", "rock_b" };

    public const float HalfW = 180f;
    public const float HalfL = 400f;

    public static void Build()
    {
        var root = new GameObject("City");
        var rng = new System.Random(20261223);
        var mat = new Material(Shader.Find("Standard"));
        mat.color = new Color(0.42f, 0.42f, 0.44f);

        var placed = new List<Vector3>();
        int tries = 0;
        int count = 0;
        while (count < 110 && tries < 4000)
        {
            tries++;
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfW - 18f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfL - 18f);
            if (new Vector2(x, z).magnitude < 22f) continue;
            bool clash = false;
            foreach (var p in placed)
                if (Mathf.Abs(p.x - x) < 15f && Mathf.Abs(p.z - z) < 15f) { clash = true; break; }
            if (clash) continue;

            string name = Models[rng.Next(Models.Length)];
            var prefab = Resources.Load<GameObject>("models/" + name);
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab, root.transform);
                go.transform.position = new Vector3(x, 0f, z);
                go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(root.transform);
                go.transform.position = new Vector3(x, 8f, z);
                go.GetComponent<Renderer>().sharedMaterial = mat;
            }

            float h = HeightFor(rng);
            var b = go.AddComponent<BoxCollider>();
            var r = go.GetComponentInChildren<Renderer>();
            Vector3 size = r != null ? r.bounds.size : new Vector3(10f, 20f, 10f);
            b.size = new Vector3(size.x, size.y, size.z);
            b.center = new Vector3(0f, size.y * 0.5f, 0f);
            go.transform.localScale = new Vector3(1f, Mathf.Max(0.4f, h / Mathf.Max(1f, size.y)), 1f);
            placed.Add(new Vector3(x, 0f, z));
            count++;
        }

        for (int i = 0; i < 90; i++)
        {
            string name = Props[rng.Next(Props.Length)];
            var prefab = Resources.Load<GameObject>("models/" + name);
            if (prefab == null) continue;
            var go = Object.Instantiate(prefab, root.transform);
            float x = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfW - 10f);
            float z = (float)(rng.NextDouble() * 2.0 - 1.0) * (HalfL - 10f);
            if (new Vector2(x, z).magnitude < 10f) { x += 26f; }
            go.transform.position = new Vector3(x, 0f, z);
            go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
        }

        BuildWall(root.transform, mat);
    }

    // Bimodal skyline carried over from the Godot build: 30% low, 50% mid, 20% tall.
    static float HeightFor(System.Random rng)
    {
        double r = rng.NextDouble();
        if (r < 0.30) return Mathf.Lerp(5.5f, 11f, (float)rng.NextDouble());
        if (r < 0.80) return Mathf.Lerp(12f, 26f, (float)rng.NextDouble());
        return Mathf.Lerp(28f, 44f, (float)rng.NextDouble());
    }

    static void BuildWall(Transform parent, Material mat)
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
