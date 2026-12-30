using System.Collections.Generic;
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

    // The menu the player is in before a match starts, and whether the new-game
    // confirmation is up. Nothing here touches gameplay; it only decides which
    // screen draws and what a tap on it does.
    string screen = "start";
    bool confirmNewGame;

    // Every menu screen draws inside this one card, and every row inside it is placed
    // against the row above it. Before this, each row was an absolute fraction of the
    // screen height and every text row spanned the full screen width: that holds at
    // 16:9, and on a 20:9 phone the card narrows with the screen while the type keeps
    // growing with its height, so the rows drift out of the card. The card is sized from
    // both edges, so a row stack inside it holds on any shape.
    static Rect MenuCardRect(float w, float h)
    {
        float cw = Mathf.Min(w * 0.80f, h * 1.30f);
        float ch = Mathf.Min(h * 0.88f, cw * 1.14f);
        return new Rect(w * 0.5f - cw * 0.5f, h * 0.5f - ch * 0.5f, cw, ch);
    }

    // A cursor down the card. Heights and gaps are fractions of the card's height, and
    // every screen's fractions add up to the card's usable height: a card that is
    // taller than its rows leaves a band of nothing at the bottom, which reads as a
    // screen that ran out of content.
    struct Stack
    {
        public Rect card;
        public float pad;
        public float y;
        public Stack(Rect c, float padFrac)
        {
            card = c;
            pad = c.height * padFrac;
            y = c.y + pad;
        }
        public float W { get { return card.width - pad * 2f; } }
        public float X { get { return card.x + pad; } }
        public Rect Take(float hFrac, float gapFrac)
        {
            float hh = card.height * hFrac;
            Rect r = new Rect(X, y, W, hh);
            y += hh + card.height * gapFrac;
            return r;
        }
    }

    // The game's name, as a drawn asset rather than a typeset string: it is the one
    // piece of type on the screen that has to look made. Falls back to the Arabic face
    // if the texture did not load, so a missing asset is a worse-looking title rather
    // than a blank one.
    void DrawWordmark(Rect r, float w, float h)
    {
        Texture2D t = Ui.Wordmark;
        if (t == null)
        {
            ArabicLine(r, "عركة", Px(96f, h), new Color(1f, 0.86f, 0.20f), TextAnchor.MiddleCenter, true);
            return;
        }
        float ar = (float)t.width / Mathf.Max(1, t.height);
        float hh = r.height, ww = hh * ar;
        if (ww > r.width) { ww = r.width; hh = ww / ar; }
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(r.x + (r.width - ww) * 0.5f, r.y + (r.height - hh) * 0.5f, ww, hh),
                        t, ScaleMode.ScaleToFit, true);
    }

    // The menu backdrop is a still of the cage, not the live match. A match running
    // behind the card invites him to watch the pitch instead of the buttons, and the
    // players drifting at the frame edges made the card look dropped onto an unrelated
    // image. A menu that does not move is a menu.
    void MenuBackdrop(float w, float h, Color fallback)
    {
        if (Ui.MenuBg == null) { Ui.Fill(new Rect(0f, 0f, w, h), fallback); return; }
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(0f, 0f, w, h), Ui.MenuBg, ScaleMode.ScaleAndCrop);
        Ui.Fill(new Rect(0f, 0f, w, h), fallback);
    }

    // Every menu screen logs the rects it is actually drawing. The harness taps these
    // instead of fractions of the screen that matched a layout from a previous build.
    static string rectsFor = "";
    static float rectsW, rectsH;

    // A solid body under the nine-slice. The card texture is opaque in its middle, but it
    // is drawn as three separate slices and a hairline between two of them let the bright
    // centre line of the pitch through: a bright scratch down the card and across the
    // pill on top of it. The body is the card's own colour, so a hairline is invisible.
    static void CardBody(Rect card)
    {
        Color body = new Color(22f / 255f, 29f / 255f, 41f / 255f, 1f);
        float rad = card.height * 0.07f;
        Ui.Fill(new Rect(card.x + rad, card.y, card.width - 2f * rad, card.height), body);
        Ui.Fill(new Rect(card.x, card.y + rad, card.width, card.height - 2f * rad), body);
    }

    static void LogRects(string where, float w, float h, string[] ids, Rect[] rs)
    {
        if (rectsFor == where && Mathf.Abs(rectsW - w) < 0.5f && Mathf.Abs(rectsH - h) < 0.5f) return;
        rectsFor = where;
        rectsW = w;
        rectsH = h;
        for (int i = 0; i < ids.Length && i < rs.Length; i++)
            Debug.Log("MENU_RECT where=" + where + " id=" + ids[i] +
                      " x=" + Mathf.RoundToInt(rs[i].x) + " y=" + Mathf.RoundToInt(rs[i].y) +
                      " w=" + Mathf.RoundToInt(rs[i].width) + " h=" + Mathf.RoundToInt(rs[i].height));
    }

    // ---- start screen ----
    static Stack StartStack(float w, float h) { return new Stack(MenuCardRect(w, h), 0.050f); }

    static Rect StartWordmarkRect(float w, float h) { return StartStack(w, h).Take(0.380f, 0.020f); }

    static Rect StartTapRect(float w, float h)
    {
        Stack s = StartStack(w, h);
        s.Take(0.380f, 0.020f);
        Rect full = s.Take(0.170f, 0.055f);
        float bw = Mathf.Min(full.width, full.height * 3.6f);
        return new Rect(full.x + (full.width - bw) * 0.5f, full.y, bw, full.height);
    }

    static Rect StartRuleRect(float w, float h)
    {
        Stack s = StartStack(w, h);
        s.Take(0.380f, 0.020f); s.Take(0.170f, 0.055f);
        return s.Take(0.006f, 0.055f);
    }

    static Rect StartHintRect(float w, float h)
    {
        Stack s = StartStack(w, h);
        s.Take(0.380f, 0.020f); s.Take(0.170f, 0.055f);
        s.Take(0.006f, 0.055f);
        return s.Take(0.115f, 0.045f);
    }

    // ---- mode menu ----
    static Stack ModeStack(float w, float h) { return new Stack(MenuCardRect(w, h), 0.045f); }

    static Rect ModeHeadRect(float w, float h) { return ModeStack(w, h).Take(0.150f, 0.035f); }

    // With no record to show, the pills take the space the record line would have used.
    // Leaving it empty is the band of nothing at the bottom of the card.
    static bool HasRecord() { return Progress.BestRound > 0 || Progress.BestShootout > 0; }

    static Rect ModeRect(int i, float w, float h)
    {
        float ph = HasRecord() ? 0.145f : 0.170f;
        float gap = HasRecord() ? 0.040f : 0.050f;
        Stack s = ModeStack(w, h);
        s.Take(0.150f, 0.035f);
        for (int k = 0; k < i; k++) s.Take(ph, gap);
        return s.Take(ph, gap);
    }

    static Rect ModeBestRect(float w, float h)
    {
        float ph = HasRecord() ? 0.145f : 0.170f;
        float gap = HasRecord() ? 0.040f : 0.050f;
        Stack s = ModeStack(w, h);
        s.Take(0.150f, 0.035f);
        for (int k = 0; k < 3; k++) s.Take(ph, gap);
        return s.Take(0.040f, 0.030f);
    }

    // A link, not a fourth mode: the same pill at full width made SETTINGS read as
    // another thing to play.
    static Rect ModeSettingsRect(float w, float h)
    {
        Rect card = MenuCardRect(w, h);
        float pad = card.height * 0.045f;
        float hh = card.height * 0.078f;
        float bw = (card.width - pad * 2f) * 0.52f;
        return new Rect(card.x + (card.width - bw) * 0.5f, card.yMax - pad - hh, bw, hh);
    }

    // ---- tournament ----
    static Stack TournStack(float w, float h) { return new Stack(MenuCardRect(w, h), 0.045f); }

    static Rect TournHeadRect(float w, float h) { return TournStack(w, h).Take(0.120f, 0.015f); }

    static Rect TournSubRect(float w, float h)
    {
        Stack s = TournStack(w, h); s.Take(0.120f, 0.015f); return s.Take(0.036f, 0.026f);
    }

    static Rect TournRowRect(int i, float w, float h)
    {
        Stack s = TournStack(w, h);
        s.Take(0.120f, 0.015f);
        s.Take(0.036f, 0.026f);
        for (int k = 0; k < i; k++) s.Take(0.070f, 0.012f);
        return s.Take(0.070f, 0.012f);
    }

    static Rect TournNoteRect(int i, float w, float h)
    {
        Stack s = TournStack(w, h);
        s.Take(0.120f, 0.015f);
        s.Take(0.036f, 0.026f);
        for (int k = 0; k < 4; k++) s.Take(0.070f, 0.012f);
        s.Take(0.008f, 0.022f);
        for (int k = 0; k < i; k++) s.Take(0.026f, 0.004f);
        return s.Take(0.026f, 0.004f);
    }

    static Rect TournPlayRect(float w, float h)
    {
        Stack s = TournStack(w, h);
        s.Take(0.120f, 0.015f);
        s.Take(0.036f, 0.026f);
        for (int k = 0; k < 4; k++) s.Take(0.070f, 0.012f);
        s.Take(0.008f, 0.022f);
        s.Take(0.026f, 0.004f);
        s.Take(0.026f, 0.022f);
        return s.Take(0.098f, 0.018f);
    }

    static Rect TournBestRect(float w, float h)
    {
        Stack s = TournStack(w, h);
        s.Take(0.120f, 0.015f);
        s.Take(0.036f, 0.026f);
        for (int k = 0; k < 4; k++) s.Take(0.070f, 0.012f);
        s.Take(0.008f, 0.022f);
        s.Take(0.026f, 0.004f);
        s.Take(0.026f, 0.022f);
        s.Take(0.098f, 0.018f);
        return s.Take(0.028f, 0f);
    }

    // Stacked, not pinned to the bottom edge: with the rows above it adding up to the
    // card, a pinned footer sat on top of the play button.
    static Rect TournBackRect(float w, float h)
    {
        Rect best = TournBestRect(w, h);
        Rect card = MenuCardRect(w, h);
        float hh = card.height * 0.085f;
        float bw = (card.width - card.height * 0.090f) * 0.46f;
        // Stacked under the record line with no clamp. The clamp that used to guard this
        // pulled BACK up onto the play button when the rows above overflowed the card,
        // and since the tap handler tests PLAY first, tapping BACK started a tournament
        // match. The rows above now add up to less than the card, so the clamp has
        // nothing to do and is gone.
        return new Rect(card.x + (card.width - bw) * 0.5f, best.yMax + card.height * 0.020f, bw, hh);
    }

    // ---- settings ----
    static Stack SettingsStack(float w, float h) { return new Stack(MenuCardRect(w, h), 0.045f); }

    static Rect SettingsHeadingRect(float w, float h) { return SettingsStack(w, h).Take(0.140f, 0.060f); }

    static Rect SoundLabelRect(float w, float h)
    {
        Stack s = SettingsStack(w, h);
        s.Take(0.140f, 0.060f);
        return s.Take(0.045f, 0.020f);
    }

    static Rect VolumeRect(int i, float w, float h)
    {
        Stack s = SettingsStack(w, h);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        Rect row = s.Take(0.140f, 0.060f);
        float bw = row.width * 0.185f;
        float pitch = row.width * 0.245f;
        float x0 = row.x + (row.width - (bw + pitch * 3f)) * 0.5f;
        return new Rect(x0 + i * pitch, row.y, bw, row.height);
    }

    static Rect MusicLabelRect(float w, float h)
    {
        Stack s = SettingsStack(w, h);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        s.Take(0.140f, 0.060f);
        return s.Take(0.045f, 0.020f);
    }

    static Rect MusicRect(int i, float w, float h)
    {
        Stack s = SettingsStack(w, h);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        Rect row = s.Take(0.140f, 0.060f);
        float bw = row.width * 0.185f;
        float pitch = row.width * 0.245f;
        float x0 = row.x + (row.width - (bw + pitch * 3f)) * 0.5f;
        return new Rect(x0 + i * pitch, row.y, bw, row.height);
    }

    static Rect BackRect(float w, float h)
    {
        Stack s = SettingsStack(w, h);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        s.Take(0.140f, 0.060f);
        s.Take(0.045f, 0.020f);
        s.Take(0.140f, 0.060f);
        Rect full = s.Take(0.110f, 0f);
        float bw = full.width * 0.52f;
        return new Rect(full.x + (full.width - bw) * 0.5f, full.y, bw, full.height);
    }

    // ---- pause ----
    static Stack PauseStack(float w, float h) { return new Stack(MenuCardRect(w, h), 0.050f); }

    static Rect PauseTitleRect(float w, float h) { return PauseStack(w, h).Take(0.110f, 0.030f); }

    static Rect PauseRuleRect(float w, float h)
    {
        Stack s = PauseStack(w, h); s.Take(0.110f, 0.030f); return s.Take(0.005f, 0.045f);
    }

    static Rect PauseChipsRect(float w, float h)
    {
        Stack s = PauseStack(w, h); s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); return s.Take(0.090f, 0.050f);
    }

    static Rect ResumeRect(float w, float h)
    {
        Stack s = PauseStack(w, h);
        s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); s.Take(0.090f, 0.050f);
        return s.Take(0.115f, 0.025f);
    }

    static Rect RestartRect(float w, float h)
    {
        Stack s = PauseStack(w, h);
        s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); s.Take(0.090f, 0.050f);
        s.Take(0.115f, 0.025f);
        return s.Take(0.115f, 0.025f);
    }

    static Rect PauseSettingsRect(float w, float h)
    {
        Stack s = PauseStack(w, h);
        s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); s.Take(0.090f, 0.050f);
        s.Take(0.115f, 0.025f); s.Take(0.115f, 0.025f);
        Rect full = s.Take(0.115f, 0.030f);
        float bw = (full.width - full.width * 0.04f) * 0.5f;
        return new Rect(full.x, full.y, bw, full.height);
    }

    static Rect PauseNewGameRect(float w, float h)
    {
        Stack s = PauseStack(w, h);
        s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); s.Take(0.090f, 0.050f);
        s.Take(0.115f, 0.025f); s.Take(0.115f, 0.025f);
        Rect full = s.Take(0.115f, 0.030f);
        float bw = (full.width - full.width * 0.04f) * 0.5f;
        return new Rect(full.x + full.width - bw, full.y, bw, full.height);
    }

    static Rect PauseExitRect(float w, float h)
    {
        Stack s = PauseStack(w, h);
        s.Take(0.110f, 0.030f); s.Take(0.005f, 0.045f); s.Take(0.090f, 0.050f);
        s.Take(0.115f, 0.025f); s.Take(0.115f, 0.025f); s.Take(0.115f, 0.030f);
        Rect full = s.Take(0.095f, 0f);
        float bw = full.width * 0.46f;
        return new Rect(full.x + (full.width - bw) * 0.5f, full.y, bw, full.height);
    }

    static Rect ConfirmAskRect(float w, float h)
    {
        Rect card = MenuCardRect(w, h);
        return new Rect(card.x + card.width * 0.08f, card.y + card.height * 0.28f,
                        card.width * 0.84f, card.height * 0.120f);
    }

    static Rect ConfirmSubRect(float w, float h)
    {
        Rect ask = ConfirmAskRect(w, h);
        return new Rect(ask.x, ask.yMax + ask.height * 0.10f, ask.width, ask.height * 0.55f);
    }

    static Rect ConfirmRowRect(float w, float h)
    {
        Rect card = MenuCardRect(w, h);
        return new Rect(card.x + card.width * 0.08f, card.y + card.height * 0.52f,
                        card.width * 0.84f, card.height * 0.125f);
    }

    static Rect ConfirmYesRect(float w, float h)
    {
        Rect full = ConfirmRowRect(w, h);
        float bw = (full.width - full.width * 0.05f) * 0.5f;
        return new Rect(full.x, full.y, bw, full.height);
    }

    static Rect ConfirmNoRect(float w, float h)
    {
        Rect full = ConfirmRowRect(w, h);
        float bw = (full.width - full.width * 0.05f) * 0.5f;
        return new Rect(full.x + full.width - bw, full.y, bw, full.height);
    }

    // ---- result screen ----
    static Rect FullTimeCardRect(float w, float h)
    {
        float cw = Mathf.Min(w * 0.56f, h * 0.98f);
        float ch = Mathf.Min(h * 0.62f, cw * 0.98f);
        return new Rect(w * 0.5f - cw * 0.5f, h * 0.5f - ch * 0.5f, cw, ch);
    }

    static Rect FullTimeTitleRect(float w, float h)
    {
        return new Stack(FullTimeCardRect(w, h), 0.060f).Take(0.240f, 0.040f);
    }

    // The result, in a word. A score on its own does not say whether the match was won,
    // lost or drawn, and 0-0 in particular reads as a match that never started.
    static Rect FullTimeStateRect(float w, float h)
    {
        Stack s = new Stack(FullTimeCardRect(w, h), 0.060f);
        s.Take(0.240f, 0.040f);
        return s.Take(0.070f, 0.030f);
    }

    static Rect FullTimeRowRect(float w, float h)
    {
        Stack s = new Stack(FullTimeCardRect(w, h), 0.060f);
        s.Take(0.240f, 0.040f);
        s.Take(0.070f, 0.030f);
        return s.Take(0.260f, 0f);
    }

    static Rect PlayAgainRect(float w, float h)
    {
        Rect card = FullTimeCardRect(w, h);
        float pad = card.height * 0.060f;
        float hh = card.height * 0.150f;
        float bw = Mathf.Min(card.width - pad * 2f, hh * 4.0f);
        return new Rect(card.x + (card.width - bw) * 0.5f, card.yMax - pad - hh, bw, hh);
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
        // Records and settings come off disk before the first frame, so a
        // tournament resumes on the round it was on and the volume is already
        // what he set it to.
        Progress.Load();
        // Test hook, the same shape as quickfulltime: the ladder draws a different screen
        // once a round is behind you and nobody had photographed it. Without the extra
        // nothing changes.
        if (GameBootstrap.IntentFlag("round2")) Progress.ForceRoundForTest(1);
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
                    else if (id == ShootBtn) { FireShoot(g); shootFlash = 0.12f; }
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
                    else if (id == ShootBtn) { FireShoot(g); shootFlash = 0.12f; }
                    else if (id == SkillBtn) { Controls.SkillQueued = true; skillFlash = 0.12f; }
                    else if (id == PressBtn) { Controls.PressQueued = true; pressFlash = 0.12f; }
                }
            }
        }

        if (!g.started)
        {
            Controls.Joy = Vector2.zero;
            if (!down) return;
            if (screen == "start")
            {
                screen = "modes";
                Sfx.I.Click();
                return;
            }
            if (screen == "settings")
            {
                SettingsTap(pos, w, h);
                return;
            }
            if (screen == "tournament")
            {
                if (TournPlayRect(w, h).Contains(pos))
                {
                    if (!Progress.TournamentInProgress) Progress.StartTournament();
                    g.StartMatch("tournament");
                    Sfx.I.Click();
                }
                else if (TournBackRect(w, h).Contains(pos))
                {
                    screen = "modes";
                    Sfx.I.Click();
                }
                return;
            }
            if (ModeRect(0, w, h).Contains(pos)) { g.StartMatch("quick"); Sfx.I.Click(); }
            else if (ModeRect(1, w, h).Contains(pos)) { screen = "tournament"; Sfx.I.Click(); }
            else if (ModeRect(2, w, h).Contains(pos)) { g.StartMatch("shootout"); Sfx.I.Click(); }
            else if (ModeSettingsRect(w, h).Contains(pos)) { settingsFrom = "start"; screen = "settings"; Sfx.I.Click(); }
            return;
        }

        if (g.paused)
        {
            Controls.Joy = Vector2.zero;
            if (screen == "settings")
            {
                if (down) SettingsTap(pos, w, h);
                return;
            }
            if (down && confirmNewGame)
            {
                if (ConfirmYesRect(w, h).Contains(pos))
                {
                    confirmNewGame = false;
                    g.SetPaused(false);
                    Progress.ClearTournament();
                    if (Shootout.I != null) Shootout.I.Stop();
                    g.started = false;
                    screen = "modes";
                    Sfx.I.Click();
                }
                else if (ConfirmNoRect(w, h).Contains(pos))
                {
                    confirmNewGame = false;
                    Sfx.I.Click();
                }
                return;
            }
            if (down && ResumeRect(w, h).Contains(pos)) { g.SetPaused(false); Sfx.I.Click(); }
            else if (down && RestartRect(w, h).Contains(pos)) { g.SetPaused(false); g.StartMatch(g.mode); Sfx.I.Click(); }
            else if (down && PauseSettingsRect(w, h).Contains(pos)) { settingsFrom = "pause"; screen = "settings"; Sfx.I.Click(); }
            else if (down && PauseNewGameRect(w, h).Contains(pos))
            {
                if (Progress.TournamentInProgress) confirmNewGame = true;
                else { g.SetPaused(false); if (Shootout.I != null) Shootout.I.Stop(); g.started = false; screen = "modes"; }
                Sfx.I.Click();
            }
            else if (down && PauseExitRect(w, h).Contains(pos))
            {
                Debug.Log("GAME_EXIT");
                Application.Quit();
            }
            return;
        }

        // Full time. PLAY AGAIN is the only way out of this screen and it had no
        // handler at all: the match restarted itself six seconds later instead, which
        // he confirmed from the other side by saying it came back on its own.
        if (g.phase == "fulltime")
        {
            Controls.Joy = Vector2.zero;
            if (down && PlayAgainRect(w, h).Contains(pos))
            {
                g.StartMatch(g.mode);
                Sfx.I.Click();
            }
            return;
        }

        if (down && PauseRect(w, h).Contains(pos))
        {
            g.SetPaused(true);
            Controls.Joy = Vector2.zero;
            return;
        }
    }

    // SHOOT means "strike the ball" in open play and "take the penalty" in the
    // shootout, where there is no player kick to queue.
    static void FireShoot(GameBootstrap g)
    {
        if (g != null && g.mode == "shootout") Shootout.Press();
        else Controls.ShootQueued = true;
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
        // The one place a screen direction becomes a world direction. The camera looks
        // down the pitch, so the screen's up is the camera's forward flattened, and the
        // screen's right is the camera's right flattened. Converting here rather than at
        // every consumer is what lets Controls.Joy mean one thing: world. It also means
        // the robot, which has no screen and writes world directions, keeps working
        // untouched, which is the test that the space is right.
        Vector3 fwd = Vector3.forward, rgt = Vector3.right;
        Camera cam = GameBootstrap.I != null ? GameBootstrap.I.cam : null;
        if (cam != null)
        {
            fwd = cam.transform.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
            rgt = cam.transform.right; rgt.y = 0f;
            rgt = rgt.sqrMagnitude > 0.0001f ? rgt.normalized : Vector3.right;
        }
        Vector3 world = rgt * v.x + fwd * (-v.y);   // screen y grows downward
        Controls.Joy = new Vector2(world.x, world.z);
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
        // A label is one line, always. The default style wraps, and the result screen's
        // CPU label, eight pixels too narrow, broke after the alif and drew the rest of
        // the word above the numerals with a lone stroke underneath it.
        st.wordWrap = false;
        return st;
    }

    // IMGUI has no letter spacing, so tracked type is drawn a glyph at a time.
    // The design uses it for the small caps, which is what makes them read as
    // labels rather than as text.
    static bool HasArabic(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = 0; i < s.Length; i++)
            if (s[i] >= '\u0600' && s[i] <= '\u06FF') return true;
        return false;
    }

    static void Tracked(Rect r, string text, int size, Color color, float tracking, TextAnchor anchor, bool bold)
    {
        // Arabic never takes this path. The per-glyph loop below exists for letter
        // spacing on Latin small caps, and spacing Arabic letters breaks every join;
        // the Latin face has no Arabic glyphs either, so it would draw empty boxes.
        if (HasArabic(text)) { ArabicLine(r, text, size, color, anchor, bold); return; }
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

    // One Arabic line, drawn the only way IMGUI can draw it: shaped first, then
    // handed to the label in the Arabic face. No letter spacing - tracking an
    // Arabic word pulls the joined letters apart, which is the whole thing the
    // shaping was for.
    static void ArabicLine(Rect r, string raw, int size, Color color, TextAnchor anchor, bool bold)
    {
        Font f = bold ? Ui.ArBold : Ui.ArRegular;
        GUIStyle st = Style(size, color, anchor, false);
        // A string with no Arabic in it belongs in the Latin face: the Noto Kufi
        // build carries no Latin letters, so sending English through it would draw
        // empty boxes. Arabic still goes to the shaper below.
        bool arabic = HasArabic(raw);
        if (f == null || !arabic)
        {
            // No Arabic in the string, or no Arabic face at all: draw the raw text
            // in the Latin face, at the weight it asked for. A blank label is a
            // worse failure than an ugly one, and this is how a missing font shows
            // up instead of silently emptying half the interface.
            GUI.Label(r, raw, Style(size, color, anchor, bold));
            return;
        }
        st.font = f;
        GUI.Label(r, Ui.Ar(raw), st);
    }

    static string CodePoints(string s)
    {
        if (s == null) return "null";
        System.Text.StringBuilder b = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++) b.Append(((int)s[i]).ToString("X4")).Append(' ');
        return b.ToString().Trim();
    }

    // Every label the player reads goes through this door, which is what makes a
    // language switch one edit. It is English for now: the Arabic pipeline shapes
    // correctly, but the screens were laid out for Latin line heights and the
    // Arabic sat through the line above it. The approved design rebuilds the eight
    // screens with rows sized for the Arabic that will sit in them, and the
    // language comes back on there.
    static string Word(string en)
    {
        // The in-match vocabulary, in Arabic, at the one place every in-match label
        // passes through. The menus stay Latin for now because their line heights
        // were laid out for it; the match screen is what he reads under his thumbs.
        switch (en)
        {
            case "YOU": return "أنت";
            case "CPU": return "الخصم";
            case "MOVE": return "حركة";
            // The front end, in his language. He asked for all of it in Arabic and for
            // no split words: every string the player can read passes through here or
            // is built from a piece that does.
            case "STREET FOOTBALL IN A CAGE": return "كورة شارع في قفص";
            case "TAP TO PLAY": return "المس عشان تلعب";
            case "FIRST TO THE BALL WINS THE CAGE": return "اللي يوصّل الكورة الأول يكسب";
            case "LOADING ART": return "بيحمّل";
            case "CHOOSE A MODE": return "اختار وضع اللعب";
            case "QUICK MATCH": return "ماتش سريع";
            case "TOURNAMENT": return "بطولة";
            case "SHOOTOUT": return "ركلات الترجيح";
            case "one match, ninety seconds": return "ماتش واحد، تسعين ثانية";
            case "knockout, four rounds, win or go out": return "خروج المغلوب، أربع أدوار، تكسب أو تخرج";
            case "five each, then sudden death": return "خمسة لكل فريق، وبعدها الموت المفاجئ";
            case "BEST ROUND ": return "أحسن دور ";
            case "BEST SHOOTOUT ": return "أحسن ترجيح ";
            case "SETTINGS": return "الإعدادات";
            case "BACK": return "رجوع";
            case "SOUND": return "الصوت";
            case "MUSIC": return "المزيكا";
            case "PAUSED": return "واقف";
            case "RESUME": return "كمّل";
            case "RESTART": return "من الأول";
            case "NEW GAME": return "ماتش جديد";
            case "EXIT": return "خروج";
            case "ABANDON THE RUN?": return "تسيب البطولة؟";
            case "the tournament goes back to round one": return "البطولة هترجع للدور الأول";
            case "KEEP IT": return "خلّيني كمّل";
            case "ABANDON": return "اسيب";
            case "four matches, sixty seconds each": return "أربع ماتشات، ستين ثانية لكل واحد";
            case "the CPU gets faster every round": return "الخصم بيبقى أسرع كل دور";
            case "win to go through   a draw or a loss ends the run": return "تكسب تكمل، التعادل أو الخسارة تنهي البطولة";
            case "START ROUND ONE": return "ابدأ الدور الأول";
            case "PLAY ROUND ": return "العب الدور ";
            case "NEXT": return "الجاي";
            case "WON": return "كسبت";
            case "CPU ": return "الخصم ";
            case "CAGE 7V7": return "عركة";
            case "NIGHT": return "ليل";
            case "PASS": return "تمرير";
            case "SHOOT": return "تسديد";
            case "SKILL": return "مهارة";
            case "PRESS": return "اضغط";
            case "GOAL!": return "هدف";
            case "PENALTIES": return "ركلات الترجيح";
            case "SUDDEN DEATH": return "الموت المفاجئ";
            case "SHOOT OR PASS": return "سدّد أو مرّر";
            case "STEP BEHIND THE BALL": return "قف خلف الكرة";
            case "CLOSE HIM DOWN": return "اضغط عليه";
            case "GET TO THE BALL": return "اذهب إلى الكرة";
            case "FULL TIME": return "نهاية الماتش";
            case "PLAY AGAIN": return "العب تاني";
            case "YOU WON": return "كسبت";
            case "YOU LOST": return "خسرت";
            case "DRAW": return "تعادل";
            // The shootout's own lines. Shootout.Line reaches Word(), so a line with no
            // entry here lands in English in the middle of the screen, which is exactly
            // what the first photograph of the shootout caught.
            case "GOAL": return "هدف";
            case "THEY SCORE": return "الخصم سجل";
            case "WIDE": return "بره";
            case "SAVED": return "تصدّت";
            case "THEY MISS": return "الخصم ضيّع";
            case "YOU WIN": return "كسبت";
            case "THEY WIN": return "خسرت";
            case "drag where you want it": return "اسحب ناحية اللي عايزه";
            case "they take theirs": return "هم بياخدوا دورهم";

        }
        // Everything the player reads is Arabic. He asked for all of it and for no
        // split words: a string that is not in this table still falls through as
        // English, so a new label shows up as Latin in a frame rather than as an
        // empty box, and the frame is the check.
        return en;
    }

    // The end-of-shootout sub line is built from the score, so it cannot be one entry in
    // the table: "penalties 3 - 2   sudden death" is assembled in Arabic here instead.
    static string SubText(string s)
    {
        const string key = "penalties ";
        if (s != null && s.StartsWith(key))
            return "ركلات الترجيح " + s.Substring(key.Length).Replace("sudden death", "الموت المفاجئ");
        return Word(s);
    }

    static bool loggedArabicTest;

    static void Shadow(Rect r, string text, int size, Color color, TextAnchor anchor, bool bold)
    {
        Tracked(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, size, new Color(0f, 0f, 0f, 0.55f), 0f, anchor, bold);
        Tracked(r, text, size, color, 0f, anchor, bold);
    }

    // ---------- drawing ----------

    static Texture2D vignette;

    // Corners held at ink. Mild: it is there to keep the eye on the middle of
    // the cage, not to be noticed.
    static void EnsureVignette()
    {
        if (vignette != null) return;
        int n = 96;
        vignette = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f;
                float v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v) / 1.41421f;
                float a = Mathf.Clamp01((d - 0.52f) / 0.48f);
                vignette.SetPixel(x, y, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, a * a * 0.58f));
            }
        }
        vignette.Apply();
        vignette.wrapMode = TextureWrapMode.Clamp;
        vignette.filterMode = FilterMode.Bilinear;
        Debug.Log("VIGNETTE ink=#080813");
    }

    void OnGUI()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;

        float w = Screen.width;
        float h = Screen.height;

        EnsureVignette();
        if (Event.current.type == EventType.Repaint)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, w, h), vignette);
        }

        if (!g.started)
        {
            if (screen == "modes") DrawModeMenu(g, w, h);
            else if (screen == "tournament") DrawTournament(w, h);
            else if (screen == "settings") DrawSettings(w, h);
            else DrawStartScreen(g, w, h);
            return;
        }

        if (g.mode == "shootout")
        {
            DrawShootoutHud(g, w, h);
            DrawPauseButton(w, h);
            // A paused shootout can show two things, not one. SETTINGS set screen =
            // "settings" and this branch drew the pause card anyway, so the tap looked dead;
            // and because the input handler checks screen == "settings" first, every tap
            // after it went to SettingsTap. RESUME and EXIT were dead with it, the way out
            // was to kill the app, and the sweep found it in a build already in his hands.
            if (g.paused && screen == "settings") DrawSettings(w, h);
            else if (g.paused) DrawPauseScreen(w, h);
            return;
        }

        // The result screen is a modal over the pitch, not a panel laid on top of a live
        // HUD. The scoreboard, the clock, the keeper label, the plates and the minimap all
        // went behind it and the card's top edge sliced the scoreboard numbers in half,
        // which reads as a layout bug and duplicates what the panel already says.
        if (g.phase == "fulltime")
        {
            DrawFullTime(g, w, h);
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
        DrawPlayerNames(g, w, h);
        DrawContextHint(g, w, h);

        DrawJoystick(w, h);
        DrawPlate(PassRect(w, h), Ui.PlateDark, Ui.IconChev, "PASS", passFlash > 0f, 0.34f, w, h);
        DrawPlate(ShootRect(w, h), Ui.PlateShoot, Ui.IconBall, "SHOOT", shootFlash > 0f, 0.42f, w, h);
        DrawPlate(SkillRect(w, h), Ui.PlateDark, Ui.IconBolt, SkillLabel(g), skillFlash > 0f, 0.40f, w, h);
        DrawPressPill(w, h);

        DrawPauseButton(w, h);

        if (g.paused)
        {
            if (screen == "settings") DrawSettings(w, h);
            else DrawPauseScreen(w, h);
            return;
        }

        if (g.phase == "goal")
        {
            goalFlash += Time.unscaledDeltaTime * 6f;
            float s = Mathf.Min(1f, 0.6f + Mathf.Sin(goalFlash) * 0.06f);
            int size = Mathf.RoundToInt(Px(94f, h) * s);
            Rect band = new Rect(0f, h * 0.20f, w, h * 0.26f);
            // A colour wash behind it so the whole screen changes for a moment, not
            // just a word appearing on top of the play.
            float wash = Mathf.Clamp01(1f - Mathf.Repeat(goalFlash * 0.35f, 1f));
            Fill(new Rect(0f, 0f, w, h), new Color(1f, 0.84f, 0.25f, 0.10f + wash * 0.16f));
            ArabicLine(band, Word("GOAL!"), size, new Color(1f, 0.90f, 0.26f), TextAnchor.MiddleCenter, true);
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
        Color team = Ui.Gold;
        Color white = Ui.Cream;

        // team bars inside each end
        Fill(new Rect(p.x + p.width * 0.015f, p.y + p.height * 0.19f, p.width * 0.010f, p.height * 0.60f),
             GameBootstrap.Hex("#a03028"));
        Fill(new Rect(p.x + p.width - p.width * 0.025f, p.y + p.height * 0.19f, p.width * 0.010f, p.height * 0.60f),
             GameBootstrap.Hex("#1f5a8d"));

        Rect you = new Rect(p.x + inset, p.y + p.height * 0.10f, p.width * 0.2f, p.height * 0.24f);
        Rect youScore = new Rect(p.x + inset, p.y + p.height * 0.26f, p.width * 0.2f, p.height * 0.66f);
        Rect cpu = new Rect(p.x + p.width - inset - p.width * 0.2f, you.y, p.width * 0.2f, you.height);
        Rect cpuScore = new Rect(cpu.x, youScore.y, cpu.width, youScore.height);

        ArabicLine(you, Word("YOU"), teamSize, team, TextAnchor.MiddleLeft, true);
        ArabicLine(cpu, Word("CPU"), teamSize, team, TextAnchor.MiddleRight, true);
        Shadow(youScore, g.playerScore.ToString(), scoreSize, white, TextAnchor.MiddleLeft, true);
        Shadow(cpuScore, g.opponentScore.ToString(), scoreSize, white, TextAnchor.MiddleRight, true);

        float cx = p.x + p.width * 0.5f;
        Fill(new Rect(cx - p.width * 0.155f, p.y + p.height * 0.12f, 1f, p.height * 0.72f), Ui.GoldDim(0.16f));
        Fill(new Rect(cx + p.width * 0.155f, p.y + p.height * 0.12f, 1f, p.height * 0.72f), Ui.GoldDim(0.16f));

        // In a tournament the middle of the board says which round this is and
        // how fast the CPU is playing, so a hard final reads as hard rather than
        // as him playing worse than usual.
        // No halves: a quick match is one ninety-second period and a tournament
        // round is one sixty-second one, so the old "1ST HALF" was simply untrue.
        // In a tournament the slot carries the round and the pace instead.
        if (g.mode == "tournament")
        {
            string tag = "الدور " + Progress.Round + "   " + Progress.PaceWord(Progress.Round);
            ArabicLine(new Rect(cx - p.width * 0.15f, p.y + p.height * 0.06f, p.width * 0.30f, p.height * 0.24f),
                    tag, Px(12f, h), Ui.GoldDim(0.72f), TextAnchor.MiddleCenter, false);
        }
        int clockSize = Px(40f, h);
        Shadow(new Rect(cx - p.width * 0.15f, p.y + p.height * 0.26f, p.width * 0.30f, p.height * 0.64f),
               Clock(g.timeLeft), clockSize, white, TextAnchor.MiddleCenter, true);

        // possession: the strip fills from the side that has the ball
        float trackY = p.y + p.height * 0.895f;
        float trackH = Mathf.Max(3f, p.height * 0.048f);
        float left = p.x + p.width * 0.040f;
        float right = p.x + p.width * 0.960f;
        Fill(new Rect(left, trackY, right - left, trackH), Ui.GoldDim(0.13f));
        float span = (right - left) * 0.58f;
        Color hold = g.lastTouchPlayer ? GameBootstrap.Hex("#a03028") : GameBootstrap.Hex("#1f5a8d");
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
    // The shirt colour, brightened enough to read as a dot on dark turf.
    public static Color TeamColour(GameBootstrap g, bool away)
    {
        Material m = away ? g.awayMat : g.homeMat;
        Color c = m != null ? m.color : (away ? new Color(0.12f, 0.35f, 0.55f) : new Color(0.63f, 0.19f, 0.16f));
        return Color.Lerp(c, Color.white, 0.35f);
    }

    void DrawMinimap(GameBootstrap g, float w, float h)
    {
        Rect card = MapCard(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Rect box = new Rect(card.x + card.width * 0.065f, card.y + card.height * 0.105f,
                            card.width * 0.87f, card.height * 0.79f);
        // A map, not a debug box: the pitch has to be visible under the dots or
        // they have nothing to sit on. Faint turf, a brighter touchline, the
        // halfway line, and the two goals drawn at the ends where they are.
        // The floor of the map is the floor of the pitch, not a green rectangle from
        // some other game.
        Color pitchFloor = g.courtMat != null ? g.courtMat.color : new Color(0.22f, 0.15f, 0.14f);
        Fill(new Rect(box.x, box.y, box.width, box.height), new Color(pitchFloor.r, pitchFloor.g, pitchFloor.b, 0.85f));
        Color line = new Color(0.62f, 0.72f, 0.80f, 0.55f);
        float th = Mathf.Max(1.5f, box.height * 0.012f);
        Fill(new Rect(box.x, box.y, box.width, th), line);
        Fill(new Rect(box.x, box.y + box.height - th, box.width, th), line);
        Fill(new Rect(box.x, box.y, th, box.height), line);
        Fill(new Rect(box.x + box.width - th, box.y, th, box.height), line);
        Fill(new Rect(box.x + box.width * 0.5f - th * 0.5f, box.y, th, box.height), new Color(1f, 1f, 1f, 0.14f));

        // The map matches the broadcast lens: the long axis runs across the screen,
        // so the goals are left and right and the halfway line is upright. It is the
        // same picture as the pitch, which is the only reason to draw a map.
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
                // The shirt itself, per man: the exact hex from the kit table, not a
                // team average lightened towards white. Lightening is what turned
                // crimson into salmon and told him a different colour from the one
                // on the pitch. A pale ring behind the dot keeps the darkest shirts
                // (صخرة, صاروخ) visible on a navy map without changing their colour.
                int idx = i < GameBootstrap.TeamSize - 1 ? i : -1;
                Color shirt = Roster.Shirt(idx, t == 1);
                GUI.color = new Color(0.88f, 0.90f, 0.93f, 0.55f);
                Ui.Icon(Ui.Dot, m, dot * 1.45f);
                GUI.color = new Color(shirt.r, shirt.g, shirt.b, 1f);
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
                Word("CAGE 7V7") + "  \u00b7  " + Word("NIGHT"), Px(15f, h), new Color(0.59f, 0.64f, 0.71f, 0.95f), 0f,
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

    // x runs across the screen from left to right, which is the way the broadcast
    // lens sees the pitch; z runs up the screen.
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
        ArabicLine(new Rect(0f, h * 0.916f, w, h * 0.05f), Word(hint), Px(17f, h),
                   new Color(0.85f, 0.89f, 0.95f, 0.80f), TextAnchor.MiddleCenter, true);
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
        GUI.color = flash ? Ui.Cream : Color.white;
        Ui.Disc(plateTex, c, d, Ui.PlatePad);
        GUI.color = new Color(1f, 1f, 1f, 0.96f);
        Ui.Icon(icon, new Vector2(c.x, c.y - d * 0.10f), d * iconScale);
        GUI.color = Color.white;
        ArabicLine(new Rect(plate.x, c.y + d * 0.17f, plate.width, d * 0.26f), Word(label), Px(17f, h),
                new Color(1f, 1f, 1f, 0.94f), TextAnchor.MiddleCenter, true);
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
        ArabicLine(new Rect(pill.x + pill.height * 0.95f, pill.y, pill.width * 0.9f, pill.height), Word("PRESS"), Px(19f, h),
                new Color(1f, 1f, 1f, a * 0.95f), TextAnchor.MiddleLeft, true);
    }

    void DrawPauseButton(float w, float h)
    {
        Rect pr = PauseRect(w, h);
        Ui.Nine(Ui.Card, pr, Ui.CardBorder, Ui.CardPad);
        GUI.color = new Color(1f, 1f, 1f, 0.92f);
        Ui.Icon(Ui.IconPause, new Vector2(pr.center.x, pr.center.y), pr.width * 0.46f);
        GUI.color = Color.white;
    }

    // Six players on the pitch and no way to tell one from another was the whole
    // complaint, so the name goes where the eye already is: over the head. The
    // archetype rides under it only for the man you are controlling, because six
    // names plus six archetypes is a wall of type over a small pitch.
    //
    // Two things make it readable rather than busy. Every label gets a dark pill
    // behind it - gold type straight onto a brown pitch has almost no contrast -
    // and a label that would land on one already drawn is dropped instead, so at
    // kickoff, when all six are inside a few metres, you get the men nearest the
    // camera and the one you control rather than six words stacked on each other.
    // Which players already have a label this frame. Cleared at the top of every
    // DrawPlayerNames, because it is per-frame state and a list that outlives the
    // frame would suppress every label after the first.
    readonly List<PlayerController> labeled = new List<PlayerController>();

    // The skill move carries its owner's name now, because it is his: ثعلب's dash
    // is longer and comes back sooner than anyone else's. It used to be a generic
    // SKILL on every player's screen, which was honest when everyone dashed the
    // same and is not honest now.
    // One word for the button. It used to carry the controlled man's own move name,
    // which meant one button read الانطلاقة, then الخدعة, then SKILL depending on who
    // had the ball: three registers on one control is not a name, it is noise. His
    // move name belongs on his card, not on a button his thumb is on.
    string SkillLabel(GameBootstrap g)
    {
        return "SKILL";
    }

    void DrawPlayerNames(GameBootstrap g, float w, float h)
    {
        Camera cam = Camera.main;
        if (cam == null || g == null) return;
        // Nothing to label while the goal banner is up: the banner is the message,
        // and a banner drawn through a plate was the ugliest thing in the frame.
        if (g.phase == "goal") return;
        labeled.Clear();
        List<Rect> taken = new List<Rect>();
        // Your team only. Naming both sides put two of every name on the pitch
        // and four plates across the middle of the frame, and the only thing
        // saying which man was yours was the ring under his feet. The plate is
        // the team marker now: if a man is named, he is yours.
        // Only the man you are. Naming the whole team put three or four gold words on the
        // grass at once, and over a dark pitch at match size they read as text drawn on the
        // surface rather than as labels on men - the owner circled them in a frame and he
        // was right. One name, on the player whose name you actually need, and the pitch
        // carries no type.
        if (g.active != null) LabelPlayer(g.active, cam, w, h, taken, true);
    }

    void LabelTeam(PlayerController[] team, Camera cam, float w, float h, List<Rect> taken)
    {
        if (team == null) return;
        // Nearest first: a far player's label yields to a near one.
        List<PlayerController> order = new List<PlayerController>();
        for (int i = 0; i < team.Length; i++)
            if (team[i] != null && !labeled.Contains(team[i])) order.Add(team[i]);
        order.Sort(delegate (PlayerController a, PlayerController b)
        {
            float da = (a.transform.position - cam.transform.position).sqrMagnitude;
            float db = (b.transform.position - cam.transform.position).sqrMagnitude;
            return da.CompareTo(db);
        });
        for (int i = 0; i < order.Count; i++) LabelPlayer(order[i], cam, w, h, taken, false);
    }

    void LabelPlayer(PlayerController p, Camera cam, float w, float h, List<Rect> taken, bool mine)
    {
        // The keeper is his slot, not a roster index that happens to be negative:
        // every slot past the six roster names also has a negative index, and on
        // eleven a side that painted three outfielders as goalkeepers.
        bool keeper = GameBootstrap.IsKeeperSlot(p.Slot);
        Roster.Entry who = Roster.For(p.RosterIndex);
        if (who == null && !keeper) return;
        string name = keeper ? "الجون" : who.Name;
        if (!labeled.Contains(p)) labeled.Add(p);
        Vector3 head = p.transform.position + new Vector3(0f, GameBootstrap.HumanHeight * 0.98f, 0f);
        Vector3 sp = cam.WorldToScreenPoint(head);
        if (sp.z <= 0f) return;
        float x = sp.x;
        float y = h - sp.y;
        if (x < -140f || x > w + 140f || y < -60f || y > h + 60f) return;

        // One line, one name, one fixed size. The plate used to scale with how close
        // the camera was, so at kickoff it grew to more than twice a player's width
        // and sat on the ball; and it carried a second line, the archetype, which is
        // what read as the same word printed twice. Neither belongs over the play.
        // The height still clears the dots above an Arabic letter, or ثعلب loses its
        // three dots and reads as تعلب.
        float bw = Px(mine ? 76f : 56f, h);
        float bh = Px(mine ? 26f : 22f, h);
        int size = Px(mine ? 15f : 13f, h);
        // A fixed offset above the head, not centred on it: the name sits over the
        // man, never across his chest or the ball.
        Rect box = new Rect(x - bw * 0.5f, y - bh - Px(9f, h), bw, bh);
        // A plate that merely touches another is dropped too: two plates stacked
        // edge to edge read as one label drawn twice.
        Rect pad = new Rect(box.x - Px(4f, h), box.y - Px(3f, h), box.width + Px(8f, h), box.height + Px(6f, h));
        for (int i = 0; i < taken.Count; i++)
            if (taken[i].Overlaps(pad)) return;
        taken.Add(pad);

        GUI.color = new Color(1f, 1f, 1f, mine ? 0.66f : 0.38f);
        Ui.Nine(Ui.PillDark, box, Ui.PillBorder, Ui.PillPad);
        GUI.color = Color.white;

        ArabicLine(new Rect(box.x, box.y + box.height * 0.04f, box.width, box.height * 0.92f), name, size,
                   mine ? Ui.Gold : Ui.GoldDim(0.88f), TextAnchor.MiddleCenter, true);
    }

    void DrawStartScreen(GameBootstrap g, float w, float h)
    {
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.45f));

        Rect card = MenuCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        LogRects("start", w, h, new string[] { "play" }, new Rect[] { new Rect(0f, 0f, w, h) });

        // The name is the game's name, drawn as an asset. It used to be the string
        // "CAGE 7V7", a working title that was never a decision, so the first screen
        // he saw named a game that does not exist.
        DrawWordmark(StartWordmarkRect(w, h), w, h);
        // TAP TO PLAY is the one thing to press on this screen, so it is a pill in the
        // same gold as QUICK MATCH. Drawn as dim grey text it read as disabled.
        Rect tap = StartTapRect(w, h);
        GUIStyle tapSt = Style(Px(46f, h), Ui.Ink, TextAnchor.MiddleCenter, true);
        if (Ui.ArBold != null) tapSt.font = Ui.ArBold;
        float tapW = tapSt.CalcSize(new GUIContent(Ui.Ar(Word("TAP TO PLAY")))).x;
        float pw = Mathf.Min(card.width - card.height * 0.12f, tapW + tap.height * 1.8f);
        Rect tapPill = new Rect(card.x + (card.width - pw) * 0.5f, tap.y, pw, tap.height);
        float pulse = 0.80f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.20f;
        GUI.color = new Color(1f, 1f, 1f, pulse);
        Ui.Nine(Ui.PillGold, tapPill, Ui.PillBorder, Ui.PillPad);
        GUI.color = Color.white;
        ArabicLine(tapPill, Word("TAP TO PLAY"), Px(46f, h), Ui.Ink, TextAnchor.MiddleCenter, true);

        Rect rule = StartRuleRect(w, h);
        Fill(new Rect(card.x + card.width * 0.28f, rule.y, card.width * 0.44f, 2f), new Color(1f, 1f, 1f, 0.12f));

        DrawHintRow(StartHintRect(w, h), w, h);

        // There used to be two rows here, SETTINGS and EXIT MATCH, drawn as the
        // Arabic proof. They were never laid out - SETTINGS sat on the baseline of
        // TAP TO PLAY and the rule struck through EXIT MATCH - and worse, neither
        // was tappable: the whole screen is tap-to-play, so both promised a control
        // the game does not have. The proof lives in the log below now, and the
        // screen keeps only what it actually does.
        if (!loggedArabicTest)
        {
            loggedArabicTest = true;
            string a = "الإعدادات";
            string b = "اخرج من المباراة";
            Debug.Log("AR_TEST raw_a=" + CodePoints(a) + " shaped_a=" + CodePoints(Ui.Ar(a)) +
                      " raw_b=" + CodePoints(b) + " shaped_b=" + CodePoints(Ui.Ar(b)) +
                      " font=" + (Ui.ArBold != null) + " changed=" + (a != Ui.Ar(a)));
        }
    }

    // The controls hint is the first thing read on the title screen, so it uses
    // the same plates the game draws instead of punctuation.
    void DrawHintRow(Rect row, float w, float h)
    {
        float cy = row.y + row.height * 0.5f;
        float isz = Mathf.Min(H(46f, h), row.height * 0.92f);
        float gap = H(10f, h);
        float between = H(30f, h);
        int size = Px(20f, h);

        GUIStyle st = Style(size, new Color(0.86f, 0.90f, 0.96f), TextAnchor.MiddleLeft, true);
        if (Ui.ArBold != null) st.font = Ui.ArBold;

        string[] labels = { Ui.Ar(Word("MOVE")), Ui.Ar(Word("PASS")), Ui.Ar(Word("SHOOT")), Ui.Ar(Word("SKILL")) };
        float[] widths = new float[4];
        float total = 0f;
        for (int i = 0; i < 4; i++)
        {
            widths[i] = st.CalcSize(new GUIContent(labels[i])).x;
            total += isz + gap + widths[i];
            if (i < 3) total += between;
        }

        float x = row.x + (row.width - total) * 0.5f;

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
            GUI.Label(new Rect(x, cy - row.height * 0.5f, widths[i] + 6f, row.height), labels[i], st);

            x += widths[i] + between;
        }
        GUI.color = Color.white;
    }

    static bool loggedPauseMenu;

    void DrawPauseScreen(float w, float h)
    {
        if (!loggedPauseMenu)
        {
            loggedPauseMenu = true;
            Debug.Log("PAUSE_MENU items=resume,restart,settings,newgame,exit");
        }
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.55f));

        // The confirmation replaces the pause menu rather than sitting on top of it.
        // Drawn over the pause card at 0.80 dim, the five pause buttons showed through
        // the dialog and read as labels of the wrong buttons.
        if (confirmNewGame)
        {
            Rect askCard = MenuCardRect(w, h);
            CardBody(askCard);
            Ui.Nine(Ui.Card, askCard, Ui.CardBorder, Ui.CardPad);
            Rect ask = ConfirmAskRect(w, h);
            Shadow(ask, Word("ABANDON THE RUN?"), Px(36f, h), Ui.Gold, TextAnchor.MiddleCenter, true);
            Tracked(ConfirmSubRect(w, h), Word("the tournament goes back to round one"), Px(16f, h),
                    new Color(0.82f, 0.87f, 0.94f), 0f, TextAnchor.MiddleCenter, false);
            // No is under the thumb by default: a mis-tap must not wipe a run.
            LogRects("confirm", w, h, new string[] { "confirmno", "confirmyes" },
                     new Rect[] { ConfirmNoRect(w, h), ConfirmYesRect(w, h) });
            DrawMenuButton(ConfirmNoRect(w, h), "KEEP IT", Ui.PillGold, w, h);
            DrawMenuButton(ConfirmYesRect(w, h), "ABANDON", Ui.PillDark, w, h);
            return;
        }

        Rect card = MenuCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        ArabicLine(PauseTitleRect(w, h), Word("PAUSED"), Px(56f, h), Ui.Gold, TextAnchor.MiddleCenter, true);
        Rect rule = PauseRuleRect(w, h);
        Fill(new Rect(card.x + card.width * 0.12f, rule.y, card.width * 0.76f, 2f), new Color(1f, 1f, 1f, 0.14f));

        GameBootstrap g = GameBootstrap.I;
        if (g != null)
        {
            Rect chipRow = PauseChipsRect(w, h);
            float chipH = chipRow.height;
            float chipY = chipRow.y;
            Rect you = new Rect(card.x + card.width * 0.10f, chipY, chipH * 1.5f, chipH);
            Rect cpu = new Rect(card.x + card.width * 0.90f - chipH * 1.5f, chipY, chipH * 1.5f, chipH);
            // Plain labels, the way the result screen draws the same two words. The pills
            // made you red and the opponent dark for a reason the player never sees, and
            // the two screens disagreed about words that mean the same thing.
            ArabicLine(you, Word("YOU"), Px(21f, h), Ui.Gold, TextAnchor.MiddleCenter, true);
            ArabicLine(cpu, Word("CPU"), Px(21f, h), Ui.Gold, TextAnchor.MiddleCenter, true);
            Shadow(new Rect(card.x, chipY, card.width, chipH), g.playerScore + "  -  " + g.opponentScore,
                   Px(40f, h), Ui.Cream, TextAnchor.MiddleCenter, true);

        }

        LogRects("pause", w, h,
                 new string[] { "resume", "restart", "psettings", "newgame", "exit" },
                 new Rect[] { ResumeRect(w, h), RestartRect(w, h), PauseSettingsRect(w, h),
                              PauseNewGameRect(w, h), PauseExitRect(w, h) });

        DrawMenuButton(ResumeRect(w, h), "RESUME", Ui.PillGold, w, h);
        DrawMenuButton(RestartRect(w, h), "RESTART", Ui.PillDark, w, h);
        DrawMenuButton(PauseSettingsRect(w, h), "SETTINGS", Ui.PillDark, w, h);
        DrawMenuButton(PauseNewGameRect(w, h), "NEW GAME", Ui.PillDark, w, h);
        DrawMenuButton(PauseExitRect(w, h), "EXIT", Ui.PillRed, w, h);

    }

    // The shootout screen: the score, whose kick it is, and the result of the
    // last one. One button, because from the spot there is one thing to do.
    void DrawShootoutHud(GameBootstrap g, float w, float h)
    {
        Shootout s = Shootout.I;
        if (s == null) return;

        float bw = Mathf.Min(w * 0.34f, h * 0.62f);
        Rect board = new Rect(w * 0.5f - bw * 0.5f, h * 0.028f, bw, h * 0.150f);
        Ui.Nine(Ui.PillDark, board, Ui.PillBorder, Ui.PillPad);
        ArabicLine(new Rect(board.x, board.y + h * 0.014f, board.width, h * 0.036f), Word("PENALTIES"),
                Px(14f, h), Ui.GoldDim(0.72f), TextAnchor.MiddleCenter, true);
        // The score is digits only, with the two labels on either side of it, so
        // no Arabic word and no number ever share one shaped run.
        ArabicLine(new Rect(board.x + h * 0.03f, board.y + h * 0.046f, board.width * 0.26f, h * 0.062f),
                Word("YOU"), Px(18f, h), Ui.Gold, TextAnchor.MiddleLeft, true);
        Shadow(new Rect(board.x, board.y + h * 0.046f, board.width, h * 0.062f),
               s.PlayerGoals + " - " + s.CpuGoals,
               Px(36f, h), Ui.Cream, TextAnchor.MiddleCenter, true);
        ArabicLine(new Rect(board.x + board.width - h * 0.03f - board.width * 0.26f, board.y + h * 0.046f, board.width * 0.26f, h * 0.062f),
                Word("CPU"), Px(18f, h), Ui.Gold, TextAnchor.MiddleRight, true);
        int round = (s.PlayerTurn ? s.PlayerTaken : s.CpuTaken) + 1;
        string label = s.SuddenDeath ? Word("SUDDEN DEATH")
            : "الدور " + Mathf.Min(Shootout.Rounds, round) + " من " + Shootout.Rounds;
        ArabicLine(new Rect(board.x, board.y + h * 0.110f, board.width, h * 0.032f), label,
                Px(13f, h), Ui.GoldDim(0.62f), TextAnchor.MiddleCenter, false);

        if (!string.IsNullOrEmpty(s.Line))
            // High, in the dark band above the goal, so a goal, a save and a
            // miss all read in the same place instead of landing on the keeper.
            ArabicLine(new Rect(0f, h * 0.235f, w, h * 0.18f), Word(s.Line), Px(76f, h), new Color(1f, 0.88f, 0.22f), TextAnchor.MiddleCenter, true);
        else if (!string.IsNullOrEmpty(s.Sub))
            // Anchored to the goal, not to the score panel. At 0.196h the instruction sat
            // in the dead band under the panel with nothing under it, and read as a caption
            // floating in the dark; here it sits on the crossbar line, where the player is
            // already looking, and at the same height the result word lands on.
            Tracked(new Rect(0f, h * 0.305f, w, h * 0.05f), SubText(s.Sub), Px(17f, h),
                    new Color(0.86f, 0.91f, 0.97f), Px(1.8f, h), TextAnchor.MiddleCenter, false);

        DrawJoystick(w, h);
        DrawPlate(ShootRect(w, h), Ui.PlateShoot, Ui.IconBall, "SHOOT", shootFlash > 0f, 0.42f, w, h);
    }

    // Called when the shootout finishes: the menu is where a match ends.
    public void ShowModes()
    {
        screen = "modes";
        confirmNewGame = false;
        loggedPauseMenu = false;
        Controls.Joy = Vector2.zero;
    }

    // Where the settings screen was opened from, so BACK goes back to the screen the
    // player came from rather than always to the main menu. Tapping SETTINGS in the
    // pause menu used to set screen = "settings" while the game stayed paused, and the
    // paused branch drew the pause menu regardless, so the settings screen never
    // appeared at all: a button that did nothing.
    string settingsFrom = "start";

    void DrawFullTime(GameBootstrap g, float w, float h)
    {
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.55f));

        Rect card = FullTimeCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        ArabicLine(FullTimeTitleRect(w, h), Word("FULL TIME"), Px(56f, h), new Color(1f, 0.86f, 0.20f), TextAnchor.MiddleCenter, true);

        // The result in a word, above the score. A score alone does not say whether the
        // match was won, lost or drawn, and 0-0 on its own reads as a match that never
        // started.
        string state = g.playerScore > g.opponentScore ? Word("YOU WON")
                     : (g.playerScore < g.opponentScore ? Word("YOU LOST") : Word("DRAW"));
        Color stateCol = g.playerScore > g.opponentScore ? new Color(0.55f, 0.92f, 0.55f)
                       : (g.playerScore < g.opponentScore ? new Color(0.95f, 0.55f, 0.45f) : Ui.Cream);
        ArabicLine(FullTimeStateRect(w, h), state, Px(30f, h), stateCol, TextAnchor.MiddleCenter, true);

        // Measured, not boxed: each width comes from the text about to be drawn, so
        // 10-9 lays out exactly as 0-0 does and no score can collide with a label.
        Rect rowRect = FullTimeRowRect(w, h);
        float rh = rowRect.height;
        int labelSize = Px(30f, h), scoreSize = Px(54f, h);
        GUIStyle ls = Style(labelSize, Ui.Gold, TextAnchor.MiddleLeft, true);
        if (Ui.ArBold != null) ls.font = Ui.ArBold;
        GUIStyle ss = Style(scoreSize, Ui.Cream, TextAnchor.MiddleLeft, true);
        string you = Word("YOU"), cpu = Word("CPU");
        string a = g.playerScore.ToString(), b = g.opponentScore.ToString();
        float youW = ls.CalcSize(new GUIContent(Ui.Ar(you))).x;
        float cpuW = ls.CalcSize(new GUIContent(Ui.Ar(cpu))).x;
        float aw = ss.CalcSize(new GUIContent(a)).x;
        float bw2 = ss.CalcSize(new GUIContent(b)).x;
        float gapL = rh * 0.22f, gapM = rh * 0.26f;
        float rowW = youW + gapL + aw + gapM + bw2 + gapL + cpuW;
        float rx = rowRect.x + (rowRect.width - rowW) * 0.5f;
        float rise = rh * 0.10f;
        ArabicLine(new Rect(rx, rowRect.y - rise, youW, rh), you, labelSize, Ui.Gold, TextAnchor.MiddleRight, true);
        rx += youW + gapL;
        Shadow(new Rect(rx, rowRect.y, aw, rh), a, scoreSize, Ui.Cream, TextAnchor.MiddleCenter, true);
        rx += aw + gapM;
        Shadow(new Rect(rx, rowRect.y, bw2, rh), b, scoreSize, Ui.Cream, TextAnchor.MiddleCenter, true);
        rx += bw2 + gapL;
        ArabicLine(new Rect(rx, rowRect.y - rise, cpuW, rh), cpu, labelSize, Ui.Gold, TextAnchor.MiddleLeft, true);

        LogRects("fulltime", w, h, new string[] { "playagain" }, new Rect[] { PlayAgainRect(w, h) });

        DrawMenuButton(PlayAgainRect(w, h), Word("PLAY AGAIN"), Ui.PillGold, w, h);
    }

    // A pill with an optional line inside it. The description used to float under the
    // pill with a gap of its own, which read as a caption for the screen rather than as
    // that button's line, and left the pill looking like an empty bar.
    void DrawMenuButton(Rect r, string label, Texture2D pill, float w, float h, string sub = null)
    {
        Ui.Nine(pill, r, Ui.PillBorder, Ui.PillPad);
        // Ink on the gold pill, gold on the dark one: white on amber is the one
        // pairing the reference frame never uses, and it is the hardest to read.
        Color labelCol = (pill == Ui.PillGold) ? Ui.Ink : Ui.Gold;
        if (string.IsNullOrEmpty(sub))
        {
            ArabicLine(r, Word(label), Px(30f, h), labelCol, TextAnchor.MiddleCenter, true);
            return;
        }
        ArabicLine(new Rect(r.x, r.y + r.height * 0.04f, r.width, r.height * 0.58f),
                   Word(label), Px(30f, h), labelCol, TextAnchor.MiddleCenter, true);
        Color subCol = (pill == Ui.PillGold) ? new Color(0.13f, 0.09f, 0.02f, 0.78f) : Ui.GoldDim(0.62f);
        ArabicLine(new Rect(r.x, r.y + r.height * 0.58f, r.width, r.height * 0.34f),
                   Word(sub), Px(14f, h), subCol, TextAnchor.MiddleCenter, false);
    }

    static void Fill(Rect r, Color c)
    {
        Ui.Fill(r, c);
    }

    // ---------- mode menu and settings ----------

    void DrawModeMenu(GameBootstrap g, float w, float h)
    {
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.72f));

        // The same card geometry the start screen uses: an earlier version drew a
        // wider card here and left a vertical seam where the nine-slice's border
        // landed, which read as a second panel with nothing in it.
        Rect card = MenuCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        // The name stays on the mode screen, small, above the heading: the menu is the
        // game's front door and the title screen is one tap behind the player.
        Rect head = ModeHeadRect(w, h);
        DrawWordmark(new Rect(head.x, head.y, head.width, head.height * 0.52f), w, h);
        Shadow(new Rect(head.x, head.y + head.height * 0.52f, head.width, head.height * 0.48f),
               Word("CHOOSE A MODE"), Px(38f, h), new Color(1f, 0.86f, 0.20f), TextAnchor.MiddleCenter, true);

        LogRects("modes", w, h,
                 new string[] { "quick", "tournament", "shootout", "msettings" },
                 new Rect[] { ModeRect(0, w, h), ModeRect(1, w, h), ModeRect(2, w, h), ModeSettingsRect(w, h) });

        string[] names = { "QUICK MATCH", "TOURNAMENT", "SHOOTOUT" };
        string[] lines = { "one match, ninety seconds", "knockout, four rounds, win or go out",
                           "five each, then sudden death" };
        for (int i = 0; i < 3; i++)
        {
            DrawMenuButton(ModeRect(i, w, h), names[i], i == 0 ? Ui.PillGold : Ui.PillDark, w, h, lines[i]);
        }

        string best = "";
        if (Progress.BestRound > 0) best = Word("BEST ROUND ") + Progress.RoundName(Progress.BestRound);
        if (Progress.BestShootout > 0)
            best += (best.Length > 0 ? "   " : "") + Word("BEST SHOOTOUT ") + Progress.BestShootout;
        if (best.Length > 0)
            Tracked(ModeBestRect(w, h), best, Px(14f, h), Ui.GoldDim(0.50f), 0f, TextAnchor.MiddleCenter, false);

        DrawMenuButton(ModeSettingsRect(w, h), "SETTINGS", Ui.PillDark, w, h);
    }

    // The tournament has to explain itself on the screen. It is four matches of
    // sixty seconds, his team against the CPU, and losing ends the run - which
    // is a rule nobody can read off a menu that only says TOURNAMENT.
    static bool loggedTournament;

    void DrawTournament(float w, float h)
    {
        if (!loggedTournament)
        {
            loggedTournament = true;
            Debug.Log("TOURNAMENT_SCREEN rounds=" + Progress.Rounds + " round=" + Progress.Round +
                      " best=" + Progress.BestRound);
        }
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.78f));

        Rect card = MenuCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        Shadow(TournHeadRect(w, h), Word("TOURNAMENT"), Px(40f, h), Ui.Gold, TextAnchor.MiddleCenter, true);
        Tracked(TournSubRect(w, h), Word("four matches, sixty seconds each"), Px(13f, h),
                Ui.GoldDim(0.72f), Px(1.4f, h), TextAnchor.MiddleCenter, false);

        LogRects("tournament", w, h, new string[] { "tplay", "tback" },
                 new Rect[] { TournPlayRect(w, h), TournBackRect(w, h) });

        int cur = Progress.Round;
        for (int i = 0; i < Progress.Rounds; i++)
        {
            int roundNo = i + 1;
            bool now = cur == roundNo;
            bool done = cur > 0 && roundNo < cur;
            Rect r = TournRowRect(i, w, h);
            Ui.Nine(now ? Ui.PillGold : Ui.PillDark, r, Ui.PillBorder, Ui.PillPad);
            Color nameCol = now ? Ui.Cream : Ui.GoldDim(done ? 0.45f : 0.85f);
            float inset = r.height * 0.22f;
            // Right to left, like the language: the round is the label and it goes on
            // the right edge, the CPU's pace is the note and it goes on the left.
            ArabicLine(new Rect(r.x + inset, r.y, r.width * 0.55f, r.height), Progress.RoundName(roundNo),
                    Px(20f, h), nameCol, TextAnchor.MiddleRight, true);
            string state = now ? Word("NEXT") : (done ? Word("WON") : Word("CPU ") + Progress.PaceWord(roundNo));
            Color stateCol = now ? Ui.Cream : Ui.GoldDim(done ? 0.45f : 0.70f);
            ArabicLine(new Rect(r.x + inset, r.y, r.width - inset * 2f, r.height), state,
                    Px(15f, h), stateCol, TextAnchor.MiddleLeft, false);
        }

        Tracked(TournNoteRect(0, w, h), Word("the CPU gets faster every round"),
                Px(12f, h), Ui.GoldDim(0.62f), Px(1.2f, h), TextAnchor.MiddleCenter, false);
        Tracked(TournNoteRect(1, w, h), Word("win to go through   a draw or a loss ends the run"),
                Px(13f, h), Ui.GoldDim(0.62f), Px(1.2f, h), TextAnchor.MiddleCenter, false);

        DrawMenuButton(TournPlayRect(w, h), cur == 0 ? Word("START ROUND ONE") : Word("PLAY ROUND ") + cur, Ui.PillGold, w, h);

        string best = Progress.BestRound > 0 ? Word("BEST ROUND ") + Progress.RoundName(Progress.BestRound) : Word("BEST ROUND ") + "-";
        Tracked(TournBestRect(w, h), best, Px(12, h),
                Ui.GoldDim(0.50f), Px(1.6f, h), TextAnchor.MiddleCenter, false);

        DrawMenuButton(TournBackRect(w, h), "BACK", Ui.PillDark, w, h);
    }

    void DrawSettings(float w, float h)
    {
        MenuBackdrop(w, h, new Color(0.02f, 0.04f, 0.07f, 0.78f));

        Rect card = MenuCardRect(w, h);
        CardBody(card);
        Ui.Nine(Ui.Card, card, Ui.CardBorder, Ui.CardPad);

        ArabicLine(SettingsHeadingRect(w, h), Word("SETTINGS"), Px(44f, h), Ui.Gold, TextAnchor.MiddleCenter, true);

        LogRects("settings", w, h,
                 new string[] { "sback", "vol0", "vol1", "vol2", "vol3", "mus0", "mus1", "mus2", "mus3" },
                 new Rect[] { BackRect(w, h), VolumeRect(0, w, h), VolumeRect(1, w, h), VolumeRect(2, w, h),
                              VolumeRect(3, w, h), MusicRect(0, w, h), MusicRect(1, w, h),
                              MusicRect(2, w, h), MusicRect(3, w, h) });

        float vol = Sfx.I != null ? Sfx.I.Volume : 0.8f;
        float mus = Sfx.I != null ? Sfx.I.MusicLevel : 0.55f;

        Tracked(SoundLabelRect(w, h), Word("SOUND"), Px(18f, h), Ui.GoldDim(0.72f),
                Px(2.2f, h), TextAnchor.MiddleCenter, true);
        for (int i = 0; i < 4; i++)
        {
            float v = 0.25f * (i + 1);
            bool on = Mathf.Abs(vol - v) < 0.13f;
            DrawMenuButton(VolumeRect(i, w, h), Mathf.RoundToInt(v * 100f) + "%", on ? Ui.PillGold : Ui.PillDark, w, h);
        }

        Tracked(MusicLabelRect(w, h), Word("MUSIC"), Px(18f, h), Ui.GoldDim(0.72f),
                Px(2.2f, h), TextAnchor.MiddleCenter, true);
        for (int i = 0; i < 4; i++)
        {
            float v = 0.25f * (i + 1);
            bool on = Mathf.Abs(mus - v) < 0.13f;
            DrawMenuButton(MusicRect(i, w, h), Mathf.RoundToInt(v * 100f) + "%", on ? Ui.PillGold : Ui.PillDark, w, h);
        }

        // No GRAPHICS row. It switched the global shadow quality, and no light in
        // the scene casts a shadow, so it switched nothing: a control that does not
        // keep its promise makes him doubt the ones that do. It comes back with the
        // realtime shadow it is supposed to switch, in the lighting pass.

        DrawMenuButton(BackRect(w, h), "BACK", Ui.PillDark, w, h);
    }

    void SettingsTap(Vector2 pos, float w, float h)
    {
        for (int i = 0; i < 4; i++)
        {
            if (VolumeRect(i, w, h).Contains(pos))
            {
                if (Sfx.I != null) Sfx.I.SetVolume(0.25f * (i + 1));
                return;
            }
            if (MusicRect(i, w, h).Contains(pos))
            {
                if (Sfx.I != null) Sfx.I.SetMusicLevel(0.25f * (i + 1));
                return;
            }
        }
        if (BackRect(w, h).Contains(pos))
        {
            screen = settingsFrom;
            Sfx.I.Click();
        }
    }
}
