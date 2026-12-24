using UnityEngine;
using UnityEngine.UI;

// Left half drag = move, right half drag = look (TouchPlayer), plus FIRE and JUMP.
public class TouchUI : MonoBehaviour
{
    static TouchUI inst;
    public static RectTransform fireRect, jumpRect;
    static Vector2 stick;
    static bool fire;
    static float jumpQueued;
    static int stickFinger = -1;

    public static void Build()
    {
        var go = new GameObject("TouchUI");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        inst = go.AddComponent<TouchUI>();

        var fireBtn = Hud.Img(go.transform, "Fire", new Color(0.72f, 0.12f, 0.09f, 0.55f),
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(150f, 150f), new Vector2(-60f, 40f));
        fireRect = fireBtn.rectTransform;
        Hud.Txt(fireBtn.transform, "FireLabel", "FIRE", 26, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        var jumpBtn = Hud.Img(go.transform, "Jump", new Color(0.10f, 0.12f, 0.15f, 0.55f),
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(120f, 120f), new Vector2(-230f, 50f));
        jumpRect = jumpBtn.rectTransform;
        Hud.Txt(jumpBtn.transform, "JumpLabel", "JUMP", 22, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    void Update()
    {
        var player = GameObject.Find("Player");
        if (player == null) return;
        var tp = player.GetComponent<TouchPlayer>();
        if (tp == null) return;

        stick = Vector2.zero;
        fire = false;
        bool wantJump = false;
        bool stickSeen = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            bool down = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
            if (fireRect != null && RectTransformUtility.RectangleContainsScreenPoint(fireRect, t.position, null))
            {
                if (down) fire = true;
                continue;
            }
            if (jumpRect != null && RectTransformUtility.RectangleContainsScreenPoint(jumpRect, t.position, null))
            {
                if (t.phase == TouchPhase.Began) wantJump = true;
                continue;
            }
            if (down && t.position.x < Screen.width * 0.45f)
            {
                if (stickFinger < 0) stickFinger = t.fingerId;
                if (t.fingerId != stickFinger) continue;
                stickSeen = true;
                Vector2 c = new Vector2(Screen.width * 0.14f, Screen.height * 0.22f);
                Vector2 d = (t.position - c) / (Screen.height * 0.18f);
                stick = Vector2.ClampMagnitude(d, 1f);
            }
        }
        // If the finger that owns the stick is gone from the touch list - up,
        // cancelled, or dropped by the OS - release it. A latched stick walked
        // the player into a wall for the rest of the run.
        if (!stickSeen) stickFinger = -1;
        tp.SetMove(stick);
        tp.SetFiring(fire);
        if (wantJump) tp.Jump();
    }
}
