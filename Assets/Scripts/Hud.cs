using UnityEngine;

// On-screen controls, score, clock, start screen and pause screen, drawn with
// IMGUI so the trial needs no UI package. Touch hit-testing uses the same
// rectangles that are drawn, so the emulator and a real phone behave the same.
//
// The controls are a floating joystick in the bottom left and three action
// plates on the right: PASS, SHOOT, SKILL.
public class Hud : MonoBehaviour
{
    const int PassBtn = 0;
    const int ShootBtn = 1;
    const int SkillBtn = 2;
    const int PressBtn = 3;

    static Texture2D roundTex, shadowTex, triLeft, triRight, triUp, ballIcon, barTex, cardTex;
    static Texture2D discTex, boltTex, chevTex;
    static int builtForW, builtForH;
    static int roundW, roundH;

    // joystick state
    bool joyActive;
    int joyFinger = -1;
    Vector2 joyBase, joyKnob;
    float joyRadius;

    float passFlash, shootFlash, skillFlash, pressFlash;
    float goalFlash;

    // ---------- layout ----------

    static Rect JoyZone(float w, float h)
    {
        return new Rect(w * 0.02f, h * 0.56f, w * 0.34f, h * 0.42f);
    }

    static Vector2 JoyHome(float w, float h)
    {
        return new Vector2(w * 0.155f, h * 0.775f);
    }

    static float JoyMax(float h) { return h * 0.095f; }
    static float JoyBaseRadius(float h) { return h * 0.115f; }
    static float JoyKnobRadius(float h) { return h * 0.050f; }

    static Rect Plate(float cx, float cy, float r, float w, float h)
    {
        float px = cx * w;
        float py = cy * h;
        float rad = r * h;
        return new Rect(px - rad, py - rad, rad * 2f, rad * 2f);
    }

    public static Rect PassRect(float w, float h) { return Plate(0.750f, 0.665f, 0.090f, w, h); }
    public static Rect ShootRect(float w, float h) { return Plate(0.885f, 0.800f, 0.120f, w, h); }
    public static Rect SkillRect(float w, float h) { return Plate(0.752f, 0.868f, 0.090f, w, h); }
    public static Rect PressRect(float w, float h) { return Plate(0.626f, 0.760f, 0.085f, w, h); }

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

    static int PlateAt(Vector2 p, float w, float h)
    {
        Rect[] rs = { PassRect(w, h), ShootRect(w, h), SkillRect(w, h), PressRect(w, h) };
        for (int i = 0; i < rs.Length; i++)
        {
            float pad = rs[i].width * 0.14f;
            Rect hit = new Rect(rs[i].x - pad, rs[i].y - pad, rs[i].width + pad * 2f, rs[i].height + pad * 2f);
            if (hit.Contains(p)) return i;
        }
        return -1;
    }

    // ---------- input ----------

    void Update()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;
        if (Robot.I != null && Robot.I.active) return;

        float w = Screen.width;
        float h = Screen.height;
        bool down = false;
        Vector2 pos = Vector2.zero;

        passFlash = Mathf.Max(0f, passFlash - Time.unscaledDeltaTime);
        shootFlash = Mathf.Max(0f, shootFlash - Time.unscaledDeltaTime);
        skillFlash = Mathf.Max(0f, skillFlash - Time.unscaledDeltaTime);
        pressFlash = Mathf.Max(0f, pressFlash - Time.unscaledDeltaTime);

        int n = Input.touchCount;
        if (n > 0)
        {
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y);
                if (t.phase == TouchPhase.Began) { down = true; pos = p; }
                if (!g.started || g.paused) continue;
                JoyTouch(t.fingerId, t.phase, p, w, h);
                // A plate press must work with a second finger while the thumb is
                // still on the joystick, so this only excludes the joystick's zone.
                if (t.phase == TouchPhase.Began && !JoyZone(w, h).Contains(p))
                {
                    int id = PlateAt(p, w, h);
                    if (id == PassBtn) { Controls.PassQueued = true; passFlash = 0.12f; }
                    else if (id == ShootBtn) { Controls.ShootQueued = true; shootFlash = 0.12f; }
                    else if (id == SkillBtn) { Controls.SkillQueued = true; skillFlash = 0.12f; }
                    else if (id == PressBtn) { Controls.PressQueued = true; pressFlash = 0.12f; }
                }
            }
        }
        else
        {
            if (Input.GetMouseButtonDown(0)) { down = true; pos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y); }
            if (g.started && !g.paused)
            {
                Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (Input.GetMouseButtonDown(0)) JoyTouch(0, TouchPhase.Began, p, w, h);
                else if (Input.GetMouseButton(0)) JoyTouch(0, TouchPhase.Moved, p, w, h);
                else JoyTouch(0, TouchPhase.Ended, p, w, h);
                if (Input.GetMouseButtonDown(0) && !JoyZone(w, h).Contains(p))
                {
                    int id = PlateAt(p, w, h);
                    if (id == PassBtn) { Controls.PassQueued = true; passFlash = 0.12f; }
                    else if (id == ShootBtn) { Controls.ShootQueued = true; shootFlash = 0.12f; }
                    else if (id == SkillBtn) { Controls.SkillQueued = true; skillFlash = 0.12f; }
                    else if (id == PressBtn) { Controls.PressQueued = true; pressFlash = 0.12f; }
                }
            }
        }

        if (!g.started)
        {
            Controls.Joy = Vector2.zero;
            if (down) g.StartMatch();
            return;
        }

        if (g.paused)
        {
            Controls.Joy = Vector2.zero;
            if (down && ResumeRect(w, h).Contains(pos)) g.SetPaused(false);
            else if (down && RestartRect(w, h).Contains(pos)) { g.SetPaused(false); g.StartMatch(); }
            return;
        }

        if (down && PauseRect(w, h).Contains(pos))
        {
            g.SetPaused(true);
            Controls.Joy = Vector2.zero;
            return;
        }
    }

    // The joystick floats: it takes the thumb wherever the thumb lands inside its
    // zone, follows it while held, and snaps back to its home when released.
    void JoyTouch(int finger, TouchPhase phase, Vector2 p, float w, float h)
    {
        if (phase == TouchPhase.Began)
        {
            if (joyActive) return;
            if (!JoyZone(w, h).Contains(p)) return;
            joyActive = true;
            joyFinger = finger;
            joyBase = p;
            joyKnob = p;
            joyRadius = JoyMax(h);
            Controls.Joy = Vector2.zero;
            return;
        }

        if (!joyActive || finger != joyFinger) return;

        if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
        {
            joyActive = false;
            joyFinger = -1;
            Controls.Joy = Vector2.zero;
            return;
        }

        Vector2 d = p - joyBase;
        if (d.magnitude > joyRadius) d = d.normalized * joyRadius;
        joyKnob = joyBase + d;
        Vector2 v = d / joyRadius;
        // screen y grows downward, the pitch's forward is +z
        Controls.Joy = new Vector2(v.x, -v.y);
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

    // Two forward chevrons: the pass plate.
    static Texture2D Chevrons(int size)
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
                bool inside = false;
                for (int k = 0; k < 2; k++)
                {
                    float x0 = 0.14f + k * 0.34f;
                    float wdt = 0.30f;
                    float dx = u - x0;
                    if (dx < 0f || dx > wdt) continue;
                    float arm = dx / wdt;
                    float up = 0.5f - arm * 0.30f;
                    float dn = 0.5f + arm * 0.30f;
                    if (Mathf.Abs(v - up) < 0.085f || Mathf.Abs(v - dn) < 0.085f) inside = true;
                }
                t.SetPixel(x, y, inside ? Color.white : new Color(1, 1, 1, 0));
            }
        }
        t.Apply();
        return t;
    }

    // A lightning bolt: the skill plate.
    static Texture2D Bolt(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Vector2[] poly =
        {
            new Vector2(0.60f, 0.05f), new Vector2(0.20f, 0.56f), new Vector2(0.44f, 0.56f),
            new Vector2(0.34f, 0.95f), new Vector2(0.80f, 0.42f), new Vector2(0.54f, 0.42f),
            new Vector2(0.68f, 0.05f)
        };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x / (float)(size - 1), y / (float)(size - 1));
                bool inside = false;
                int j = poly.Length - 1;
                for (int i = 0; i < poly.Length; i++)
                {
                    if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                        p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                        inside = !inside;
                    j = i;
                }
                t.SetPixel(x, y, inside ? Color.white : new Color(1, 1, 1, 0));
            }
        }
        t.Apply();
        return t;
    }

    // Solid disc with a soft edge, used for the joystick and the hint row.
    static Texture2D Disc(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float c = (size - 1) * 0.5f;
        float r = size * 0.48f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01((r - d) / 1.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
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
        discTex = Disc(Mathf.RoundToInt(roundH * 0.9f));
        chevTex = Chevrons(Mathf.RoundToInt(roundH * 0.52f));
        boltTex = Bolt(Mathf.RoundToInt(roundH * 0.52f));
    }

    // ---------- drawing ----------

    void OnGUI()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;

        float w = Screen.width;
        float h = Screen.height;
        Rect shootRect = ShootRect(w, h);
        EnsureTextures(Mathf.RoundToInt(shootRect.width), Mathf.RoundToInt(shootRect.height));

        int big = Mathf.RoundToInt(h * 0.062f);
        int mid = Mathf.RoundToInt(h * 0.042f);

        if (!g.started)
        {
            DrawStartScreen(g, w, h);
            return;
        }

        DrawScoreAndClock(g, w, h, big, mid);
        DrawMinimap(g, w, h);
        DrawContextHint(g, w, h);

        DrawJoystick(w, h);
        DrawPlate(PassRect(w, h), chevTex, "PASS", passFlash > 0f, 0.60f);
        DrawPlate(ShootRect(w, h), ballIcon, "SHOOT", shootFlash > 0f, 1.00f);
        DrawPlate(SkillRect(w, h), boltTex, "SKILL", skillFlash > 0f, 0.86f);
        DrawPlate(PressRect(w, h), discTex, "PRESS", pressFlash > 0f, 0.55f);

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


    // A small top-down map of the cage: your men, theirs, and the ball. Reads at
    // a glance which way the play is going, which a score line cannot.
    void DrawMinimap(GameBootstrap g, float w, float h)
    {
        if (g.ball == null) return;
        float mapW = h * 0.215f;
        float mapH = mapW * (GameBootstrap.FieldHalfWidth / GameBootstrap.FieldHalfLength);
        Rect box = new Rect(w * 0.022f, h * 0.022f, mapW, mapH);
        Rect pad = new Rect(box.x - h * 0.012f, box.y - h * 0.012f, box.width + h * 0.024f, box.height + h * 0.024f);

        GUI.color = new Color(0f, 0f, 0f, 0.40f);
        GUI.DrawTexture(new Rect(pad.x + 2f, pad.y + 4f, pad.width, pad.height), cardTex);
        GUI.color = new Color(0.05f, 0.07f, 0.11f, 0.80f);
        GUI.DrawTexture(pad, cardTex);
        GUI.color = new Color(0.55f, 0.62f, 0.72f, 0.35f);
        GUI.DrawTexture(new Rect(box.x, box.y, box.width, 1.5f), barTex);
        GUI.DrawTexture(new Rect(box.x, box.y + box.height - 1.5f, box.width, 1.5f), barTex);
        GUI.DrawTexture(new Rect(box.x, box.y, 1.5f, box.height), barTex);
        GUI.DrawTexture(new Rect(box.x + box.width - 1.5f, box.y, 1.5f, box.height), barTex);
        GUI.color = new Color(1f, 1f, 1f, 0.10f);
        GUI.DrawTexture(new Rect(box.x + box.width * 0.5f - 0.75f, box.y, 1.5f, box.height), barTex);
        GUI.color = Color.white;

        float dot = h * 0.014f;
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] team = t == 0 ? g.home : g.away;
            for (int i = 0; i < team.Length; i++)
            {
                PlayerController p = team[i];
                if (p == null) continue;
                Vector2 m = MapPoint(p.transform.position, box);
                GUI.color = t == 0 ? new Color(0.95f, 0.30f, 0.32f, 1f) : new Color(0.35f, 0.60f, 1f, 1f);
                GUI.DrawTexture(new Rect(m.x - dot * 0.5f, m.y - dot * 0.5f, dot, dot), discTex);
            }
        }
        if (g.active != null)
        {
            Vector2 m = MapPoint(g.active.transform.position, box);
            GUI.color = new Color(1f, 0.90f, 0.20f, 1f);
            GUI.DrawTexture(new Rect(m.x - dot * 0.9f, m.y - dot * 0.9f, dot * 1.8f, dot * 1.8f), discTex);
            GUI.color = new Color(0.05f, 0.07f, 0.11f, 1f);
            GUI.DrawTexture(new Rect(m.x - dot * 0.42f, m.y - dot * 0.42f, dot * 0.84f, dot * 0.84f), discTex);
        }
        Vector2 b = MapPoint(g.ball.position, box);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(b.x - dot * 0.45f, b.y - dot * 0.45f, dot * 0.9f, dot * 0.9f), discTex);
        GUI.color = Color.white;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.UpperLeft;
        st.fontSize = Mathf.RoundToInt(h * 0.024f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(0.80f, 0.86f, 0.95f, 0.95f);
        GUI.Label(new Rect(pad.x + 2f, pad.y + pad.height + 2f, pad.width * 2.4f, h * 0.04f), "CAGE 3V3  \u00b7  STREET", st);
    }

    static Vector2 MapPoint(Vector3 world, Rect box)
    {
        float u = Mathf.Clamp01((world.x + GameBootstrap.FieldHalfLength) / (GameBootstrap.FieldHalfLength * 2f));
        float v = Mathf.Clamp01((world.z + GameBootstrap.FieldHalfWidth) / (GameBootstrap.FieldHalfWidth * 2f));
        return new Vector2(box.x + u * box.width, box.y + (1f - v) * box.height);
    }

    // One line of plain advice that changes with the situation, instead of a
    // static control legend.
    void DrawContextHint(GameBootstrap g, float w, float h)
    {
        if (g.phase == "goal" || g.phase == "fulltime") return;
        string hint = null;
        if (g.active != null && g.ball != null)
        {
            float gap = GameBootstrap.Flat(g.ball.position - g.active.transform.position);
            bool behind = g.active.transform.position.x < g.ball.position.x;
            if (gap < 1.6f && behind) hint = "SHOOT or PASS";
            else if (gap < 1.6f && !behind) hint = "step behind the ball";
            else if (g.ball.position.x > 4f) hint = "close him down";
            else hint = "get to the ball";
        }
        if (hint == null) return;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(h * 0.028f);
        st.normal.textColor = new Color(0f, 0f, 0f, 0.45f);
        GUI.Label(new Rect(2f, h * 0.905f + 2f, w, h * 0.05f), hint, st);
        st.normal.textColor = new Color(0.90f, 0.94f, 1f, 0.85f);
        GUI.Label(new Rect(0f, h * 0.905f, w, h * 0.05f), hint, st);
    }

    void DrawJoystick(float w, float h)
    {
        Vector2 basePos = joyActive ? joyBase : JoyHome(w, h);
        Vector2 knob = joyActive ? joyKnob : basePos;
        float br = JoyBaseRadius(h);
        float kr = JoyKnobRadius(h);

        GUI.color = new Color(1f, 1f, 1f, 0.10f);
        GUI.DrawTexture(new Rect(basePos.x - br, basePos.y - br, br * 2f, br * 2f), discTex);
        GUI.color = new Color(1f, 1f, 1f, 0.30f);
        GUI.DrawTexture(new Rect(basePos.x - br * 0.98f, basePos.y - br * 0.98f, br * 1.96f, br * 1.96f), discTex);
        GUI.color = new Color(0.05f, 0.08f, 0.13f, 0.55f);
        GUI.DrawTexture(new Rect(basePos.x - br * 0.86f, basePos.y - br * 0.86f, br * 1.72f, br * 1.72f), discTex);

        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(knob.x - kr + 2f, knob.y - kr + 4f, kr * 2f, kr * 2f), discTex);
        GUI.color = joyActive ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(0.86f, 0.90f, 0.96f, 0.85f);
        GUI.DrawTexture(new Rect(knob.x - kr, knob.y - kr, kr * 2f, kr * 2f), discTex);
        GUI.color = Color.white;
    }

    void DrawPlate(Rect r, Texture2D icon, string label, bool active, float iconScale)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(r.x + 2f, r.y + 5f, r.width, r.height), roundTex);
        GUI.color = active ? new Color(1f, 0.92f, 0.55f, 0.95f) : new Color(1f, 1f, 1f, 0.90f);
        Rect body = active ? new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f) : r;
        GUI.DrawTexture(body, roundTex);
        GUI.color = Color.white;

        if (icon != null)
        {
            float iw = r.width * 0.52f * iconScale;
            GUI.color = new Color(1f, 1f, 1f, 0.96f);
            GUI.DrawTexture(new Rect(r.x + (r.width - iw) * 0.5f, r.y + (r.height - iw) * 0.40f, iw, iw), icon);
            GUI.color = Color.white;
        }

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(r.height * 0.20f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
        GUI.Label(new Rect(r.x, r.y + r.height * 0.70f, r.width, r.height * 0.28f), label, st);
    }

    void DrawScoreAndClock(GameBootstrap g, float w, float h, int big, int mid)
    {
        // One scoreboard bar: team colour chips either side of the score, with the
        // clock in its own pill underneath and a bar that drains with the match.
        float barW = w * 0.34f;
        float barH = h * 0.098f;
        Rect bar = new Rect((w - barW) * 0.5f, h * 0.014f, barW, barH);

        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(bar.x + 3f, bar.y + 5f, bar.width, bar.height), cardTex);
        GUI.color = new Color(0.05f, 0.07f, 0.11f, 0.92f);
        GUI.DrawTexture(bar, cardTex);
        GUI.color = new Color(1f, 1f, 1f, 0.10f);
        GUI.DrawTexture(new Rect(bar.x + bar.width * 0.04f, bar.y + 2f, bar.width * 0.92f, 2f), barTex);
        GUI.color = Color.white;

        float chipW = bar.width * 0.17f;
        float chipH = bar.height * 0.56f;
        float chipY = bar.y + (bar.height - chipH) * 0.5f;

        GUI.color = new Color(0.82f, 0.16f, 0.18f, 1f);
        GUI.DrawTexture(new Rect(bar.x + bar.width * 0.045f, chipY, chipW, chipH), cardTex);
        GUI.color = new Color(0.16f, 0.42f, 0.86f, 1f);
        GUI.DrawTexture(new Rect(bar.x + bar.width - bar.width * 0.045f - chipW, chipY, chipW, chipH), cardTex);
        GUI.color = Color.white;

        GUIStyle chip = new GUIStyle(GUI.skin.label);
        chip.alignment = TextAnchor.MiddleCenter;
        chip.fontSize = Mathf.RoundToInt(chipH * 0.52f);
        chip.fontStyle = FontStyle.Bold;
        chip.normal.textColor = Color.white;
        GUI.Label(new Rect(bar.x + bar.width * 0.045f, chipY, chipW, chipH), "YOU", chip);
        GUI.Label(new Rect(bar.x + bar.width - bar.width * 0.045f - chipW, chipY, chipW, chipH), "CPU", chip);

        GUIStyle score = new GUIStyle(GUI.skin.label);
        score.alignment = TextAnchor.MiddleCenter;
        score.fontSize = Mathf.RoundToInt(bar.height * 0.62f);
        score.fontStyle = FontStyle.Bold;
        score.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
        string line = g.playerScore + "  -  " + g.opponentScore;
        GUI.Label(new Rect(2f, 2f, w, bar.height), line, score);
        score.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, 0f, w, bar.height), line, score);

        // clock pill under the bar
        float pillW = barW * 0.34f;
        float pillH = h * 0.052f;
        Rect pill = new Rect((w - pillW) * 0.5f, bar.y + bar.height + h * 0.008f, pillW, pillH);
        GUI.color = new Color(0.05f, 0.07f, 0.11f, 0.86f);
        GUI.DrawTexture(pill, cardTex);
        GUI.color = Color.white;

        GUIStyle clock = new GUIStyle(GUI.skin.label);
        clock.alignment = TextAnchor.MiddleCenter;
        clock.fontSize = Mathf.RoundToInt(pillH * 0.72f);
        clock.fontStyle = FontStyle.Bold;
        int total = Mathf.Max(0, Mathf.CeilToInt(g.timeLeft));
        string tm = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        clock.normal.textColor = total <= 10 ? new Color(1f, 0.55f, 0.35f) : Color.white;
        GUI.Label(pill, tm, clock);

        float frac = Mathf.Clamp01(g.timeLeft / Mathf.Max(1f, g.matchLength));
        Rect track = new Rect(pill.x, pill.y + pill.height + 2f, pill.width, h * 0.008f);
        GUI.color = new Color(1f, 1f, 1f, 0.16f);
        GUI.DrawTexture(track, barTex);
        GUI.color = total <= 10 ? new Color(1f, 0.55f, 0.35f, 0.95f) : new Color(0.35f, 0.78f, 0.45f, 0.95f);
        GUI.DrawTexture(new Rect(track.x, track.y, track.width * frac, track.height), barTex);
        GUI.color = Color.white;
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

    // The controls hint is the first thing read on the title screen, so it uses
    // the same plates the game draws instead of punctuation.
    void DrawHintRow(float w, float h, float cy)
    {
        float isz = h * 0.046f;
        float gap = h * 0.012f;
        float between = h * 0.028f;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleLeft;
        st.fontSize = Mathf.RoundToInt(h * 0.028f);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(0.88f, 0.92f, 0.97f);

        string[] labels = { "MOVE", "PASS", "SHOOT", "SKILL" };
        float[] widths = new float[4];
        float total = 0f;
        for (int i = 0; i < 4; i++)
        {
            widths[i] = st.CalcSize(new GUIContent(labels[i])).x;
            total += isz + gap + widths[i];
            if (i < 3) total += between;
        }

        float x = (w - total) * 0.5f;
        float y = cy - isz * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            GUI.color = Color.white;
            if (i == 0) GUI.DrawTexture(new Rect(x, y, isz, isz), discTex);
            else if (i == 1) GUI.DrawTexture(new Rect(x, y, isz, isz), chevTex);
            else if (i == 2) GUI.DrawTexture(new Rect(x, y, isz, isz), ballIcon);
            else GUI.DrawTexture(new Rect(x, y, isz, isz), boltTex);
            x += isz + gap;
            GUI.Label(new Rect(x, cy - h * 0.030f, widths[i] + 6f, h * 0.060f), labels[i], st);
            x += widths[i] + between;
        }
        GUI.color = Color.white;
    }

    void DrawPauseScreen(float w, float h)
    {
        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.66f);
        GUI.DrawTexture(new Rect(0, 0, w, h), barTex);
        GUI.color = Color.white;

        Rect card = new Rect(w * 0.29f, h * 0.12f, w * 0.42f, h * 0.74f);
        DrawCard(card, new Color(0.04f, 0.07f, 0.12f, 0.95f));

        Label(new Rect(0f, h * 0.16f, w, h * 0.10f), "PAUSED", h * 0.072f, Color.white, true);

        GUI.color = new Color(1f, 1f, 1f, 0.14f);
        GUI.DrawTexture(new Rect(card.x + card.width * 0.10f, h * 0.275f, card.width * 0.80f, 2f), barTex);
        GUI.color = Color.white;

        GameBootstrap g = GameBootstrap.I;
        if (g != null)
        {
            float chipH = h * 0.062f;
            float chipY = h * 0.305f;
            float chipW = card.width * 0.24f;
            GUI.color = new Color(0.82f, 0.16f, 0.18f, 1f);
            GUI.DrawTexture(new Rect(card.x + card.width * 0.07f, chipY, chipW, chipH), cardTex);
            GUI.color = new Color(0.16f, 0.42f, 0.86f, 1f);
            GUI.DrawTexture(new Rect(card.x + card.width - card.width * 0.07f - chipW, chipY, chipW, chipH), cardTex);
            GUI.color = Color.white;

            GUIStyle chip = new GUIStyle(GUI.skin.label);
            chip.alignment = TextAnchor.MiddleCenter;
            chip.fontSize = Mathf.RoundToInt(chipH * 0.50f);
            chip.fontStyle = FontStyle.Bold;
            chip.normal.textColor = Color.white;
            GUI.Label(new Rect(card.x + card.width * 0.07f, chipY, chipW, chipH), "YOU", chip);
            GUI.Label(new Rect(card.x + card.width - card.width * 0.07f - chipW, chipY, chipW, chipH), "CPU", chip);

            GUIStyle sc = new GUIStyle(GUI.skin.label);
            sc.alignment = TextAnchor.MiddleCenter;
            sc.fontSize = Mathf.RoundToInt(chipH * 0.78f);
            sc.fontStyle = FontStyle.Bold;
            sc.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, chipY, w, chipH), g.playerScore + "  -  " + g.opponentScore, sc);
        }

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
}
