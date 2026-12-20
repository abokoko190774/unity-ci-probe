using UnityEngine;

// On-screen controls, score and match clock, drawn with IMGUI so the trial has
// no dependency on a UI package. Touch hit-testing is done by hand against the
// same rectangles that are drawn, which keeps input identical on device and in
// an emulator.
public class Hud : MonoBehaviour
{
    const int LeftBtn = 0;
    const int RightBtn = 1;
    const int JumpBtn = 2;
    const int KickBtn = 3;

    static Texture2D circleTex;
    static Texture2D ringTex;
    static int builtForW, builtForH;

    bool kickHeld, jumpHeld;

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

    static int HitTest(Vector2 p)
    {
        float w = Screen.width;
        float h = Screen.height;
        for (int id = 0; id < 4; id++)
        {
            Rect r = ButtonRect(id, w, h);
            float pad = r.width * 0.14f;
            Rect hit = new Rect(r.x - pad, r.y - pad, r.width + pad * 2f, r.height + pad * 2f);
            if (hit.Contains(p)) return id;
        }
        return -1;
    }

    void Update()
    {
        bool left = false;
        bool right = false;
        bool kickDown = false;
        bool jumpDown = false;

        int n = Input.touchCount;
        if (n > 0)
        {
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y);
                int id = HitTest(p);
                if (id == LeftBtn) left = true;
                else if (id == RightBtn) right = true;
                else if (id == JumpBtn && t.phase == TouchPhase.Began) jumpDown = true;
                else if (id == KickBtn && t.phase == TouchPhase.Began) kickDown = true;
            }
        }
        else if (Input.GetMouseButton(0))
        {
            Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            int id = HitTest(p);
            if (id == LeftBtn) left = true;
            else if (id == RightBtn) right = true;
            else if (id == JumpBtn && Input.GetMouseButtonDown(0)) jumpDown = true;
            else if (id == KickBtn && Input.GetMouseButtonDown(0)) kickDown = true;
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

    static Texture2D MakeCircle(int size, Color fill, Color edge)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color c;
                if (d > r - 0.5f)
                {
                    c = new Color(0f, 0f, 0f, 0f);
                }
                else if (d > r - size * 0.07f)
                {
                    c = edge;
                }
                else
                {
                    float a = Mathf.Clamp01((r - size * 0.07f - d) / 3f);
                    c = new Color(fill.r, fill.g, fill.b, fill.a * a);
                }
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static void EnsureTextures()
    {
        if (circleTex != null && builtForW == Screen.width && builtForH == Screen.height) return;
        builtForW = Screen.width;
        builtForH = Screen.height;
        circleTex = MakeCircle(160, new Color(1f, 1f, 1f, 0.22f), new Color(1f, 1f, 1f, 0.55f));
        ringTex = MakeCircle(160, new Color(1f, 0.85f, 0.2f, 0.55f), new Color(1f, 0.9f, 0.35f, 0.85f));
    }

    void OnGUI()
    {
        GameBootstrap g = GameBootstrap.I;
        if (g == null) return;
        EnsureTextures();

        float w = Screen.width;
        float h = Screen.height;
        int big = Mathf.RoundToInt(h * 0.062f);
        int mid = Mathf.RoundToInt(h * 0.040f);
        int small = Mathf.RoundToInt(h * 0.032f);

        // score
        GUIStyle score = new GUIStyle(GUI.skin.label);
        score.alignment = TextAnchor.MiddleCenter;
        score.fontSize = big;
        score.fontStyle = FontStyle.Bold;
        string line = "YOU " + g.playerScore + "  -  " + g.opponentScore + "  CPU";
        score.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(2f, h * 0.018f + 2f, w, h * 0.1f), line, score);
        score.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, h * 0.018f, w, h * 0.1f), line, score);

        // clock
        GUIStyle clock = new GUIStyle(GUI.skin.label);
        clock.alignment = TextAnchor.MiddleRight;
        clock.fontSize = mid;
        clock.fontStyle = FontStyle.Bold;
        int total = Mathf.Max(0, Mathf.CeilToInt(g.timeLeft));
        string tm = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        clock.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(2f, h * 0.03f + 2f, w - h * 0.05f, h * 0.08f), tm, clock);
        clock.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, h * 0.03f, w - h * 0.05f, h * 0.08f), tm, clock);

        // buttons
        DrawButton(LeftBtn, "<", mid, false);
        DrawButton(RightBtn, ">", mid, false);
        DrawButton(JumpBtn, "JUMP", small, jumpHeld);
        DrawButton(KickBtn, "KICK", mid, kickHeld);

        if (g.phase == "goal")
        {
            GUIStyle goal = new GUIStyle(GUI.skin.label);
            goal.alignment = TextAnchor.MiddleCenter;
            goal.fontSize = Mathf.RoundToInt(h * 0.12f);
            goal.fontStyle = FontStyle.Bold;
            goal.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(3f, h * 0.36f + 3f, w, h * 0.2f), "GOAL!", goal);
            goal.normal.textColor = new Color(1f, 0.9f, 0.25f);
            GUI.Label(new Rect(0f, h * 0.36f, w, h * 0.2f), "GOAL!", goal);
        }
        else if (g.phase == "fulltime")
        {
            GUIStyle ft = new GUIStyle(GUI.skin.label);
            ft.alignment = TextAnchor.MiddleCenter;
            ft.fontSize = Mathf.RoundToInt(h * 0.085f);
            ft.fontStyle = FontStyle.Bold;
            ft.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, h * 0.38f, w, h * 0.2f), "FULL TIME", ft);
        }
    }

    void DrawButton(int id, string label, int fontSize, bool active)
    {
        Rect r = ButtonRect(id, Screen.width, Screen.height);
        GUI.DrawTexture(r, active ? ringTex : circleTex, ScaleMode.StretchToFill, true);
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = fontSize;
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), label, st);
        st.normal.textColor = Color.white;
        GUI.Label(r, label, st);
    }
}
