using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// The HUD's art. Every plate, panel and glyph on the screen is a designed PNG
// that ships in StreamingAssets/ui, and the type is a real face that ships in
// Resources/fonts, so nothing on screen is a shape the game invents at run time:
// the code only places and tints assets. Assets are authored at twice the size
// they are drawn at 720p, so they stay sharp on a 1080p phone.
//
// Loading is asynchronous because StreamingAssets lives inside the APK on
// Android. Input never waits for it: the hit rectangles are geometry, so the
// controls work from the first frame even if a texture is late.
public static class Ui
{
    public static Texture2D PanelScore, Card, PillDark, PillGreen, PillGold, PillRed;
    // The game's name, drawn rather than typeset: the one piece of type on the menus
    // that has to look made. Loaded with the rest of the art, so a missing file shows
    // up as UI_TEX_FAILED in the log instead of as a silent blank title.
    public static Texture2D Wordmark;
    // A still of the cage, behind every menu screen.
    public static Texture2D MenuBg;
    public static Texture2D PlateShoot, PlateDark, StickBase, StickCap;
    public static Texture2D IconBall, IconChev, IconBolt, IconTarget, IconPause, IconPlay, Dot;

    public static Font Bold, Medium;
    // Arabic is a separate font and a separate pipeline: Noto Kufi Arabic is the
    // face the approved design is set in, and every Arabic string goes through a
    // shaping pass before it reaches the label. See Ar().
    public static Font ArBold, ArRegular;

    public static bool Ready;

    // The palette. Every colour on the HUD comes from here, so there is one
    // place to check against the sheet and no stray pure white anywhere.
    public static readonly Color Gold = new Color(0.980f, 0.796f, 0.478f, 1f);   // #facb7a
    public static readonly Color Cream = new Color(0.996f, 0.973f, 0.729f, 1f);  // #fef8ba
    public static readonly Color Ink = new Color(0.031f, 0.031f, 0.075f, 1f);    // #080813
    public static readonly Color Cyan = new Color(0.365f, 0.733f, 0.867f, 1f);   // #5dbbdd

    public static Color GoldDim(float a)
    {
        return new Color(Gold.r, Gold.g, Gold.b, a);
    }

    // Transparent shadow room baked around each shape, as a fraction of the
    // shape's own size. Drawn rects are inflated by it so the visible disc
    // lands exactly on its hit circle.
    public const float PlatePad = 23f / 144f;
    public const float StickPad = 22f / 168f;
    public const float CapPad = 14f / 64f;

    // 9-slice borders and shadow room in texture pixels. Nine() takes the
    // visible rectangle, so these are what let the corner radius stay right at
    // any size instead of shrinking with the whole texture.
    public const float PanelScoreBorder = 44f, PanelScorePad = 24f;
    public const float CardBorder = 48f, CardPad = 20f;
    public const float PillBorder = 51f, PillPad = 18f;

    static int ok, failed;

    public static void Load(MonoBehaviour host)
    {
        Bold = Resources.Load<Font>("fonts/Rajdhani-Bold");
        ArBold = Resources.Load<Font>("fonts/NotoKufiArabic-Bold");
        ArRegular = Resources.Load<Font>("fonts/NotoKufiArabic-Regular");
        Debug.Log("UI_AR_FONT bold=" + (ArBold != null) + " regular=" + (ArRegular != null));
        Medium = Resources.Load<Font>("fonts/Rajdhani-Medium");
        if (Bold == null) Bold = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (Medium == null) Medium = Bold;
        Debug.Log("UI_FONT bold=" + (Bold != null) + " medium=" + (Medium != null));
        host.StartCoroutine(LoadAll());
    }

    static IEnumerator LoadAll()
    {
        yield return One("panel_score", delegate (Texture2D t) { PanelScore = t; });
        yield return One("card", delegate (Texture2D t) { Card = t; });
        yield return One("wordmark", delegate (Texture2D t) { Wordmark = t; });
        yield return One("menu_bg", delegate (Texture2D t) { MenuBg = t; });
        yield return One("pill_dark", delegate (Texture2D t) { PillDark = t; });
        yield return One("pill_green", delegate (Texture2D t) { PillGreen = t; });
        yield return One("pill_gold", delegate (Texture2D t) { PillGold = t; });
        yield return One("pill_red", delegate (Texture2D t) { PillRed = t; });
        yield return One("plate_shoot", delegate (Texture2D t) { PlateShoot = t; });
        yield return One("plate_dark", delegate (Texture2D t) { PlateDark = t; });
        yield return One("stick_base", delegate (Texture2D t) { StickBase = t; });
        yield return One("stick_cap", delegate (Texture2D t) { StickCap = t; });
        yield return One("icon_ball", delegate (Texture2D t) { IconBall = t; });
        yield return One("icon_chev", delegate (Texture2D t) { IconChev = t; });
        yield return One("icon_bolt", delegate (Texture2D t) { IconBolt = t; });
        yield return One("icon_target", delegate (Texture2D t) { IconTarget = t; });
        yield return One("icon_pause", delegate (Texture2D t) { IconPause = t; });
        yield return One("icon_play", delegate (Texture2D t) { IconPlay = t; });
        yield return One("dot", delegate (Texture2D t) { Dot = t; });
        Ready = failed == 0;
        Debug.Log("UI_TEX ok=" + ok + " failed=" + failed + " ready=" + Ready);
    }

    static IEnumerator One(string name, System.Action<Texture2D> done)
    {
        string url = Application.streamingAssetsPath + "/ui/" + name + ".png";
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                failed++;
                Debug.Log("UI_TEX_FAILED " + name + " " + req.error);
                yield break;
            }
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(req.downloadHandler.data))
            {
                failed++;
                Debug.Log("UI_TEX_DECODE_FAILED " + name);
                yield break;
            }
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            ok++;
            done(t);
        }
    }

    // ---------- drawing ----------

    // IMGUI draws code points in logical order with no contextual forms, so an
    // Arabic string arrives as disconnected letters reading left to right. This
    // turns it into Arabic Presentation Forms-B in visual order, which is what a
    // label can actually draw. Ligatures (lam-alef) and joining forms are part of
    // the mapping, so «الإعدادات» comes out as one joined word.
    public static string Ar(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        return ArabicSupport.ArabicFixer.Fix(raw, false, false);
    }

    public static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // Draws a rounded panel as a 9-slice, so the corners keep their radius
    // whatever size the panel is stretched to. visible is the rectangle the
    // panel should cover; border and pad are in texture pixels.
    public static void Nine(Texture2D t, Rect visible, float border, float pad)
    {
        if (t == null || visible.width <= 0f || visible.height <= 0f) return;
        // The rect that gets drawn includes the shadow room baked around the
        // panel; the visible panel is inset from it.
        float sx = visible.width / (t.width - 2f * pad);
        float sy = visible.height / (t.height - 2f * pad);
        Rect r = new Rect(visible.x - pad * sx, visible.y - pad * sy,
                          visible.width + 2f * pad * sx, visible.height + 2f * pad * sy);
        // Each slice keeps its share of the texture, so the slices always tile
        // exactly. A pill's straight middle is zero tall, and it has to stay
        // zero tall here too, or the two caps part and leave a seam.
        float bx = r.width * border / t.width;
        float by = r.height * border / t.height;
        float[] sx0 = { 0f, border, t.width - border };
        float[] sw = { border, t.width - 2f * border, border };
        float[] sy0 = { 0f, border, t.height - border };
        float[] sh = { border, t.height - 2f * border, border };
        // The middle slice is drawn one pixel wider and taller than its share,
        // so it runs under the edge slices instead of meeting them. Two rects
        // that abut exactly leave a one-pixel seam where the rasteriser rounds
        // them apart, and on a dark card a hairline of pitch through the middle
        // reads as a second panel.
        // One pixel of overlap at BOTH ends of the middle slice. Only the far end had
        // it, so every pill carried a one-pixel seam at its left cap boundary: the
        // rasteriser rounded the two abutting rects apart and the card showed through
        // as a hairline down the middle of the button. On the mode screen that read as
        // a scratch across three pills and the orange one.
        float[] dx = { r.x, r.x + bx - 1f, r.x + r.width - bx };
        float[] dw = { bx, r.width - 2f * bx + 2f, bx };
        float[] dy = { r.y, r.y + by - 1f, r.y + r.height - by };
        float[] dh = { by, r.height - 2f * by + 2f, by };
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                if (sw[i] <= 0f || sh[j] <= 0f || dw[i] <= 0f || dh[j] <= 0f) continue;
                // texture v runs up, screen y runs down
                GUI.DrawTextureWithTexCoords(
                    new Rect(dx[i], dy[j], dw[i], dh[j]), t,
                    new Rect(sx0[i] / t.width, (t.height - sy0[j] - sh[j]) / t.height,
                             sw[i] / t.width, sh[j] / t.height));
            }
        }
    }

    // A round plate: the texture carries its own shadow, so the drawn rect is
    // inflated by pad and the visible disc keeps the diameter asked for.
    public static void Disc(Texture2D t, Vector2 centre, float dia, float pad)
    {
        if (t == null) return;
        float full = dia * (1f + 2f * pad);
        GUI.DrawTexture(new Rect(centre.x - full * 0.5f, centre.y - full * 0.5f, full, full), t);
    }

    public static void Icon(Texture2D t, Vector2 centre, float size)
    {
        if (t == null) return;
        GUI.DrawTexture(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), t);
    }
}
