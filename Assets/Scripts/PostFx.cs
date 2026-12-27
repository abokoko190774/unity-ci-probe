using UnityEngine;

// One post pass on the gameplay camera, built-in pipeline. Bloom, tonemap,
// vignette and a split tone in a single full-screen blit, because the target is a
// mid-range phone and a second and third buffer is where that budget goes.
//
// The HUD is drawn with IMGUI, which happens after the cameras have rendered, so
// it is not in this frame and cannot be smeared by the bloom or darkened by the
// vignette. That is the reason there is no second overlay camera.
public class PostFx : MonoBehaviour
{
    Material mat;
    bool failed;

    public static PostFx Attach(Camera cam)
    {
        if (cam == null) return null;
        PostFx fx = cam.GetComponent<PostFx>();
        if (fx == null) fx = cam.gameObject.AddComponent<PostFx>();
        return fx;
    }

    void OnEnable()
    {
        Shader sh = Resources.Load<Shader>("shaders/postfx");
        if (sh == null || !sh.isSupported)
        {
            failed = true;
            Debug.Log("POST_FX_MISSING shader=" + (sh == null ? "notfound" : "unsupported"));
            return;
        }
        mat = new Material(sh);
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.SetFloat("_Bloom", 0.85f);
        mat.SetFloat("_Threshold", 0.72f);
        mat.SetFloat("_Vignette", 1.15f);
        mat.SetFloat("_Exposure", 1.08f);
        mat.SetColor("_ShadowTint", new Color(0.78f, 0.86f, 1.00f, 1f));
        mat.SetColor("_HighlightTint", new Color(1.00f, 0.93f, 0.80f, 1f));
        Debug.Log("POST_FX bloom=" + mat.GetFloat("_Bloom").ToString("F2") +
                  " threshold=" + mat.GetFloat("_Threshold").ToString("F2") +
                  " vignette=" + mat.GetFloat("_Vignette").ToString("F2") +
                  " exposure=" + mat.GetFloat("_Exposure").ToString("F2") +
                  " passes=1");
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (failed || mat == null)
        {
            Graphics.Blit(src, dst);
            return;
        }
        Graphics.Blit(src, dst, mat);
    }

    void OnDisable()
    {
        if (mat != null) Destroy(mat);
    }
}
