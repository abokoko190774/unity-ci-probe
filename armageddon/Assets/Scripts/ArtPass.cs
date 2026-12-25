using UnityEngine;
using UnityEngine.UI;

// Look pass: sky, grade, vignette and dust. Kept separate from Bootstrap so the
// art can be tuned without touching scene assembly.
public static class ArtPass
{
    public static void Apply(Camera cam)
    {
        Sky(cam);
        Grade(cam);
        Dust(cam.transform);
    }

    static void Sky(Camera cam)
    {
        var sh = Shader.Find("Skybox/Procedural");
        if (sh != null)
        {
            var m = new Material(sh);
            m.SetFloat("_SunSize", 0.035f);
            m.SetFloat("_SunSizeConvergence", 4f);
            m.SetFloat("_AtmosphereThickness", 0.62f);
            // Sky lightest, so a skyline reads as a silhouette against it.
            m.SetColor("_SkyTint", new Color(0.42f, 0.50f, 0.66f));
            m.SetColor("_GroundColor", new Color(0.05f, 0.06f, 0.08f));
            m.SetFloat("_Exposure", 1.00f);
            RenderSettings.skybox = m;
            RenderSettings.sun = Object.FindObjectOfType<Light>();
            cam.clearFlags = CameraClearFlags.Skybox;
        }
        else
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.075f, 0.105f);
        }
        DynamicGI.UpdateEnvironment();
    }

    // Vignette and a cool grade, drawn as screen overlays so it costs nothing on the GPU.
    static void Grade(Camera cam)
    {
        var go = new GameObject("Grade");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        go.AddComponent<CanvasScaler>();
        go.AddComponent<GraphicRaycaster>();

        var vig = new GameObject("Vignette").AddComponent<RawImage>();
        vig.transform.SetParent(go.transform, false);
        vig.texture = VignetteTex(256);
        vig.raycastTarget = false;
        var rt = vig.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        // 0.85 crushed the edges into the same dark value as everything else.
        vig.color = new Color(1f, 1f, 1f, 0.45f);

        var tint = new GameObject("CoolTint").AddComponent<Image>();
        tint.transform.SetParent(go.transform, false);
        tint.color = new Color(0.10f, 0.16f, 0.24f, 0.10f);
        tint.raycastTarget = false;
        var trt = tint.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
    }

    static Texture2D VignetteTex(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var c = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.Clamp01(Mathf.Pow(r, 2.2f) * 0.95f);
                c[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
        }
        t.SetPixels32(c);
        t.Apply();
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    static void Dust(Transform parent)
    {
        var go = new GameObject("Dust");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 8f, 12f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 9f;
        main.startSpeed = 0.35f;
        main.startSize = 0.09f;
        main.startColor = new Color(0.85f, 0.86f, 0.90f, 0.20f);
        main.maxParticles = 240;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 26f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(40f, 10f, 40f);
        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        var sh = Shader.Find("Particles/Standard Unlit");
        if (sh == null)
        {
            // Never draw a missing shader. No dust is better than magenta dust.
            var emOff = ps.emission;
            emOff.rateOverTime = 0f;
            psr.enabled = false;
            return;
        }
        var mat = new Material(sh);
        mat.SetColor("_Color", new Color(1f, 1f, 1f, 0.25f));
        psr.material = mat;
    }
}
