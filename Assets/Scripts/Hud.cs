using UnityEngine;

// On-screen controls, score, clock, start screen and pause screen, drawn with
// IMGUI so the trial needs no UI package. Touch hit-testing uses the same
// rectangles that are drawn, so the emulator and a real phone behave the same.
public class Hud : MonoBehaviour
{
    const int LeftBtn = 0;
    const int RightBtn = 1;
    const int JumpBtn = 2;
    const int KickBtn = 3;

    static Texture2D roundTex, shadowTex, triLeft, triRight, triUp, ballIcon, barTex, cardTex;
    static int builtForW, builtForH;
    static int roundW, roundH;

    bool kickHeld, jumpHeld;
    float goalFlash;

    public static Rect ButtonRect(int id, float w, float h)
    {
        float cx, cy, r;
        if (id == LeftBtn) { cx = 0.080f; cy = 0.840f; r = 0.105f; }
        else if (id == RightBtn) { cx = 0.210f; cy = 0.840f; r = 0.105f; }
        else if (id == JumpBtn) { cx = 0.700f; cy = 0.860f; r = 0.095f; }
        else { cx = 0.870f; cy = 0.840f; r = 0.125f; }
        float px = cx * w;
        float py = cy * h;
        float rad = r * h;
        return new Rect(px - rad, py - rad, rad * 2f, rad * 2f);
    }

    static Rect PauseRect(float w, float h)
    {
        float s = h * 0.085f;
        return new Rect(w - s - h * 0.03f, h * 0.035f, s, s);
    }

    static Rect ResumeRect(float w, float h)
    {
        return new Rect(w * 0.5f - h * 0.22f, h * 0.52f, h * 0.44f, h * 0.11f);
    }

    static Rect RestartRect(float w, float h)
    {
        return new Rect(w * 0.5f - h * 0.22f, h * 0.66f, h * 0.44f, h * 0.11f);
    }

    static int HitTest(Vector2 p)
    {
        float w = Screen.width;
        float h = Screen.height;
        for (int id = 0; id < 4; id++)
        {
            Rect r = ButtonRect(id, w, h);
            float pad = r.width * 0.16f;
            Rect hit = new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
            if (hit.Contains(p)) return id;
        }
        return -1;
    }

    void Update()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;

        float w = Screen.width;
        float h = Screen.height;
        bool down = false;
        Vector2 pos = Vector2.zero;
        bool left = false, right = false, kickDown = false, jumpDown = false;

        int n = Input.touchCount;
        if (n > 0)
        {
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y);
                if (t.phase == TouchPhase.Began) { down = true; pos = p; }
                if (!g.started || g.paused) continue;
                int id = HitTest(p);
                if (id == LeftBtn) left = true;
                else if (id == RightBtn) right = true;
                else if (id == JumpBtn && t.phase == TouchPhase.Began) jumpDown = true;
                else if (id == KickBtn && t.phase == TouchPhase.Began) kickDown = true;
            }
        }
        else
        {
            if (Input.GetMouseButtonDown(0)) { down = true; pos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y); }
            if (Input.GetMouseButton(0) && g.started && !g.paused)
            {
                Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                int id = HitTest(p);
                if (id == LeftBtn) left = true;
                else if (id == RightBtn) right = true;
                else if (id == JumpBtn && Input.GetMouseButtonDown(0)) jumpDown = true;
                else if (id == KickBtn && Input.GetMouseButtonDown(0)) kickDown = true;
            }
        }

        if (!g.started)
        {
            Controls.Left = false;
            Controls.Right = false;
            if (down) g.StartMatch();
            return;
        }

        if (g.paused)
        {
            Controls.Left = false;
            Controls.Right = false;
            if (down && ResumeRect(w, h).Contains(pos)) g.SetPaused(false);
            else if (down && RestartRect(w, h).Contains(pos)) { g.SetPaused(false); g.StartMatch(); }
            return;
        }

        if (down && PauseRect(w, h).Contains(pos))
        {
            g.SetPaused(true);
            Controls.Left = false;
            Controls.Right = false;
            return;
        }

        Controls.Left = left;
        Controls.Right = right;
        if (jumpDown)
        {
            Controls.JumpQueued = true;
            Debug.Log("TOUCH_BUTTON id=jump screen=" + Screen.width + "x" + Screen.height);
        }
        if (kickDown)
        {
            Controls.KickQueued = true;
            Debug.Log("TOUCH_BUTTON id=kick screen=" + Screen.width + "x" + Screen.height);
        }
        kickHeld = kickDown;
        jumpHeld = jumpDown;
    }

    // ---------- textures ----------

    static Texture2D RoundedRect(int w, int h, int radius, Color fill, Color border)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = 0f, dy = 0f;
                if (x < radius) dx = radius - x - 0.5f;
                else if (x > w - radius - 1) dx = x - (w - radius - 1) + 0.5f;
                if (y < radius) dy = radius - y - 0.5f;
                else if (y > h - radius - 1) dy = y - (h - radius - 1) + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = radius - 0.5f;
                Color c;
                if (d > edge) c = new Color(0, 0, 0, 0);
                else if (d > edge - 3f) c = border;
                else c = fill;
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D Triangle(int size, int dir)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1);
                float v = y / (float)(size - 1);
                bool inside;
                if (dir == 0) inside = u > 0.18f && u < 0.82f && Mathf.Abs(v - 0.5f) < (0.82f - u) * 0.62f;
                else if (dir == 1) inside = u > 0.18f && u < 0.82f && Mathf.Abs(v - 0.5f) < (u - 0.18f) * 0.62f;
                else inside = v > 0.18f && v < 0.82f && Mathf.Abs(u - 0.5f) < (0.82f - v) * 0.62f;
                t.SetPixel(x, y, inside ? Color.white : new Color(1, 1, 1, 0));
            }
        }
        t.Apply();
        return t;
    }

    // A drawn football: white disc, dark rim, five patches and a centre spot.
    static Texture2D BallIcon(int size)
    {
        size = Mathf.Clamp(size, 24, 160);
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float r = size * 0.47f;
        Vector2[] spots = new Vector2[6];
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.PI * 2f * i / 5f - Mathf.PI * 0.5f;
            spots[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.60f;
        }
        spots[5] = c;
        float spotR = r * 0.19f;
        Color ink = new Color(0.09f, 0.12f, 0.17f, 1f);
        Color paper = new Color(0.98f, 0.98f, 0.96f, 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(p, c);
                if (d > r) { t.SetPixel(x, y, new Color(1f, 1f, 1f, 0f)); continue; }
                Color col = paper;
                if (d > r - size * 0.055f) col = ink;
                else
                {
                    for (int k = 0; k < spots.Length; k++)
                    {
                        if (Vector2.Distance(p, spots[k]) < spotR) { col = ink; break; }
                    }
                }
                t.SetPixel(x, y, col);
            }
        }
        t.Apply();
        return t;
    }

    static void EnsureTextures(int btnW, int btnH)
    {
        if (roundTex != null && builtForW == Screen.width && builtForH == Screen.height) return;
        builtForW = Screen.width;
        builtForH = Screen.height;
        roundW = Mathf.Max(48, btnW);
        roundH = Mathf.Max(48, btnH);
        int radius = Mathf.RoundToInt(roundH * 0.30f);
        roundTex = RoundedRect(roundW, roundH, radius, new Color(0.13f, 0.17f, 0.24f, 0.92f), new Color(0.55f, 0.62f, 0.72f, 0.95f));
        shadowTex = RoundedRect(roundW, roundH, radius, new Color(0f, 0f, 0f, 0.35f), new Color(0f, 0f, 0f, 0.35f));
        int ts = Mathf.RoundToInt(roundH * 0.5f);
        triLeft = Triangle(ts, 1);
        triRight = Triangle(ts, 0);
        triUp = Triangle(ts, 2);
        ballIcon = BallIcon(Mathf.RoundToInt(roundH * 0.62f));
        barTex = RoundedRect(8, 8, 3, Color.white, Color.white);
        cardTex = RoundedRect(160, 160, 26, Color.white, Color.white);
    }

    // ---------- drawing ----------

    void OnGUI()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;

        float w = Screen.width;
        float h = Screen.height;
        Rect leftRect = ButtonRect(LeftBtn, w, h);
        EnsureTextures(Mathf.RoundToInt(leftRect.width), Mathf.RoundToInt(leftRect.height));

        int big = Mathf.RoundToInt(h * 0.062f);
        int mid = Mathf.RoundToInt(h * 0.042f);
        int small = Mathf.RoundToInt(h * 0.030f);

        if (!g.started)
        {
            DrawStartScreen(g, w, h);
            return;
        }

        DrawScoreAndClock(g, w, h, big, mid);

        // controls
        DrawButton(LeftBtn, triLeft, "", false, w, h);
        DrawButton(RightBtn, triRight, "", false, w, h);
        DrawButton(JumpBtn, triUp, "JUMP", jumpHeld, w, h);
        DrawButton(KickBtn, ballIcon, "KICK", kickHeld, w, h);

        // pause button
        Rect pr = PauseRect(w, h);
        DrawCard(pr, new Color(0.11f, 0.15f, 0.22f, 0.88f));
        float barW = pr.width * 0.16f;
        float barH = pr.height * 0.42f;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(pr.x + pr.width * 0.30f, pr.y + pr.height * 0.29f, barW, barH), barTex);
        GUI.DrawTexture(new Rect(pr.x + pr.width * 0.54f, pr.y + pr.height * 0.29f, barW, barH), barTex);
        GUI.color = Color.white;

        if (g.paused)
        {
            DrawPauseScreen(w, h);
            return;
        }

        if (g.phase == "goal")
        {
            goalFlash += Time.unscaledDeltaTime * 6f;
            float s = Mathf.Min(1f, 0.6f + Mathf.Sin(goalFlash) * 0.06f);
            GUIStyle goal = new GUIStyle(GUI.skin.label);
            goal.alignment = TextAnchor.MiddleCenter;
            goal.fontSize = Mathf.RoundToInt(h * 0.13f * s);
            goal.fontStyle = FontStyle.Bold;
            goal.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(4f, h * 0.34f + 4f, w, h * 0.22f), "GOAL!", goal);
            goal.normal.textColor = new Color(1f, 0.88f, 0.22f);
            GUI.Label(new Rect(0f, h * 0.34f, w, h * 0.22f), "GOAL!", goal);
        }
        else if (g.phase == "fulltime")
        {
            DrawFullTime(g, w, h);
        }
    }

    void DrawScoreAndClock(GameBootstrap g, float w, float h, int big, int mid)
    {
        GUIStyle score = new GUIStyle(GUI.skin.label);
        score.alignment = TextAnchor.MiddleCenter;
        score.fontSize = big;
        score.fontStyle = FontStyle.Bold;
        string line = "YOU " + g.playerScore + "  -  " + g.opponentScore + "  CPU";
        score.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(2f, h * 0.018f + 2f, w, h * 0.1f), line, score);
        score.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, h * 0.018f, w, h * 0.1f), line, score);

        GUIStyle clock = new GUIStyle(GUI.skin.label);
        clock.alignment = TextAnchor.MiddleLeft;
        clock.fontSize = mid;
        clock.fontStyle = FontStyle.Bold;
        int total = Mathf.Max(0, Mathf.CeilToInt(g.timeLeft));
        string tm = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        clock.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(h * 0.03f + 2f, h * 0.03f + 2f, h * 0.4f, h * 0.08f), tm, clock);
        clock.normal.textColor = Color.white;
        GUI.Label(new Rect(h * 0.03f, h * 0.03f, h * 0.4f, h * 0.08f), tm, clock);
    }

    void DrawStartScreen(GameBootstrap g, float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.58f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        Rect card = new Rect(w * 0.24f, h * 0.10f, w * 0.52f, h * 0.70f);
        DrawCard(card, new Color(0.04f, 0.07f, 0.12f, 0.92f));

        Label(new Rect(0f, h * 0.15f, w, h * 0.20f), "CAGE 3v3", h * 0.140f, new Color(1f, 0.86f, 0.20f), true);
        Label(new Rect(0f, h * 0.37f, w, h * 0.08f), "street football in a cage", h * 0.038f, new Color(0.80f, 0.86f, 0.96f), false);

        float pulse = 0.88f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.12f;
        Label(new Rect(0f, h * 0.46f, w, h * 0.10f), "TAP TO PLAY", h * 0.066f, new Color(1f, 1f, 1f, pulse), true);

        GUI.color = new Color(1f, 1f, 1f, 0.12f);
        GUI.DrawTexture(new Rect(w * 0.30f, h * 0.595f, w * 0.40f, 2f), barTex);
        GUI.color = Color.white;

        DrawHintRow(w, h, h * 0.655f);
        Label(new Rect(0f, h * 0.725f, w, h * 0.06f), "first to the ball wins the cage", h * 0.027f, new Color(0.60f, 0.68f, 0.80f), false);
    }

    void DrawPauseScreen(float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.66f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        Rect card = new Rect(w * 0.28f, h * 0.14f, w * 0.44f, h * 0.70f);
        DrawCard(card, new Color(0.04f, 0.07f, 0.12f, 0.94f));

        Label(new Rect(0f, h * 0.20f, w, h * 0.14f), "PAUSED", h * 0.090f, Color.white, true);
        GameBootstrap g = GameBootstrap.I;
        if (g != null)
            Label(new Rect(0f, h * 0.35f, w, h * 0.08f), "YOU " + g.playerScore + " - " + g.opponentScore + " CPU",
                  h * 0.042f, new Color(0.80f, 0.86f, 0.96f), true);

        DrawMenuButton(ResumeRect(w, h), "RESUME", true);
        DrawMenuButton(RestartRect(w, h), "RESTART", false);
    }

    void DrawFullTime(GameBootstrap g, float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.66f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        Rect card = new Rect(w * 0.24f, h * 0.12f, w * 0.52f, h * 0.74f);
        DrawCard(card, new Color(0.04f, 0.07f, 0.12f, 0.94f));

        Label(new Rect(0f, h * 0.18f, w, h * 0.12f), "FULL TIME", h * 0.080f, new Color(1f, 0.86f, 0.20f), true);
        Label(new Rect(0f, h * 0.33f, w, h * 0.12f), "YOU " + g.playerScore + " - " + g.opponentScore + " CPU",
              h * 0.062f, Color.white, true);
        DrawMenuButton(RestartRect(w, h), "PLAY AGAIN", true);
    }

    void Label(Rect r, string text, float size, Color color, bool bold)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(size);
        st.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
        st.normal.textColor = color;
        GUI.Label(r, text, st);
    }

    // The controls hint is the first thing read on the title screen, so it uses
    // the same plates the game draws instead of punctuation: two arrows for MOVE,
    // the jump plate, the ball plate.
    void DrawHintRow(float w, float h, float cy)
    {
        float isz = h * 0.046f;
        float tight = h * 0.004f;
        float gap = h * 0.012f;
        float between = h * 0.034f;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleLeft;
        st.fontSize = Mathf.RoundToInt(h * 0.031f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(0.88f, 0.92f, 0.97f);

        string[] labels = { "MOVE", "JUMP", "KICK" };
        float[] icons = { 2f, 1f, 1f };
        float total = 0f;
        for (int i = 0; i < 3; i++)
        {
            total += icons[i] * isz + (icons[i] - 1f) * tight + gap;
            total += st.CalcSize(new GUIContent(labels[i])).x;
            if (i < 2) total += between;
        }

        float x = (w - total) * 0.5f;
        float y = cy - isz * 0.5f;
        for (int i = 0; i < 3; i++)
        {
            GUI.color = Color.white;
            if (i == 0)
            {
                GUI.DrawTexture(new Rect(x, y, isz, isz), triLeft);
                x += isz + tight;
                GUI.DrawTexture(new Rect(x, y, isz, isz), triRight);
                x += isz;
            }
            else if (i == 1)
            {
                GUI.DrawTexture(new Rect(x, y, isz, isz), triUp);
                x += isz;
            }
            else
            {
                GUI.DrawTexture(new Rect(x, y, isz, isz), ballIcon);
                x += isz;
            }
            x += gap;
            float tw = st.CalcSize(new GUIContent(labels[i])).x;
            GUI.Label(new Rect(x, cy - h * 0.032f, tw + 6f, h * 0.064f), labels[i], st);
            x += tw + between;
        }
        GUI.color = Color.white;
    }

    void DrawCard(Rect r, Color fill)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(r.x + 3f, r.y + 6f, r.width, r.height), cardTex);
        GUI.color = fill;
        GUI.DrawTexture(r, cardTex);
        GUI.color = new Color(1f, 1f, 1f, 0.14f);
        GUI.DrawTexture(new Rect(r.x + r.width * 0.06f, r.y + 2f, r.width * 0.88f, 2f), barTex);
        GUI.color = Color.white;
    }

    void DrawMenuButton(Rect r, string label, bool primary)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.40f);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 5f, r.width, r.height), cardTex);
        GUI.color = primary ? new Color(0.18f, 0.66f, 0.36f, 0.98f) : new Color(0.16f, 0.21f, 0.30f, 0.98f);
        GUI.DrawTexture(r, cardTex);
        GUI.color = new Color(1f, 1f, 1f, primary ? 0.35f : 0.20f);
        GUI.DrawTexture(new Rect(r.x + r.width * 0.08f, r.y + 2f, r.width * 0.84f, 2f), barTex);
        GUI.color = Color.white;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(r.height * 0.40f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.45f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), label, st);
        st.normal.textColor = Color.white;
        GUI.Label(r, label, st);
    }

    void DrawButton(int id, Texture2D icon, string label, bool active, float w, float h)
    {
        Rect r = ButtonRect(id, w, h);
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 5f, r.width, r.height), roundTex);
        GUI.color = active ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(1f, 1f, 1f, 0.9f);
        Rect body = active ? new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f) : r;
        GUI.DrawTexture(body, roundTex);
        GUI.color = Color.white;

        if (icon != null)
        {
            float iw = r.width * (id == KickBtn ? 0.56f : 0.44f);
            float ih = iw;
            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(r.x + (r.width - iw) * 0.5f, r.y + (r.height - ih) * 0.42f, iw, ih), icon);
            GUI.color = Color.white;
        }

        if (!string.IsNullOrEmpty(label))
        {
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = Mathf.RoundToInt(h * 0.026f);
            st.fontStyle = FontStyle.Bold;
            st.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            GUI.Label(new Rect(r.x, r.y + r.height * 0.72f, r.width, r.height * 0.26f), label, st);
        }
    }
}
