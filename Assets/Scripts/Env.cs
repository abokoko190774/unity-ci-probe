using System.Collections;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

// The pitch surface and the world around the cage. Both come from files that
// ship in StreamingAssets: two CC0 concrete/asphalt photographs from ambientCG
// for the surface, and a stadium model for the backdrop behind the cage walls.
// Every runtime-loaded model gets its materials replaced, because the glTF
// importer's own shader is not in the build and would draw magenta.
public class Env : MonoBehaviour
{
    public static Env I;

    GameBootstrap g;
    Texture2D asphalt;
    Texture2D concrete;
    Texture2D pitch;
    Texture2D netTex, ringTex;

    public void Init(GameBootstrap boot, bool withStadium)
    {
        I = this;
        g = boot;
        StartCoroutine(LoadTextures());
        // The stadium model wraps the pitch in its own green field and its
        // stands sit between the camera and the cage, so it is off by default
        // and only loads with --ez stadium true while it is being fitted.
        if (withStadium) LoadStadium();
    }

    static string Url(string rel)
    {
        return Application.streamingAssetsPath + "/" + rel;
    }

    IEnumerator LoadTextures()
    {
        // The turf is warm and dark now, the way the reference frame is: the
        // ground is one of the darkest things on screen, not the brightest, and
        // the players are what the eye lands on. Same designed texture, its
        // luminance carried onto the sampled warm ramp.
        yield return LoadOne("tex/pitch_warm.png", delegate (Texture2D t) { pitch = t; });
        yield return LoadOne("tex/net.png", delegate (Texture2D t) { netTex = t; });
        // The ring needs its alpha: LoadOne decodes as RGB24, which threw the ring's
        // transparent middle away and left a solid white square lying on the pitch.
        yield return LoadOneAlpha("tex/ring.png", delegate (Texture2D t) { ringTex = t; });
        yield return LoadOne("tex/asphalt.jpg", delegate (Texture2D t) { asphalt = t; });
        yield return LoadOne("tex/concrete.jpg", delegate (Texture2D t) { concrete = t; });

        // The pitch is a designed turf texture, not a tinted photograph: the
        // court is eight 3 m panels, so one tile across each panel makes 1.5 m
        // mowing stripes that line up from panel to panel.
        // The palette owns the floor. The turf photograph was setting both court
        // materials to near-white and multiplying its own warm grey over them, which
        // erased the navy the whole colour language is built on: the frames came back
        // with a pale mauve pitch and a pale minimap. The floor is now the two palette
        // tones and the stripe geometry, with no photograph on top of it.
        Debug.Log("ENV_FLOOR texture=skipped colours=palette pitchLoaded=" + (pitch != null));
        if (netTex != null)
        {
            netTex.filterMode = FilterMode.Trilinear;
            for (int i = 0; i < GameBootstrap.NetMats.Count; i++)
                GameBootstrap.NetMats[i].mainTexture = netTex;
            Debug.Log("ENV_NET panels=" + GameBootstrap.NetMats.Count + " " + netTex.width + "x" + netTex.height);
        }

        if (ringTex != null && GameBootstrap.RingMat != null)
        {
            // Mipmaps are the whole point of this asset: the ring is seen at a shallow
            // angle from the camera and an unmipmapped texture aliases into dots.
            ringTex.filterMode = FilterMode.Trilinear;
            ringTex.anisoLevel = 4;
            GameBootstrap.RingMat.mainTexture = ringTex;
            Debug.Log("ENV_RING tex=" + ringTex.width + "x" + ringTex.height);
        }

        if (asphalt != null)
        {
            // Outside the cage only. The court itself is turf above; if the turf
            // failed to load this keeps the pitch from reading as a flat colour.
            Apply(g.baseMat, asphalt, new Vector2(6f, 6f));
        }
        if (concrete != null)
        {
            Apply(g.wallMat, concrete, new Vector2(4f, 2f));
            Apply(g.fenceMat, concrete, new Vector2(6f, 2f));
        }
        Debug.Log("ENV_TEX pitch=" + (pitch != null) + " net=" + (netTex != null) +
                  " asphalt=" + (asphalt != null) + " concrete=" + (concrete != null));
    }

    IEnumerator LoadOneAlpha(string rel, System.Action<Texture2D> done)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(Url(rel)))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("ENV_TEX_FAILED " + rel + " " + req.error);
                yield break;
            }
            byte[] data = req.downloadHandler.data;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!t.LoadImage(data))
            {
                Debug.Log("ENV_TEX_DECODE_FAILED " + rel);
                yield break;
            }
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.Apply(true);
            Debug.Log("ENV_TEX_OK " + rel + " " + t.width + "x" + t.height + " bytes=" + data.Length);
            if (done != null) done(t);
        }
    }

    IEnumerator LoadOne(string rel, System.Action<Texture2D> done)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(Url(rel)))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("ENV_TEX_FAILED " + rel + " " + req.error);
                yield break;
            }
            byte[] data = req.downloadHandler.data;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, true);
            if (!t.LoadImage(data))
            {
                Debug.Log("ENV_TEX_DECODE_FAILED " + rel);
                yield break;
            }
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.Apply(true);
            Debug.Log("ENV_TEX_OK " + rel + " " + t.width + "x" + t.height + " bytes=" + data.Length);
            done(t);
        }
    }

    static void Apply(Material m, Texture2D t, Vector2 tiling)
    {
        if (m == null || t == null) return;
        m.mainTexture = t;
        m.mainTextureScale = tiling;
        m.mainTextureOffset = Vector2.zero;
    }

    async void LoadStadium()
    {
        GameObject root = new GameObject("Stadium");
        root.SetActive(false);
        root.transform.SetParent(transform, false);

        GltfImport imp = new GltfImport();
        bool ok = await imp.Load(Url("env/stadium.glb"));
        if (ok) ok = await imp.InstantiateMainSceneAsync(root.transform);
        if (!ok || root == null)
        {
            Debug.Log("ENV_STADIUM_FAILED");
            if (root != null) Object.Destroy(root);
            return;
        }

        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0)
        {
            Debug.Log("ENV_STADIUM_EMPTY");
            return;
        }

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        // The model arrives with its own origin somewhere off in a corner, so
        // fit it by its bounds: centre it on the pitch and size it so the stands
        // sit just outside the cage.
        float targetWidth = GameBootstrap.FieldHalfLength * 2f * 2.3f;
        float scale = targetWidth / Mathf.Max(0.01f, b.size.x);
        root.transform.localScale = Vector3.one * scale;

        Vector3 centre = b.center;
        root.transform.position = new Vector3(-centre.x * scale, -b.min.y * scale - 1.2f, -centre.z * scale);

        Color[] palette = {
            new Color(0.16f, 0.22f, 0.36f), new Color(0.09f, 0.10f, 0.12f),
            new Color(0.62f, 0.62f, 0.60f), new Color(0.22f, 0.34f, 0.18f),
            new Color(0.20f, 0.21f, 0.23f), new Color(0.42f, 0.43f, 0.45f)
        };
        Shader sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Diffuse");
        if (sh == null) sh = Shader.Find("Standard");
        if (sh == null)
        {
            Debug.Log("ENV_STADIUM_NO_SHADER");
            return;
        }
        for (int i = 0; i < rs.Length; i++)
        {
            Color c = palette[i % palette.Length];
            Material src = rs[i].sharedMaterial;
            if (src != null && src.HasProperty("_Color"))
            {
                Color own = src.GetColor("_Color");
                if (own.r + own.g + own.b > 0.25f && Mathf.Max(own.r, Mathf.Max(own.g, own.b)) < 0.99f) c = own;
            }
            Material m = new Material(sh);
            m.color = c;
            rs[i].material = m;
            if (i < 8) Debug.Log("ENV_STADIUM_MAT " + i + " " + rs[i].name + " -> " + c);
        }

        root.SetActive(true);
        Debug.Log("ENV_STADIUM_FIT size=" + b.size.x.ToString("F1") + "x" + b.size.y.ToString("F1") +
                  "x" + b.size.z.ToString("F1") + " scale=" + scale.ToString("F2") +
                  " renderers=" + rs.Length);
    }
}
