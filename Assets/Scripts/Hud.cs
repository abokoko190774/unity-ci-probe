using UnityEngine;

// On-screen controls, score, clock, start screen and pause screen.
//
// Nothing here is drawn from scratch: every panel, plate, icon and the typeface
// itself are designed assets (see Ui), placed at the sizes the design sheet set
// out. The layout is quoted at 720p and scaled by the screen height, so a 1080p
// phone gets the same proportions a hand's width away.
//
// The controls are a floating joystick bottom left and an arc of action plates
// around the right thumb: SHOOT nearest the thumb, PASS and SKILL on the arc,
// and a contextual PRESS pill that only appears while the other side has the
// ball.
public class Hud : MonoBehaviour
{
    const int PassBtn = 0;
    const int ShootBtn = 1;
    const int SkillBtn = 2;
    const int PressBtn = 3;

    // joystick state
    bool joyActive;
    int joyFinger = -1;
    Vector2 joyBase, joyKnob;
    float joyRadius;

    float passFlash, shootFlash, skillFlash, pressFlash;
    float pressAlpha;
    bool pressVisible;
    float goalFlash;

    // ---------- layout ----------
    // Every number below is the position on the 1280x720 design sheet, divided
    // by the screen height, so the cluster keeps its shape on any phone.

    static float H(float v, float h) { return v * h / 720f; }
    static int Px(float v, float h) { return Mathf.RoundToInt(v * h / 720f); }

    // The board is 596x104 at 720p, top centre, 24 px down.
    public static Rect ScoreRect(float w, float h)
    {
        float pw = Mathf.Min(w * 0.466f, h * 0.828f);
        float ph = h * 0.1444f;
        return new Rect((w - pw) * 0.5f, h * 0.0333f, pw, ph);
    }

    static Rect JoyZone(float w, float h)
    {
        return new Rect(H(14f, h), H(374f, h), H(446f, h), H(331f, h));
    }

    static Vector2 JoyHome(float w, float h) { return new Vector2(H(162f, h), H(548f, h)); }
    static float JoyMax(float h) { return H(54f, h); }
    static float JoyBaseRadius(float h) { return H(84f, h); }
    static float JoyKnobRadius(float h) { return H(32f, h); }

    static Rect Plate(float cx, float cy, float r, float w, float h)
    {
        float rad = H(r, h);
        return new Rect(cx - rad, cy - rad, rad * 2f, rad * 2f);
    }

    // The arc, anchored to the right edge in height units so it never drifts
    // off a wide screen.
    public static Rect PassRect(float w, float h) { return Plate(w - H(288f, h), H(624f, h), 56f, w, h); }
    public static Rect ShootRect(float w, float h) { return Plate(w - H(130f, h), H(588f, h), 72f, w, h); }
    public static Rect SkillRect(float w, float h) { return Plate(w - H(248f, h), H(486f, h), 52f, w, h); }

    // PRESS is a pill above the arc, clear of a thumb already holding SHOOT.
    static Rect PressRect(float w, float h)
    {
        float pw = H(192f, h);
        float ph = H(66f, h);
        return new Rect(w - H(232f, h) - pw * 0.5f, H(389f, h) - ph * 0.5f, pw, ph);
    }

    static Rect PauseRect(float w, float h)
    {
        float s = H(54f, h);
        return new Rect(w - H(24f, h) - s, H(24f, h), s, s);
    }

    static Rect ResumeRect(float w, float h)
    {
        return new Rect(w * 0.5f - h * 0.22f, h * 0.52f, h * 0.44f, h * 0.11f);
    }

    static Rect RestartRect(float w, float h)
    {
        return new Rect(w * 0.5f - h * 0.22f, h * 0.66f, h * 0.44f, h * 0.11f);
    }

    static Rect MapCard(float w, float h)
    {
        return new Rect(H(20f, h), H(24f, h), H(216f, h), H(134f, h));
    }

    int PlateAt(Vector2 p, float w, float h)
    {
        Rect[] rs = { PassRect(w, h), ShootRect(w, h), SkillRect(w, h), PressRect(w, h) };
        for (int i = 0; i < rs.Length; i++)
        {
            if (i == PressBtn && !pressVisible) continue;
            // A circle, plus a little slop so a thumb that lands just outside
            // the art still counts.
            float pad = rs[i].width * 0.10f;
            Rect hit = new Rect(rs[i].x - pad, rs[i].y - pad, rs[i].width + pad * 2f, rs[i].height + pad * 2f);
            if (hit.Contains(p)) return i;
        }
        return -1;
    }

    // ---------- lifecycle ----------

    void Start()
    {
        Ui.Load(this);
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
        pressVisible = Defending(g);
        // the pill fades in and out rather than popping under the thumb
        float target = pressVisible ? 1f : 0f;
        pressAlpha = Mathf.MoveTowards(pressAlpha, target, Time.unscaledDeltaTime * 7f);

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

    // The other side has the ball: the moment the press button is worth having.
    static bool Defending(GameBootstrap g)
    {
        if (g == null || !g.started || g.paused || g.ball == null || g.phase != "play") return false;
        Vector3 b = g.ball.position;
        float home = 1e9f, away = 1e9f;
        for (int i = 0; i < g.home.Length; i++)
        {
            if (g.home[i] == null) continue;
            home = Mathf.Min(home, GameBootstrap.Flat(g.home[i].transform.position - b));
        }
        for (int i = 0; i < g.away.Length; i++)
        {
            if (g.away[i] == null) continue;
            away = Mathf.Min(away, GameBootstrap.Flat(g.away[i].transform.position - b));
        }
        return away < home;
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

    // ---------- type ----------

    static GUIStyle Style(int size, Color color, TextAnchor anchor, bool bold)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.font = bold ? Ui.Bold : Ui.Medium;
        st.fontSize = size;
        st.fontStyle = FontStyle.Normal;
        st.alignment = anchor;
        st.normal.textColor = color;
        st.padding = new RectOffset(0, 0, 0, 0);
        st.clipping = TextClipping.Overflow;
        return st;
    }

    // IMGUI has no letter spacing, so tracked type is drawn a glyph at a time.
    // The design uses it for the small caps, which is what makes them read as
    // labels rather than as text.
    static void Tracked(Rect r, string text, int size, Color color, float tracking, TextAnchor anchor, bool bold)
    {
        if (tracking <= 0.01f)
        {
            GUI.Label(r, text, Style(size, color, anchor, bold));
            return;
        }
        // Each glyph is drawn in its own box, so the boxes have to be laid out
        // left to right and the anchor honoured by hand. Leaving the anchor on
        // the box instead would align every glyph inside its own box and the
        // string would drift off its edge.
        TextAnchor la = TextAnchor.MiddleLeft;
        if (anchor == TextAnchor.UpperLeft || anchor == TextAnchor.UpperCenter || anchor == TextAnchor.UpperRight)
            la = TextAnchor.UpperLeft;
        GUIStyle st = Style(size, color, la, bold);

        float total = -tracking;
        for (int i = 0; i < text.Length; i++) total += st.CalcSize(new GUIContent(text[i].ToString())).x + tracking;

        float x = r.x;
        if (anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter) x = r.x + (r.width - total) * 0.5f;
        else if (anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight) x = r.x + r.width - total;

        for (int i = 0; i < text.Length; i++)
        {
            string c = text[i].ToString();
            float w = st.CalcSize(new GUIContent(c)).x;
            GUI.Label(new Rect(x, r.y, w + size, r.height), c, st);
            x += w + tracking;
        }
    }

    static void Shadow(Rect r, string text, int size, Color color, TextAnchor anchor, bool bold)
    {
        Tracked(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.55f), 0f, anchor, bold);
        Tracked(r, text, size, color, 0f, anchor, bold);
    }

    // ---------- drawing ----------

    void OnGUI()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;

        float w = Screen.width;
        float h = Screen.height;

        if (!g.started)
        {
            DrawStartScreen(g, w, h);
            return;
        }

        DrawScoreboard(g, w, h);

        // One second of celebration, not a cutscene: a white flash that fades in
        // a third of a second, under the shake the camera is already doing.
        if (g.celebrating && g.CelebrateTimer > 0.95f)
        {
            // Two thirds of a second rather than a third: still one beat of
            // celebration, but long enough for a screenshot to catch it, and a
            // flash nobody can photograph is a flash nobody can prove.
            float k = Mathf.Clamp01((g.CelebrateTimer - 0.95f) / 0.65f);
            GUI.color = new Color(1f, 1f, 1f, 0.22f * k);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        DrawMinimap(g, w, h);
        DrawContextHint(g, w, h);

        DrawJoystick(w, h);
        DrawPlate(PassRect(w, h), Ui.PlateDark, Ui.IconChev, "PASS", passFlash > 0f, 0.34f, w, h);
        DrawPlate(ShootRect(w, h), Ui.PlateShoot, Ui.IconBall, "SHOOT", shootFlash > 0f, 0.42f, w, h);
        DrawPlate(SkillRect(w, h), Ui.PlateDark, Ui.IconBolt, "SKILL", skillFlash > 0f, 0.40f, w, h);
        DrawPressPill(w, h);

        DrawPauseButton(w, h);

        if (g.paused)
        {
            DrawPauseScreen(w, h);
            return;
        }

        if (g.phase == "goal")
        {
            goalFlash += Time.unscaledDeltaTime * 6f;
            float s = Mathf.Min(1f, 0.6f + Mathf.Sin(goalFlash) * 0.06f);
            int size = Mathf.RoundToInt(Px(94f, h) * s);
            Rect band = new Rect(0f, h * 0.34f, w, h * 0.22f);
            Shadow(band, "GOAL!", size, new Color(1f, 0.88f, 0.22f), TextAnchor.MiddleCenter, true);
        }
        else if (g.phase == "fulltime")
        {
            DrawFullTime(g, w, h);
        }
    }

    // The board: the score first, the clock second, and a possession strip that
    // says who has the ball without a second number.
    void DrawScoreboard(GameBootstrap g, float w, float h)
    {
        Rect p = ScoreRect(w, h);
        GUI.color = Color.white;
        Ui.Nine(Ui.PanelScore, p, Ui.PanelScoreBorder, Ui.PanelScorePad);

        float inset = p.width * (44f / 596f);
        int teamSize = Px(18f, h);
        int scoreSize = Px(72f, h);
        Color team = new Color(0.84f, 0.88f, 0.94f, 1f);
        Color white = Color.white;

        // team bars inside each end
        Fill(new Rect(p.x + p.width * 0.015f, p.y + p.height * 0.19f, p.width * 0.010f, p.height * 0.60f),
             new Color(0.82f, 0.16f, 0.16f, 1f));
        Fill(new Rect(p.x + p.width - p.width * 0.025f, p.y + p.height * 0.19f, p.width * 0.010f, p.height * 0.60f),
             new Color(0.16f, 0.42f, 0.86f, 1f));

        Rect you = new Rect(p.x + inset, p.y + p.height * 0.10f, p.width * 0.2f, p.height * 0.24f);
        Rect youScore = new Rect(p.x + inset, p.y + p.height * 0.26f, p.width * 0.2f, p.height * 0.66f);
        Rect cpu = new Rect(p.x + p.width - inset - p.width * 0.2f, you.y, p.width * 0.2f, you.height);
        Rect cpuScore = new Rect(cpu.x, youScore.y, cpu.width, youScore.height);

        Tracked(you, "YOU", teamSize, team, Px(1.7f, h), TextAnchor.MiddleLeft, true);
        Tracked(cpu, "CPU", teamSize, team, Px(1.7f, h), TextAnchor.MiddleRight, true);
        Shadow(youScore, g.playerScore.ToString(), scoreSize, white, TextAnchor.MiddleLeft, true);
        Shadow(cpuScore, g.opponentScore.ToString(), scoreSize, white, TextAnchor.MiddleRight, true);

        float cx = p.x + p.width * 0.5f;
        Fill(new Rect(cx - p.width * 0.155f, p.y + p.height * 0.12f, 1f, p.height * 0.72f), new Color(1f, 1f, 1f, 0.16f));
        Fill(new Rect(cx + p.width * 0.155f, p.y + p.height * 0.12f, 1f, p.height * 0.72f), new Color(1f, 1f, 1f, 0.16f));

        Tracked(new Rect(cx - p.width * 0.15f, p.y + p.height * 0.06f, p.width * 0.30f, p.height * 0.24f),
                "1ST HALF", Px(11f, h), new Color(0.59f, 0.64f, 0.71f, 1f), Px(2.3f, h), TextAnchor.MiddleCenter, false);
        int clockSize = Px(40f, h);
        Shadow(new Rect(cx - p.width * 0.15f, p.y + p.height * 0.26f, p.width * 0.30f, p.height * 0.64f),
               Clock(g.timeLeft), clockSize, white, TextAnchor.MiddleCenter, true);

        // possession: the strip fills from the side that has the ball
        float trackY = p.y + p.height * 0.895f;
        float trackH = Mathf.Max(3f, p.height * 0.048f);
        float left = p.x + p.width * 0.040f;
        float right = p.x + p.width * 0.960f;
        Fill(new Rect(left, trackY, right - left, trackH), new Color(1f, 1f, 1f, 0.13f));
        float span = (right - left) * 0.58f;
        Color hold = g.lastTouchPlayer ? new Color(0.86f, 0.24f, 0.22f, 1f) : new Color(0.30f, 0.55f, 0.95f, 1f);
        Fill(g.lastTouchPlayer ? new Rect(left, trackY, span, trackH)
                               : new Rect(right - span, trackY, span, trackH), hold);
    }

    static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    // A small top-down map of the cage: your men, theirs, and the ball. Reads at
    // a glance which way the play is going, which a score line cannot.
    void DrawMinimap(GameBootstrap g, float w, float h)
    {
        Rect card = MapCard(w, h);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Rect box = new Rect(card.x + card.width * 0.065f, card.y + card.height * 0.105f,
                            card.width * 0.87f, card.height * 0.79f);
        // A map, not a debug box: the pitch has to be visible under the dots or
        // they have nothing to sit on. Faint turf, a brighter touchline, the
        // halfway line, and the two goals drawn at the ends where they are.
        Fill(new Rect(box.x, box.y, box.width, box.height), new Color(0.16f, 0.33f, 0.21f, 0.55f));
        Color line = new Color(0.62f, 0.72f, 0.80f, 0.55f);
        float th = Mathf.Max(1.5f, box.height * 0.012f);
        Fill(new Rect(box.x, box.y, box.width, th), line);
        Fill(new Rect(box.x, box.y + box.height - th, box.width, th), line);
        Fill(new Rect(box.x, box.y, th, box.height), line);
        Fill(new Rect(box.x + box.width - th, box.y, th, box.height), line);
        Fill(new Rect(box.x + box.width * 0.5f - th * 0.5f, box.y, th, box.height), new Color(1f, 1f, 1f, 0.14f));

        // The goals, at their real share of the pitch: the mouth is two goal
        // widths of the full pitch width, the depth one goal depth of the length.
        float gd = box.width * (GameBootstrap.GoalDepth / (GameBootstrap.FieldHalfLength * 2f));
        float gh = box.height * (GameBootstrap.GoalHalfWidth * 2f / (GameBootstrap.FieldHalfWidth * 2f));
        float gy = box.y + (box.height - gh) * 0.5f;
        Color goalLine = new Color(0.92f, 0.94f, 0.96f, 0.75f);
        GoalBox(new Rect(box.x, gy, gd, gh), goalLine, th);
        GoalBox(new Rect(box.x + box.width - gd, gy, gd, gh), goalLine, th);

        float dot = card.height * 0.075f;
        for (int t = 0; t < 2; t++)
        {
            PlayerController[] side = t == 0 ? g.home : g.away;
            for (int i = 0; i < side.Length; i++)
            {
                if (side[i] == null) continue;
                Vector2 m = MapPoint(side[i].transform.position, box);
                GUI.color = t == 0 ? new Color(0.95f, 0.30f, 0.32f, 1f) : new Color(0.35f, 0.60f, 1f, 1f);
                Ui.Icon(Ui.Dot, m, dot);
                GUI.color = Color.white;
            }
        }
        if (g.ball != null)
        {
            Vector2 m = MapPoint(g.ball.position, box);
            GUI.color = new Color(1f, 0.92f, 0.35f, 1f);
            Ui.Icon(Ui.Dot, m, dot * 1.25f);
            GUI.color = Color.white;
        }

        Tracked(new Rect(card.x + 2f, card.y + card.height + H(6f, h), card.width * 2.4f, H(22f, h)),
                "CAGE 3V3  \u00b7  STREET", Px(15f, h), new Color(0.59f, 0.64f, 0.71f, 0.95f), Px(1.4f, h),
                TextAnchor.MiddleLeft, false);
    }

    // A goal on the map: its outline, so the mouth reads as an opening.
    void GoalBox(Rect r, Color c, float th)
    {
        Fill(new Rect(r.x, r.y, r.width, th), c);
        Fill(new Rect(r.x, r.y + r.height - th, r.width, th), c);
        Fill(new Rect(r.x, r.y, th, r.height), c);
        Fill(new Rect(r.x + r.width - th, r.y, th, r.height), c);
    }

    static Vector2 MapPoint(Vector3 world, Rect box)
    {
        float u = Mathf.InverseLerp(-GameBootstrap.FieldHalfLength, GameBootstrap.FieldHalfLength, world.x);
        float v = Mathf.InverseLerp(-GameBootstrap.FieldHalfWidth, GameBootstrap.FieldHalfWidth, world.z);
        return new Vector2(box.x + box.width * u, box.y + box.height * (1f - v));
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
            if (gap < 1.6f && behind) hint = "SHOOT OR PASS";
            else if (gap < 1.6f && !behind) hint = "STEP BEHIND THE BALL";
            else if (g.ball.position.x > 4f) hint = "CLOSE HIM DOWN";
            else hint = "GET TO THE BALL";
        }
        if (hint == null) return;
        Tracked(new Rect(0f, h * 0.916f, w, h * 0.05f), hint, Px(15f, h),
                new Color(0.85f, 0.89f, 0.95f, 0.80f), Px(2.6f, h), TextAnchor.MiddleCenter, false);
    }

    void DrawJoystick(float w, float h)
    {
        Vector2 basePos = joyActive ? joyBase : JoyHome(w, h);
        Vector2 knob = joyActive ? joyKnob : JoyHome(w, h);
        GUI.color = Color.white;
        Ui.Disc(Ui.StickBase, basePos, JoyBaseRadius(h) * 2f, Ui.StickPad);
        Ui.Disc(Ui.StickCap, knob, JoyKnobRadius(h) * 2f, Ui.CapPad);
    }

    void DrawPlate(Rect plate, Texture2D plateTex, Texture2D icon, string label, bool flash, float iconScale, float w, float h)
    {
        Vector2 c = new Vector2(plate.center.x, plate.center.y);
        float d = plate.width;
        GUI.color = flash ? new Color(1f, 0.96f, 0.78f, 1f) : Color.white;
        Ui.Disc(plateTex, c, d, Ui.PlatePad);
        GUI.color = new Color(1f, 1f, 1f, 0.96f);
        Ui.Icon(icon, new Vector2(c.x, c.y - d * 0.10f), d * iconScale);
        GUI.color = Color.white;
        Tracked(new Rect(plate.x, c.y + d * 0.17f, plate.width, d * 0.26f), label, Px(17f, h),
                new Color(1f, 1f, 1f, 0.94f), Px(1.2f, h), TextAnchor.MiddleCenter, true);
    }

    // Only while the other side has the ball, and never under the thumb that is
    // already on SHOOT: it sits above the arc and fades in.
    void DrawPressPill(float w, float h)
    {
        if (pressAlpha <= 0.01f) return;
        Rect pill = PressRect(w, h);
        float a = pressAlpha;
        // The pitch fills the frame, so there is no dead space to park this in:
        // wherever it goes it sits over play. Instead the plate is translucent
        // enough to read through, and the icon and label carry the contrast.
        GUI.color = new Color(1f, 1f, 1f, a * 0.55f);
        Ui.Nine(Ui.PillDark, pill, Ui.PillBorder, Ui.PillPad);
        GUI.color = new Color(1f, 1f, 1f, a * 0.92f);
        Ui.Icon(Ui.IconTarget, new Vector2(pill.x + pill.height * 0.52f, pill.center.y), pill.height * 0.44f);
        GUI.color = Color.white;
        Tracked(new Rect(pill.x + pill.height * 0.95f, pill.y, pill.width * 0.9f, pill.height), "PRESS", Px(19f, h),
                new Color(1f, 1f, 1f, a * 0.95f), Px(1.6f, h), TextAnchor.MiddleLeft, true);
    }

    void DrawPauseButton(float w, float h)
    {
        Rect pr = PauseRect(w, h);
        Ui.Nine(Ui.Card, pr, Ui.CardBorder, Ui.CardPad);
        GUI.color = new Color(1f, 1f, 1f, 0.92f);
        Ui.Icon(Ui.IconPause, new Vector2(pr.center.x, pr.center.y), pr.width * 0.46f);
        GUI.color = Color.white;
    }

    void DrawStartScreen(GameBootstrap g, float w, float h)
    {
        Ui.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.04f, 0.07f, 0.62f));

        Rect card = new Rect(w * 0.5f - Mathf.Min(w * 0.34f, h * 0.62f), h * 0.10f,
                             Mathf.Min(w * 0.68f, h * 1.24f), h * 0.76f);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Shadow(new Rect(0f, h * 0.155f, w, h * 0.20f), "CAGE 3V3", Px(100f, h), new Color(1f, 0.86f, 0.20f), TextAnchor.MiddleCenter, true);
        Tracked(new Rect(0f, h * 0.345f, w, h * 0.06f), "STREET FOOTBALL IN A CAGE", Px(24f, h),
                new Color(0.78f, 0.84f, 0.93f), Px(3.2f, h), TextAnchor.MiddleCenter, false);

        float pulse = 0.55f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.35f;
        Shadow(new Rect(0f, h * 0.435f, w, h * 0.10f), "TAP TO PLAY", Px(58f, h), new Color(1f, 1f, 1f, pulse), TextAnchor.MiddleCenter, true);

        Fill(new Rect(w * 0.32f, h * 0.560f, w * 0.36f, 2f), new Color(1f, 1f, 1f, 0.12f));

        DrawHintRow(w, h, h * 0.640f);

        Tracked(new Rect(0f, h * 0.735f, w, h * 0.06f), "FIRST TO THE BALL WINS THE CAGE", Px(18f, h),
                new Color(0.58f, 0.66f, 0.78f), Px(2.4f, h), TextAnchor.MiddleCenter, false);

        if (!Ui.Ready)
        {
            Tracked(new Rect(0f, h * 0.88f, w, h * 0.05f), "LOADING ART", Px(14f, h),
                    new Color(0.55f, 0.60f, 0.68f, 0.8f), Px(2f, h), TextAnchor.MiddleCenter, false);
        }
    }

    // The controls hint is the first thing read on the title screen, so it uses
    // the same plates the game draws instead of punctuation.
    void DrawHintRow(float w, float h, float cy)
    {
        float isz = H(46f, h);
        float gap = H(10f, h);
        float between = H(30f, h);
        int size = Px(20f, h);

        GUIStyle st = Style(size, new Color(0.86f, 0.90f, 0.96f), TextAnchor.MiddleLeft, true);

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
        for (int i = 0; i < 4; i++)
        {
            GUI.color = Color.white;
            if (i == 0)
            {
                Ui.Disc(Ui.StickBase, new Vector2(x + isz * 0.5f, cy), isz, Ui.StickPad);
                Ui.Disc(Ui.StickCap, new Vector2(x + isz * 0.5f, cy), isz * 0.42f, Ui.CapPad);
            }
            else if (i == 1) Ui.Icon(Ui.IconChev, new Vector2(x + isz * 0.5f, cy), isz);
            else if (i == 2) Ui.Icon(Ui.IconBall, new Vector2(x + isz * 0.5f, cy), isz);
            else Ui.Icon(Ui.IconBolt, new Vector2(x + isz * 0.5f, cy), isz);
            x += isz + gap;
            GUI.Label(new Rect(x, cy - h * 0.030f, widths[i] + 6f, h * 0.060f), labels[i], st);
            x += widths[i] + between;
        }
        GUI.color = Color.white;
    }

    void DrawPauseScreen(float w, float h)
    {
        Ui.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.04f, 0.07f, 0.72f));

        Rect card = new Rect(w * 0.5f - Mathf.Min(w * 0.23f, h * 0.42f), h * 0.11f,
                             Mathf.Min(w * 0.46f, h * 0.84f), h * 0.74f);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Shadow(new Rect(0f, h * 0.145f, w, h * 0.10f), "PAUSED", Px(64f, h), Color.white, TextAnchor.MiddleCenter, true);
        Fill(new Rect(card.x + card.width * 0.12f, h * 0.275f, card.width * 0.76f, 2f), new Color(1f, 1f, 1f, 0.14f));

        GameBootstrap g = GameBootstrap.I;
        if (g != null)
        {
            float chipH = h * 0.070f;
            float chipY = h * 0.305f;
            Rect you = new Rect(card.x + card.width * 0.10f, chipY, chipH * 1.5f, chipH);
            Rect cpu = new Rect(card.x + card.width * 0.90f - chipH * 1.5f, chipY, chipH * 1.5f, chipH);
            Ui.Nine(Ui.PillRed, you, Ui.PillBorder, Ui.PillPad);
            Ui.Nine(Ui.PillDark, cpu, Ui.PillBorder, Ui.PillPad);
            Tracked(you, "YOU", Px(17f, h), Color.white, Px(1.4f, h), TextAnchor.MiddleCenter, true);
            Tracked(cpu, "CPU", Px(17f, h), new Color(0.85f, 0.90f, 0.97f), Px(1.4f, h), TextAnchor.MiddleCenter, true);
            Shadow(new Rect(card.x, chipY, card.width, chipH), g.playerScore + "  -  " + g.opponentScore,
                   Px(46f, h), Color.white, TextAnchor.MiddleCenter, true);
        }

        DrawMenuButton(ResumeRect(w, h), "RESUME", Ui.PillGreen, w, h);
        DrawMenuButton(RestartRect(w, h), "RESTART", Ui.PillDark, w, h);
    }

    void DrawFullTime(GameBootstrap g, float w, float h)
    {
        Ui.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.04f, 0.07f, 0.72f));

        Rect card = new Rect(w * 0.5f - Mathf.Min(w * 0.26f, h * 0.48f), h * 0.11f,
                             Mathf.Min(w * 0.52f, h * 0.96f), h * 0.74f);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Shadow(new Rect(0f, h * 0.165f, w, h * 0.12f), "FULL TIME", Px(76f, h), new Color(1f, 0.86f, 0.20f), TextAnchor.MiddleCenter, true);
        Shadow(new Rect(0f, h * 0.315f, w, h * 0.12f), "YOU " + g.playerScore + " - " + g.opponentScore + " CPU",
               Px(54f, h), Color.white, TextAnchor.MiddleCenter, true);

        DrawMenuButton(RestartRect(w, h), "PLAY AGAIN", Ui.PillGreen, w, h);
    }

    void DrawMenuButton(Rect r, string label, Texture2D pill, float w, float h)
    {
        Ui.Nine(pill, r, Ui.PillBorder, Ui.PillPad);
        Tracked(r, label, Px(26f, h), new Color(1f, 1f, 1f, 0.97f), Px(2.2f, h), TextAnchor.MiddleCenter, true);
    }

    static void Fill(Rect r, Color c)
    {
        Ui.Fill(r, c);
    }
}
