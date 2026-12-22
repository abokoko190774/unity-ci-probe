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

    static Texture2D roundTex, shadowTex, triLeft, triRight, triUp, ballIcon, barTex;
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
        triLeft = Triangle(ts, 0);
        triRight = Triangle(ts, 1);
        triUp = Triangle(ts, 2);
        ballIcon = GameBootstrap.BallTexture;
        barTex = RoundedRect(8, 8, 3, Color.white, Color.white);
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

        DrawScoreAndClock(g, w, h, big, mid);

        if (!g.started)
        {
            DrawStartScreen(g, w, h);
            return;
        }

        // controls
        DrawButton(LeftBtn, triLeft, "", false, w, h);
        DrawButton(RightBtn, triRight, "", false, w, h);
        DrawButton(JumpBtn, triUp, "JUMP", jumpHeld, w, h);
        DrawButton(KickBtn, ballIcon, "KICK", kickHeld, w, h);

        // pause button
        Rect pr = PauseRect(w, h);
        DrawPanel(pr, new Color(0.13f, 0.17f, 0.24f, 0.85f), new Color(0.55f, 0.62f, 0.72f, 0.9f));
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
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.72f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontSize = Mathf.RoundToInt(h * 0.15f);
        title.fontStyle = FontStyle.Bold;
        title.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(4f, h * 0.16f + 4f, w, h * 0.2f), "CAGE 3v3", title);
        title.normal.textColor = new Color(1f, 0.86f, 0.20f);
        GUI.Label(new Rect(0f, h * 0.16f, w, h * 0.2f), "CAGE 3v3", title);

        GUIStyle sub = new GUIStyle(GUI.skin.label);
        sub.alignment = TextAnchor.MiddleCenter;
        sub.fontSize = Mathf.RoundToInt(h * 0.042f);
        sub.normal.textColor = new Color(0.85f, 0.9f, 1f);
        GUI.Label(new Rect(0f, h * 0.36f, w, h * 0.08f), "street football in a cage", sub);

        GUIStyle tap = new GUIStyle(GUI.skin.label);
        tap.alignment = TextAnchor.MiddleCenter;
        tap.fontSize = Mathf.RoundToInt(h * 0.06f);
        tap.fontStyle = FontStyle.Bold;
        tap.normal.textColor = Color.white;
        float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.25f;
        tap.normal.textColor = new Color(1f, 1f, 1f, pulse);
        GUI.Label(new Rect(0f, h * 0.52f, w, h * 0.1f), "TAP TO PLAY", tap);

        GUIStyle legend = new GUIStyle(GUI.skin.label);
        legend.alignment = TextAnchor.MiddleCenter;
        legend.fontSize = Mathf.RoundToInt(h * 0.032f);
        legend.normal.textColor = new Color(0.75f, 0.8f, 0.9f);
        GUI.Label(new Rect(0f, h * 0.70f, w, h * 0.1f), "<  >   move        JUMP   jump        KICK   shoot", legend);
        GUI.Label(new Rect(0f, h * 0.76f, w, h * 0.1f), "first to the ball wins the cage", legend);
    }

    void DrawPauseScreen(float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.78f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontSize = Mathf.RoundToInt(h * 0.09f);
        title.fontStyle = FontStyle.Bold;
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, h * 0.34f, w, h * 0.14f), "PAUSED", title);

        DrawMenuButton(ResumeRect(w, h), "RESUME");
        DrawMenuButton(RestartRect(w, h), "RESTART");
    }

    void DrawFullTime(GameBootstrap g, float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.7f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        GUIStyle t = new GUIStyle(GUI.skin.label);
        t.alignment = TextAnchor.MiddleCenter;
        t.fontSize = Mathf.RoundToInt(h * 0.085f);
        t.fontStyle = FontStyle.Bold;
        t.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, h * 0.30f, w, h * 0.12f), "FULL TIME", t);
        GUI.Label(new Rect(0f, h * 0.42f, w, h * 0.12f), "YOU " + g.playerScore + " - " + g.opponentScore + " CPU", t);
        DrawMenuButton(RestartRect(w, h), "PLAY AGAIN");
    }

    void DrawMenuButton(Rect r, string label)
    {
        DrawPanel(r, new Color(0.16f, 0.55f, 0.30f, 0.95f), new Color(0.65f, 0.95f, 0.75f, 0.95f));
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(r.height * 0.42f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = Color.white;
        GUI.Label(r, label, st);
    }

    void DrawPanel(Rect r, Color fill, Color border)
    {
        // simple three-part panel: shadow, body, border line
        GUI.color = new Color(0f, 0f, 0f, 0.30f);
        GUI.DrawTexture(new Rect(r.x, r.y + 4f, r.width, r.height), barTex);
        GUI.color = fill;
        GUI.DrawTexture(r, barTex);
        GUI.color = border;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), barTex);
        GUI.DrawTexture(new Rect(r.x, r.y + r.height - 2f, r.width, 2f), barTex);
        GUI.DrawTexture(new Rect(r.x, r.y, 2f, r.height), barTex);
        GUI.DrawTexture(new Rect(r.x + r.width - 2f, r.y, 2f, r.height), barTex);
        GUI.color = Color.white;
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
